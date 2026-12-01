using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class MainForm : Form
{
    private const int HotkeyId = 1;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const uint InputKeyboard = 1;
    private const uint KeyeventfExtendedKey = 0x0001;
    private const uint KeyeventfKeyUp = 0x0002;
    private const ushort VkRight = 0x27;

    private readonly Label statusLabel;
    private readonly Timer focusTimer;
    private readonly NotifyIcon trayIcon;
    private bool rightHeld;

    public MainForm()
    {
        Text = "B站 3 倍速锁定";
        ClientSize = new Size(480, 238);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Font = new Font("Microsoft YaHei UI", 10F);

        var helpLabel = new Label
        {
            AutoSize = false,
            Bounds = new Rectangle(20, 18, 440, 126),
            Text = "使用方法\r\n\r\n1. 切到哔哩哔哩并播放视频。\r\n2. 按 F6：模拟持续按住 →，锁定 3 倍速。\r\n3. 再按 F6：取消。切走窗口也会自动取消。"
        };
        Controls.Add(helpLabel);

        statusLabel = new Label
        {
            AutoSize = false,
            Bounds = new Rectangle(20, 151, 320, 40),
            Text = "状态：未锁定",
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
        };
        Controls.Add(statusLabel);

        var releaseButton = new Button
        {
            Text = "取消锁定",
            Bounds = new Rectangle(355, 151, 105, 36)
        };
        releaseButton.Click += delegate { ReleaseRight(); };
        Controls.Add(releaseButton);

        var menu = new ContextMenuStrip();
        menu.Items.Add("显示窗口", null, delegate { ShowWindow(); });
        menu.Items.Add("取消锁定", null, delegate { ReleaseRight(); });
        menu.Items.Add("退出", null, delegate { Close(); });

        trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "B站 3 倍速锁定（F6 切换）",
            ContextMenuStrip = menu,
            Visible = true
        };
        trayIcon.DoubleClick += delegate { ShowWindow(); };

        focusTimer = new Timer { Interval = 250 };
        focusTimer.Tick += delegate
        {
            if (rightHeld && !IsBilibiliForeground())
                ReleaseRight("状态：已因切换窗口自动取消");
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (!RegisterHotKey(Handle, HotkeyId, ModNoRepeat, (uint)Keys.F6))
        {
            MessageBox.Show(this, "F6 全局快捷键注册失败，可能被其他程序占用。",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            if (rightHeld)
            {
                ReleaseRight();
            }
            else if (!IsBilibiliForeground())
            {
                statusLabel.Text = "状态：请先切到哔哩哔哩窗口";
            }
            else if (SendRight(false))
            {
                rightHeld = true;
                statusLabel.Text = "状态：3 倍速已锁定（F6 取消）";
                focusTimer.Start();
            }
            else
            {
                statusLabel.Text = "状态：按键发送失败，错误 " + Marshal.GetLastWin32Error();
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized)
            Hide();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ReleaseRight();
        focusTimer.Stop();
        UnregisterHotKey(Handle, HotkeyId);
        trayIcon.Visible = false;
        trayIcon.Dispose();
        base.OnFormClosed(e);
    }

    private void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void ReleaseRight()
    {
        ReleaseRight("状态：未锁定");
    }

    private void ReleaseRight(string message)
    {
        if (rightHeld)
        {
            SendRight(true);
            rightHeld = false;
        }
        focusTimer.Stop();
        statusLabel.Text = message;
    }

    private static bool SendRight(bool keyUp)
    {
        var input = new INPUT();
        input.type = InputKeyboard;
        input.U = new InputUnion();
        input.U.ki = new KEYBDINPUT
        {
            wVk = VkRight,
            wScan = 0,
            dwFlags = KeyeventfExtendedKey | (keyUp ? KeyeventfKeyUp : 0),
            time = 0,
            dwExtraInfo = UIntPtr.Zero
        };
        var inputs = new[] { input };
        return SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT))) == 1;
    }

    private static bool IsBilibiliForeground()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
            return false;

        uint processId;
        GetWindowThreadProcessId(hwnd, out processId);
        try
        {
            using (var process = Process.GetProcessById((int)processId))
            {
                if (process.ProcessName.IndexOf("bilibili", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
        }
        catch
        {
            // 进程可能刚刚退出，继续使用窗口标题判断。
        }

        var title = new StringBuilder(512);
        GetWindowText(hwnd, title, title.Capacity);
        string text = title.ToString();
        return text.IndexOf("哔哩哔哩", StringComparison.OrdinalIgnoreCase) >= 0
            || text.IndexOf("bilibili", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, INPUT[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        // Windows 按联合体的最大成员计算 INPUT 尺寸；缺少 mi 会使 SendInput 返回错误 87。
        [FieldOffset(0)]
        public MOUSEINPUT mi;

        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
