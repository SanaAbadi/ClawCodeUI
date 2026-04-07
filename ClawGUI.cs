using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

public class ClawGUI : Form
{
    private FlowLayoutPanel messagesPanel;
    private Panel scrollContainer;
    private TextBox inputBox;
    private Button sendButton;
    private Process clawProcess;
    private StreamWriter clawInput;
    private Label currentResponseLabel;
    private bool waitingForResponse = false;

    private const string CLAW_PATH = @"C:\Users\sanaa\Documents\projects\claw ai\claw-code-parity\rust\target\release\claw.exe";

    private Color BG       = Color.FromArgb(18, 18, 18);
    private Color USER_CLR = Color.FromArgb(0, 110, 75);
    private Color AI_CLR   = Color.FromArgb(45, 45, 45);
    private Color INPUT_BG = Color.FromArgb(30, 30, 30);
    private Color SEND_CLR = Color.FromArgb(0, 180, 120);

    private static string StripAnsi(string text)
    {
        // Strip all ANSI/VT100 escape sequences
        text = Regex.Replace(text, @"\x1B\[[0-9;?]*[a-zA-Z]", "");
        text = Regex.Replace(text, @"\x1B[()][A-B0-2]", "");
        text = Regex.Replace(text, @"\x1B[=>]", "");
        text = Regex.Replace(text, @"\x1B.", "");
        // Remove carriage returns
        text = text.Replace("\r", "");
        // Remove non-printable control chars except newline/tab
        text = Regex.Replace(text, @"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]", "");
        return text;
    }

    public ClawGUI()
    {
        this.Text = "Claw Code";
        this.Size = new Size(850, 720);
        this.MinimumSize = new Size(500, 400);
        this.BackColor = BG;
        this.Font = new Font("Segoe UI", 10);
        this.StartPosition = FormStartPosition.CenterScreen;
        BuildUI();
        StartClaw();
    }

