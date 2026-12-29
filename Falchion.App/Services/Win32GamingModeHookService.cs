using System.Runtime.InteropServices;

namespace Falchion.App.Services;

/// <summary>
/// Lightweight host-side Win32 WH_KEYBOARD_LL lock for Alt+Tab, Alt+F4, and Win keys.
/// - No USB commands, no kernel driver, no administrator privileges required.
/// - Hook is only installed when Gaming Mode is enabled with at least one active lock.
/// - Zero polling: foreground fullscreen status is queried on demand only when a candidate key is pressed.
/// - Subject to Windows UIPI (cannot intercept keys directed at elevated windows).
/// - Never logs, stores, or transmits keystrokes or window titles.
/// </summary>
internal sealed class Win32GamingModeHookService : IGamingModeHookService
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint LlkhfInjected = 0x10;
    private const uint LlkhfAltDown = 0x20;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly IForegroundWindowChecker _foregroundChecker;
    private readonly GamingModeKeyTracker _tracker = new();
    private readonly LowLevelKeyboardProc _proc;

    private GamingModeConfig _config = new();
    private IntPtr _hookHandle;
    private bool _disposed;

    public Win32GamingModeHookService(IForegroundWindowChecker? foregroundChecker = null)
    {
        _foregroundChecker = foregroundChecker ?? Win32ForegroundWindowChecker.Instance;
        _proc = HookCallback;
    }

    public bool IsHookActive => _hookHandle != IntPtr.Zero;
    public string? LastError { get; private set; }

    public GamingModeHookResult Apply(GamingModeConfig config)
    {
        if (_disposed)
            return new GamingModeHookResult(false, null);

        _config = config;

        if (!config.ShouldInstallHook)
        {
            Unhook();
            LastError = null;
            return new GamingModeHookResult(false, null);
        }

        if (!OperatingSystem.IsWindows())
        {
            Unhook();
            LastError = "Host-side keyboard lock is only available on Windows.";
            return new GamingModeHookResult(false, LastError);
        }

        if (_hookHandle != IntPtr.Zero)
        {
            LastError = null;
            return new GamingModeHookResult(true, null);
        }

        var moduleHandle = GetModuleHandleW(null);
        var handle = SetWindowsHookExW(WhKeyboardLl, _proc, moduleHandle, 0);
        if (handle == IntPtr.Zero)
        {
            var errorCode = Marshal.GetLastWin32Error();
            _tracker.Reset();
            LastError = $"SetWindowsHookEx failed (Win32 error {errorCode}).";
            return new GamingModeHookResult(false, LastError);
        }

        _hookHandle = handle;
        LastError = null;
        return new GamingModeHookResult(true, null);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _config = new GamingModeConfig();
        Unhook();
    }

    private void Unhook()
    {
        _tracker.Reset();
        var handle = _hookHandle;
        _hookHandle = IntPtr.Zero;
        if (handle != IntPtr.Zero && OperatingSystem.IsWindows())
            UnhookWindowsHookEx(handle);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && lParam != IntPtr.Zero)
        {
            try
            {
                var msg = wParam.ToInt32();
                bool? isKeyDown = msg switch
                {
                    WmKeyDown or WmSysKeyDown => true,
                    WmKeyUp or WmSysKeyUp => false,
                    _ => null
                };

                if (isKeyDown is { } down)
                {
                    var info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                    var altDown = (info.Flags & LlkhfAltDown) != 0;
                    var isInjected = (info.Flags & LlkhfInjected) != 0;

                    if (_tracker.Evaluate(
                            _config,
                            down,
                            unchecked((int)info.VkCode),
                            altDown,
                            isInjected,
                            _foregroundChecker.IsFullscreenWindowActive))
                    {
                        return new IntPtr(1);
                    }
                }
            }
            catch
            {
                // Never break keyboard input or crash the app from a hook callback.
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
}

internal sealed class Win32ForegroundWindowChecker : IForegroundWindowChecker
{
    public static readonly Win32ForegroundWindowChecker Instance = new();

    private const int GwlStyle = -16;
    private const uint WsCaption = 0x00C00000;
    private const uint MonitorDefaultToNearest = 2;

    public bool IsFullscreenWindowActive()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || hwnd == GetDesktopWindow() || hwnd == GetShellWindow())
            return false;

        if (!IsWindowVisible(hwnd) || IsIconic(hwnd))
            return false;

        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == (uint)Environment.ProcessId)
            return false;

        if (IsShellWindowClass(hwnd))
            return false;

        if (!GetWindowRect(hwnd, out var rect))
            return false;

        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
            return false;

        var monitorInfo = new MonitorInfo { CbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref monitorInfo))
            return false;

        var coversMonitor =
            rect.Left <= monitorInfo.RcMonitor.Left &&
            rect.Top <= monitorInfo.RcMonitor.Top &&
            rect.Right >= monitorInfo.RcMonitor.Right &&
            rect.Bottom >= monitorInfo.RcMonitor.Bottom;

        if (!coversMonitor)
            return false;

        // Avoid treating a normal maximized captioned window (e.g. with auto-hide taskbar) as fullscreen.
        var style = unchecked((uint)GetWindowLongW(hwnd, GwlStyle));
        if ((style & WsCaption) == WsCaption && IsZoomed(hwnd))
            return false;

        return true;
    }

    private static bool IsShellWindowClass(IntPtr hwnd)
    {
        var buffer = new char[64];
        var len = GetClassNameW(hwnd, buffer, buffer.Length);
        if (len <= 0)
            return false;

        var className = buffer.AsSpan(0, len);
        return className.SequenceEqual("Progman") ||
               className.SequenceEqual("WorkerW") ||
               className.SequenceEqual("Shell_TrayWnd") ||
               className.SequenceEqual("Shell_SecondaryTrayWnd");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int CbSize;
        public Rect RcMonitor;
        public Rect RcWork;
        public uint DwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MonitorInfo lpmi);

    [DllImport("user32.dll")]
    private static extern int GetWindowLongW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr hWnd, [Out] char[] lpClassName, int nMaxCount);
}
