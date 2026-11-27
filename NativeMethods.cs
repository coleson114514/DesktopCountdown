using System.Runtime.InteropServices;
using System.Text;

namespace DesktopCountdown;

internal static class NativeMethods
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const byte LWA_ALPHA = 0x02;

    public const int WM_HOTKEY = 0x0312;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_SYSCOMMAND = 0x0112;
    public const int SC_MINIMIZE = 0xF020;
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_NOREPEAT = 0x4000;

    public const uint VK_D = 0x44;
    public const uint VK_M = 0x4D;
    public const uint VK_Q = 0x51;
    public const uint VK_UP = 0x26;
    public const uint VK_DOWN = 0x28;
    public const uint VK_ESCAPE = 0x1B;



    public const uint RDW_INVALIDATE = 0x0001;
    public const uint RDW_ERASE = 0x0004;
    public const uint RDW_ALLCHILDREN = 0x0080;
    public const uint RDW_UPDATENOW = 0x0100;
    public const uint RDW_ERASENOW = 0x0200;

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public static readonly IntPtr HWND_BOTTOM = new(1);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    /// <summary>注册一条全局唯一消息，用于「第二个实例叫醒第一个实例」。</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterWindowMessage(string lpString);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern IntPtr GetThreadDesktop(uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserObjectInformation(IntPtr hObj, int nIndex, StringBuilder pvInfo, uint nLength, out uint lpnLengthNeeded);

    /// <summary>返回窗口站/桌面名（如 "Service-0x0-xxx$\Default" 或 "WinSta0\Default"），用于诊断。</summary>
    public static string GetUserObjectName(IntPtr handle)
    {
        var sb = new StringBuilder(256);
        if (!GetUserObjectInformation(handle, 2, sb, 256, out _)) return "?";
        return sb.ToString();
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string? className, string? windowName);

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool InvalidateRect(IntPtr hWnd, ref Rect lpRect, bool bErase);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

    public const uint GA_ROOT = 2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string? pvParam, uint fWinIni);

    private const uint SPI_GETDESKWALLPAPER = 0x0073;
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_SENDCHANGE = 0x0002;

    private static IntPtr _cachedWorkerW = IntPtr.Zero;

    /// <summary>缓存结果，并在每次使用时校验缓存仍可见，避免挂到失效的 WorkerW 上。</summary>
    public static IntPtr GetDesktopWorkerW()
    {
        // 注意：Win11 的壁纸层 WorkerW 通常 IsWindowVisible 返回 False（壁纸由系统合成器绘制，
        // 不占用可见窗口标志），但仍是我们需要的挂载目标。因此缓存校验只看窗口句柄是否仍有效。
        if (_cachedWorkerW != IntPtr.Zero && IsWindow(_cachedWorkerW))
            return _cachedWorkerW;
        _cachedWorkerW = FindDesktopWorkerW();
        return _cachedWorkerW;
    }

    /// <summary>找到桌面图层 WorkerW，使窗口位于壁纸之上、应用窗口之后；找不到返回 0（调用方用顶层窗口兜底）。</summary>
    private static IntPtr FindDesktopWorkerW()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;

        // 桌面上可能堆积多个 WorkerW（多次 0x052C、explorer 重启等），逐个按条件挑选：
        // 必须可见、尺寸接近屏幕、且不包含桌面图标层 SHELLDLL_DefView。
        IntPtr found = FindSuitableWorkerW();
        if (found == IntPtr.Zero)
        {
            // 桌面上还没有壁纸层 WorkerW 时，让 Progman 生成一个
            SendMessageTimeout(progman, 0x052C, UIntPtr.Zero, IntPtr.Zero, 0x0002, 1000, out _);
            found = FindSuitableWorkerW();
        }
        return found;
    }

    /// <summary>在全部顶层窗口中挑选「壁纸层」WorkerW。</summary>
    private static IntPtr FindSuitableWorkerW()
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            var cls = new StringBuilder(64);
            GetClassName(hWnd, cls, cls.Capacity);
            if (cls.ToString() != "WorkerW") return true;
            if (FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return true;
            GetWindowRect(hWnd, out Rect r);
            if (r.Width >= 400 && r.Height >= 300)
            {
                found = hWnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>强制重绘桌面，清除分层窗口销毁后残留的像素。</summary>
    public static void RefreshDesktop(Rect? area = null)
    {
        uint flags = RDW_INVALIDATE | RDW_ERASE | RDW_UPDATENOW | RDW_ALLCHILDREN | RDW_ERASENOW;

        if (area.HasValue)
        {
            // 拖动时只重画旧位置，且不重置壁纸（重置壁纸会让桌面闪一下）
            Rect rect = area.Value;
            InvalidateRect(IntPtr.Zero, ref rect, true);
            RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, flags);
            IntPtr worker = GetDesktopWorkerW();
            if (worker != IntPtr.Zero) RedrawWindow(worker, IntPtr.Zero, IntPtr.Zero, flags);
            return;
        }

        RedrawWindow(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, flags);

        IntPtr desktop = GetDesktopWorkerW();
        if (desktop != IntPtr.Zero)
            RedrawWindow(desktop, IntPtr.Zero, IntPtr.Zero, flags);

        // 注意：不要在这里重置壁纸——SPI_SETDESKWALLPAPER 会让桌面闪一下，
        // 而且会触发系统重新排列壁纸层窗口，可能把卡片盖住。
    }

    /// <summary>把卡片窗口重新挂到桌面层 WorkerW 的最上方（仍位于所有应用窗口之下）。</summary>
    public static void AttachToDesktop(IntPtr hwnd)
    {
        IntPtr desktop = GetDesktopWorkerW();
        if (desktop == IntPtr.Zero || GetParent(hwnd) == desktop) return;
        SetParent(hwnd, desktop);
        SetWindowPos(hwnd, new IntPtr(1), 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>把拖到桌面的卡片收回为普通置底窗口（拖动过程中用，避免鼠标捕获被父窗口打断）。</summary>
    public static void DetachFromDesktop(IntPtr hwnd)
    {
        if (GetParent(hwnd) == IntPtr.Zero) return;
        SetParent(hwnd, IntPtr.Zero);
        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    // ── 第二个实例叫醒第一个实例 ──

    private const string WakeMessageName = "DesktopCountdown_ShowConfig_v1";
    private static uint _wakeMessage;

    /// <summary>用于识别本程序主窗口的标题，第二个实例靠它找到第一个实例。</summary>
    public const string HostWindowTitle = "DesktopCountdownWidget";

    public static uint WakeMessage => _wakeMessage != 0 ? _wakeMessage : _wakeMessage = RegisterWindowMessage(WakeMessageName);

    /// <summary>广播「打开配置页」消息；桌面层上的卡片窗口收不到广播，因此同时定向发送。</summary>
    public static void BroadcastShowConfig()
    {
        uint msg = WakeMessage;
        if (msg == 0) return;

        // 卡片贴在 WorkerW 下，EnumWindows 找得到，但广播消息被父窗口拦掉，这里显式找一遍
        IntPtr widget = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            var title = new StringBuilder(256);
            GetWindowText(hWnd, title, title.Capacity);
            if (title.ToString() != HostWindowTitle) return true;
            widget = hWnd;
            return false;
        }, IntPtr.Zero);

        if (widget != IntPtr.Zero)
            PostMessage(widget, msg, UIntPtr.Zero, IntPtr.Zero);

        // 广播兜底：不依赖窗口层级，任何本程序的顶层窗口都能收到
        PostMessage(new IntPtr(0xFFFF), msg, UIntPtr.Zero, IntPtr.Zero);
    }
}