    private void BuildUI()
    {
        // Title bar
        Panel titleBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(22, 22, 22) };
        Label title = new Label
        {
            Text = "Claw Code",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 14)
        };
        titleBar.Controls.Add(title);

        // Chat scroll area
        scrollContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BG,
            AutoScroll = true
        };

        messagesPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            BackColor = BG,
            Padding = new Padding(20, 16, 20, 16)
        };

        scrollContainer.Controls.Add(messagesPanel);
        scrollContainer.Resize += (s, e) => messagesPanel.Width = scrollContainer.ClientSize.Width;

        // Input bar
        Panel inputPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = Color.FromArgb(22, 22, 22)
        };

        // Input wrapper with rounded look
        Panel inputWrapper = new Panel
        {
            BackColor = INPUT_BG,
            Height = 40
        };

        inputBox = new TextBox
        {
            BackColor = INPUT_BG,
            ForeColor = Color.White,
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 11),
            Dock = DockStyle.Fill
        };
        inputBox.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; SendMessage(); }
        };
        inputWrapper.Controls.Add(inputBox);

        sendButton = new Button
        {
            Text = "Send",
            BackColor = SEND_CLR,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Width = 85,
            Cursor = Cursors.Hand,
            Dock = DockStyle.Right
        };
        sendButton.FlatAppearance.BorderSize = 0;
        sendButton.Click += (s, e) => SendMessage();

        inputPanel.Controls.Add(inputWrapper);
        inputPanel.Controls.Add(sendButton);

        void LayoutInput()
        {
            int pad = 14;
            int h = inputPanel.ClientSize.Height;
            int wrapH = 40;
            int btnW = 85;
            int totalW = inputPanel.ClientSize.Width;
            sendButton.SetBounds(totalW - btnW - pad, (h - wrapH) / 2, btnW, wrapH);
            inputWrapper.SetBounds(pad, (h - wrapH) / 2, totalW - btnW - pad * 3, wrapH);
            inputBox.SetBounds(10, 6, inputWrapper.Width - 20, 28);
        }
        inputPanel.Resize += (s, e) => LayoutInput();
        inputPanel.HandleCreated += (s, e) => LayoutInput();

        this.Controls.Add(scrollContainer);
        this.Controls.Add(inputPanel);
        this.Controls.Add(titleBar);
    }

    private void AddMessage(string text, bool isUser)
    {
        if (messagesPanel.InvokeRequired) { messagesPanel.Invoke(new Action(() => AddMessage(text, isUser))); return; }

        int maxBubbleW = Math.Max(200, (int)(messagesPanel.ClientSize.Width * 0.70));

        Panel row = new Panel
        {
            BackColor = BG,
            Margin = new Padding(0, 6, 0, 6),
            Width = messagesPanel.ClientSize.Width - 40
        };

        Label bubble = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(maxBubbleW, 0),
            Font = new Font("Segoe UI", 10.5f),
            ForeColor = Color.FromArgb(240, 240, 240),
            BackColor = isUser ? USER_CLR : AI_CLR,
            Padding = new Padding(14, 10, 14, 10)
        };

        row.Controls.Add(bubble);
        row.Height = bubble.Height + 4;

        void PlaceBubble()
        {
            int rw = row.Width;
            bubble.MaximumSize = new Size((int)(rw * 0.70), 0);
            bubble.Location = isUser
                ? new Point(rw - bubble.Width - 2, 2)
                : new Point(2, 2);
            row.Height = bubble.Height + 4;
        }

        row.Resize += (s, e) => PlaceBubble();
        PlaceBubble();

        if (!isUser) currentResponseLabel = bubble;

        messagesPanel.Controls.Add(row);
        ScrollToBottom();
    }

    private void UpdateCurrentResponse(string text)
    {
        if (currentResponseLabel == null) return;
        if (currentResponseLabel.InvokeRequired)
        {
            currentResponseLabel.Invoke(new Action(() => UpdateCurrentResponse(text)));
            return;
        }
        if (string.IsNullOrWhiteSpace(text)) return;
        currentResponseLabel.Text = text;
        // resize parent row
        if (currentResponseLabel.Parent != null)
            currentResponseLabel.Parent.Height = currentResponseLabel.Height + 4;
        ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        if (scrollContainer.InvokeRequired) { scrollContainer.Invoke(new Action(ScrollToBottom)); return; }
        if (messagesPanel.Controls.Count > 0)
            scrollContainer.ScrollControlIntoView(messagesPanel.Controls[messagesPanel.Controls.Count - 1]);
    }

    private void SendMessage()
    {
        string msg = inputBox.Text.Trim();
        if (string.IsNullOrEmpty(msg) || clawInput == null || waitingForResponse) return;
        inputBox.Clear();
        AddMessage(msg, isUser: true);
        AddMessage("thinking...", isUser: false);
        waitingForResponse = true;
        Task.Run(() => { try { clawInput.WriteLine(msg); clawInput.Flush(); } catch { } });
    }

    private void StartClaw()
    {
        try
        {
            clawProcess = new Process();
            clawProcess.StartInfo = new ProcessStartInfo
            {
                FileName = CLAW_PATH,
                Arguments = "--model qwen2.5-coder:7b",
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            clawProcess.StartInfo.EnvironmentVariables["HOME"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            clawProcess.StartInfo.EnvironmentVariables["ANTHROPIC_BASE_URL"] = "http://localhost:11434";
            clawProcess.StartInfo.EnvironmentVariables["ANTHROPIC_API_KEY"] = "ollama";
            // Force claw to not use color
            clawProcess.StartInfo.EnvironmentVariables["NO_COLOR"] = "1";
            clawProcess.StartInfo.EnvironmentVariables["TERM"] = "dumb";

            clawProcess.Start();
            clawInput = clawProcess.StandardInput;

            Task.Run(async () =>
            {
                var reader = clawProcess.StandardOutput;
                char[] buf = new char[512];
                string buffer = "";
                bool startupDone = false;

                while (true)
                {
                    int read = await reader.ReadAsync(buf, 0, buf.Length);
                    if (read == 0) break;

                    buffer += new string(buf, 0, read);
                    string clean = StripAnsi(buffer);

                    if (!startupDone)
                    {
                        // startup done once we see the first prompt
                        if (clean.Contains("\n> ") || clean.TrimEnd().EndsWith("> "))
                        {
                            startupDone = true;
                            buffer = "";
                        }
                        continue;
                    }

                    if (!waitingForResponse) { buffer = ""; continue; }

                    string cleanBuf = StripAnsi(buffer);

                    // Response ends when claw shows the prompt again
                    int promptIdx = cleanBuf.IndexOf("\n> ");
                    if (promptIdx >= 0)
                    {
                        string response = cleanBuf.Substring(0, promptIdx).Trim();
                        if (!string.IsNullOrWhiteSpace(response))
                            UpdateCurrentResponse(response);
                        waitingForResponse = false;
                        buffer = "";
                    }
                    else if (!string.IsNullOrWhiteSpace(cleanBuf))
                    {
                        UpdateCurrentResponse(cleanBuf.Trim());
                    }
                }
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not start claw:\n{ex.Message}", "Error");
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        try { clawProcess?.Kill(); } catch { }
        base.OnFormClosing(e);
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ClawGUI());
    }
}
