using System.Runtime.InteropServices;
using MyOne.Core;

namespace MyOne.Desktop.Services;

/// <summary>Windows 全局热键：独立消息线程 + RegisterHotKey（需求 FR-HK-01/02）。</summary>
public sealed class HotKeyService : IDisposable
{
    private const int WmHotKey = 0x0312;
    private const uint WmQuit = 0x0012;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const int HotKeyId = 0x4D31;

    private readonly ManualResetEventSlim _ready = new(false);
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hwnd;
    private volatile bool _succeeded;
    private string? _error;
    private uint _modifiers;
    private uint _virtualKey;
    private WndProcDelegate? _wndProc;

    public event Action? Pressed;

    public bool Register(string gesture, out string? error)
    {
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "当前平台不支持全局热键";
            return false;
        }

        if (!TryParseGesture(gesture, out _modifiers, out _virtualKey, out error))
        {
            return false;
        }

        _thread = new Thread(ThreadMain)
        {
            IsBackground = true,
            Name = "MyOne.HotKey"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();

        if (!_ready.Wait(TimeSpan.FromSeconds(3)))
        {
            error = "热键线程启动超时";
            return false;
        }

        if (!_succeeded)
        {
            error ??= "热键注册失败（可能已被其他程序占用）";
            return false;
        }

        return true;
    }

    private void ThreadMain()
    {
        try
        {
            _threadId = GetCurrentThreadId();
            _wndProc = WndProc;

            var className = "MyOneHotKeyWindow_" + Guid.NewGuid().ToString("N")[..8];
            var hInstance = GetModuleHandleW(null);

            var windowClass = new WndClassEx
            {
                cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = hInstance,
                lpszClassName = className
            };

            if (RegisterClassExW(ref windowClass) == 0)
            {
                _error = "注册热键窗口类失败";
                return;
            }

            _hwnd = CreateWindowExW(0, className, "MyOneHotKey", 0, 0, 0, 0, 0, HwndMessage, IntPtr.Zero, hInstance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero)
            {
                _error = "创建热键消息窗口失败";
                return;
            }

            _succeeded = RegisterHotKey(_hwnd, HotKeyId, _modifiers | ModNoRepeat, _virtualKey);
            if (!_succeeded)
            {
                _error = $"热键注册失败（可能已被其他程序占用）：{DescribeGesture()}";
                return;
            }

            _ready.Set();

            while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessageW(ref message);
            }

            UnregisterHotKey(_hwnd, HotKeyId);
            DestroyWindow(_hwnd);
            UnregisterClassW(className, hInstance);
        }
        catch (Exception ex)
        {
            _error = ex.Message;
            Diag.Log($"热键线程异常：{ex}");
        }
        finally
        {
            _ready.Set();
        }
    }

    private IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == WmHotKey)
        {
            try
            {
                Pressed?.Invoke();
            }
            catch (Exception ex)
            {
                Diag.Log($"热键回调异常：{ex.Message}");
            }

            return IntPtr.Zero;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private string DescribeGesture() => $"{_modifiers}|{_virtualKey}";

    public void Dispose()
    {
        if (_thread is { IsAlive: true } && _threadId != 0)
        {
            PostThreadMessageW(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(TimeSpan.FromSeconds(2));
        }

        _ready.Dispose();
    }

    /// <summary>解析形如 Win+` / Ctrl+Shift+M / Alt+F4 的快捷键文本。</summary>
    public static bool TryParseGesture(string? gesture, out uint modifiers, out uint virtualKey, out string? error)
    {
        modifiers = 0;
        virtualKey = 0;
        error = null;

        if (string.IsNullOrWhiteSpace(gesture))
        {
            error = "热键为空";
            return false;
        }

        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            error = "热键至少需要一个修饰键，例如 Win+`";
            return false;
        }

        var keyPart = parts[^1];

        foreach (var modifier in parts[..^1])
        {
            switch (modifier.ToLowerInvariant())
            {
                case "win":
                case "windows":
                    modifiers |= ModWin;
                    break;
                case "ctrl":
                case "control":
                    modifiers |= ModControl;
                    break;
                case "alt":
                    modifiers |= ModAlt;
                    break;
                case "shift":
                    modifiers |= ModShift;
                    break;
                default:
                    error = $"未知修饰键：{modifier}";
                    return false;
            }
        }

        if (modifiers == 0)
        {
            error = "热键至少需要一个修饰键";
            return false;
        }

        if (!TryParseVirtualKey(keyPart, out virtualKey))
        {
            error = $"不支持的按键：{keyPart}";
            return false;
        }

        return true;
    }

    private static bool TryParseVirtualKey(string keyPart, out uint virtualKey)
    {
        virtualKey = 0;

        if (keyPart.Length == 1)
        {
            var ch = char.ToUpperInvariant(keyPart[0]);

            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                virtualKey = ch;
                return true;
            }

            virtualKey = ch switch
            {
                '`' or '~' => 0xC0,
                '-' => 0xBD,
                '=' => 0xBB,
                '[' => 0xDB,
                ']' => 0xDD,
                '\\' => 0xDC,
                ';' => 0xBA,
                '\'' => 0xDE,
                ',' => 0xBC,
                '.' => 0xBE,
                '/' => 0xBF,
                _ => 0
            };

            return virtualKey != 0;
        }

        if (keyPart.StartsWith('F') &&
            int.TryParse(keyPart[1..], out var functionKey) &&
            functionKey is >= 1 and <= 24)
        {
            virtualKey = (uint)(0x70 + functionKey - 1);
            return true;
        }

        switch (keyPart.ToLowerInvariant())
        {
            case "space":
                virtualKey = 0x20;
                return true;
            case "tab":
                virtualKey = 0x09;
                return true;
            case "enter":
            case "return":
                virtualKey = 0x0D;
                return true;
            case "esc":
            case "escape":
                virtualKey = 0x1B;
                return true;
            case "backspace":
                virtualKey = 0x08;
                return true;
            case "delete":
            case "del":
                virtualKey = 0x2E;
                return true;
            case "insert":
                virtualKey = 0x2D;
                return true;
            case "home":
                virtualKey = 0x24;
                return true;
            case "end":
                virtualKey = 0x23;
                return true;
            case "pageup":
                virtualKey = 0x21;
                return true;
            case "pagedown":
                virtualKey = 0x22;
                return true;
            case "left":
                virtualKey = 0x25;
                return true;
            case "up":
                virtualKey = 0x26;
                return true;
            case "right":
                virtualKey = 0x27;
                return true;
            case "down":
                virtualKey = 0x28;
                return true;
            default:
                return false;
        }
    }

    private const int HwndMessage = -3;

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetMessageW(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool TranslateMessage(ref Msg lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr DispatchMessageW(ref Msg lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);
}
