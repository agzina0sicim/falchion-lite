using System.Runtime.InteropServices;

namespace Falchion.App.Services;

/// <summary>
/// Single hidden Win32 message window on the UI thread providing:
/// 1) Real Windows toast/balloon notifications via Shell_NotifyIconW (without modifying the app TrayIcon).
/// 2) USB HID plug-and-play events via RegisterDeviceNotificationW (even while minimized in tray).
/// </summary>
internal sealed class WindowsPlatformHost : INotificationService, IDisposable
{
    private const string WindowClassName = "FalchionLitePlatformHost";
    private const uint WmDestroy = 0x0002;
    private const uint WmDeviceChange = 0x0219;
    private const uint WmNotifyCallback = 0x8000 + 42;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const uint DbtDevTypDeviceInterface = 0x00000005;
    private const uint DeviceNotifyWindowHandle = 0x00000000;

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;
    private const uint NiifWarning = 0x00000002;
    private const uint NiifError = 0x00000003;
    private const uint NiifRespectQuietTime = 0x00000080;
    private const int NinBalloonTimeout = 0x0404;
    private const int NinBalloonUserClick = 0x0405;
    private const uint BalloonIconId = 9001;
    private const uint IdiApplication = 32512;

    // GUID_DEVINTERFACE_HID
    private static readonly Guid HidInterfaceGuid = new("4D1E55B2-F16F-11CF-88CB-001111000030");

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private readonly Action _onFalchionDeviceChanged;
    private readonly Action? _onNotificationClicked;
    private readonly WndProcDelegate _wndProcDelegate;
    private readonly IntPtr _hInstance;
    private readonly IntPtr _appIcon;
    private readonly bool _ownsAppIcon;
    private IntPtr _hWnd;
    private IntPtr _devNotifyHandle;
    private bool _balloonIconAdded;
    private bool _classRegistered;
    private bool _disposed;

    public WindowsPlatformHost(Action onFalchionDeviceChanged, Action? onNotificationClicked = null)
    {
        _onFalchionDeviceChanged = onFalchionDeviceChanged;
        _onNotificationClicked = onNotificationClicked;
        _wndProcDelegate = WndProc;

        if (!OperatingSystem.IsWindows())
            return;

        _hInstance = GetModuleHandleW(null);
        (_appIcon, _ownsAppIcon) = LoadAppIcon();
        TryCreateWindow();
    }

    public void ShowNotification(string title, string message, NotificationKind kind = NotificationKind.Info)
    {
        if (_disposed || !OperatingSystem.IsWindows() || _hWnd == IntPtr.Zero)
            return;

        var infoFlags = kind switch
        {
            NotificationKind.Warning => NiifWarning | NiifRespectQuietTime,
            NotificationKind.Error => NiifError | NiifRespectQuietTime,
            _ => NiifInfo | NiifRespectQuietTime
        };

        var data = new NotifyIconDataW
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconDataW>(),
            hWnd = _hWnd,
            uID = BalloonIconId,
            uFlags = NifMessage | NifIcon | NifTip | NifInfo,
            uCallbackMessage = WmNotifyCallback,
            hIcon = _appIcon,
            szTip = Truncate(AppIdentity.DisplayName, 127),
            szInfoTitle = Truncate(title, 63),
            szInfo = Truncate(message, 255),
            uTimeoutOrVersion = 10000,
            dwInfoFlags = infoFlags
        };

        if (!_balloonIconAdded)
        {
            _balloonIconAdded = Shell_NotifyIconW(NimAdd, ref data);
        }
        else
        {
            if (!Shell_NotifyIconW(NimModify, ref data))
                _balloonIconAdded = Shell_NotifyIconW(NimAdd, ref data);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (!OperatingSystem.IsWindows())
            return;

        RemoveBalloonIcon();

        if (_devNotifyHandle != IntPtr.Zero)
        {
            UnregisterDeviceNotification(_devNotifyHandle);
            _devNotifyHandle = IntPtr.Zero;
        }

        if (_hWnd != IntPtr.Zero)
        {
            DestroyWindow(_hWnd);
            _hWnd = IntPtr.Zero;
        }

        if (_classRegistered)
        {
            UnregisterClassW(WindowClassName, _hInstance);
            _classRegistered = false;
        }

        if (_ownsAppIcon && _appIcon != IntPtr.Zero)
            DestroyIcon(_appIcon);
    }

    private void TryCreateWindow()
    {
        var wc = new WndClassExW
        {
            cbSize = (uint)Marshal.SizeOf<WndClassExW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance = _hInstance,
            lpszClassName = WindowClassName
        };

        if (RegisterClassExW(ref wc) != 0)
            _classRegistered = true;

        _hWnd = CreateWindowExW(
            0,
            WindowClassName,
            WindowClassName,
            0x80000000, // WS_POPUP (never shown)
            0, 0, 0, 0,
            IntPtr.Zero,
            IntPtr.Zero,
            _hInstance,
            IntPtr.Zero);

        if (_hWnd == IntPtr.Zero)
            return;

        var filter = new DevBroadcastDeviceInterfaceW
        {
            dbcc_size = Marshal.SizeOf<DevBroadcastDeviceInterfaceW>(),
            dbcc_devicetype = DbtDevTypDeviceInterface,
            dbcc_reserved = 0,
            dbcc_classguid = HidInterfaceGuid
        };

        var ptr = Marshal.AllocHGlobal(filter.dbcc_size);
        try
        {
            Marshal.StructureToPtr(filter, ptr, fDeleteOld: false);
            _devNotifyHandle = RegisterDeviceNotificationW(_hWnd, ptr, DeviceNotifyWindowHandle);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmDeviceChange)
        {
            var evt = wParam.ToInt32();
            if ((evt == DbtDeviceArrival || evt == DbtDeviceRemoveComplete) &&
                lParam != IntPtr.Zero &&
                IsFalchionHidEvent(lParam))
            {
                _onFalchionDeviceChanged();
            }
            return IntPtr.Zero;
        }

        if (msg == WmNotifyCallback)
        {
            var notifyEvent = lParam.ToInt32() & 0xFFFF;
            if (notifyEvent == NinBalloonUserClick)
            {
                RemoveBalloonIcon();
                _onNotificationClicked?.Invoke();
            }
            else if (notifyEvent == NinBalloonTimeout)
            {
                RemoveBalloonIcon();
            }
            return IntPtr.Zero;
        }

        if (msg == WmDestroy)
            return IntPtr.Zero;

        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void ClearNotificationIcon()
    {
        if (_disposed || !OperatingSystem.IsWindows())
            return;

        RemoveBalloonIcon();
    }

    private void RemoveBalloonIcon()
    {
        if (!_balloonIconAdded || _hWnd == IntPtr.Zero)
            return;

        var data = new NotifyIconDataW
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconDataW>(),
            hWnd = _hWnd,
            uID = BalloonIconId
        };
        Shell_NotifyIconW(NimDelete, ref data);
        _balloonIconAdded = false;
    }

    private static bool IsFalchionHidEvent(IntPtr lParam)
    {
        var size = Marshal.ReadInt32(lParam, 0);
        var deviceType = (uint)Marshal.ReadInt32(lParam, 4);
        if (deviceType != DbtDevTypDeviceInterface || size <= 28)
            return false;

        var name = Marshal.PtrToStringUni(lParam + 28);
        if (string.IsNullOrEmpty(name))
            return false;

        return name.Contains("VID_0B05", StringComparison.OrdinalIgnoreCase) &&
               (name.Contains("PID_193C", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("PID_193E", StringComparison.OrdinalIgnoreCase));
    }

    private static (IntPtr Icon, bool Owned) LoadAppIcon()
    {
        var exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath))
        {
            var extracted = ExtractIconW(IntPtr.Zero, exePath, 0);
            if (extracted != IntPtr.Zero && extracted != new IntPtr(1))
                return (extracted, true);
        }

        return (LoadIconW(IntPtr.Zero, new IntPtr(IdiApplication)), false);
    }

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..maxLen];

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassExW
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
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevBroadcastDeviceInterfaceW
    {
        public int dbcc_size;
        public uint dbcc_devicetype;
        public uint dbcc_reserved;
        public Guid dbcc_classguid;
        public char dbcc_name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconDataW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WndClassExW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterDeviceNotificationW(IntPtr hRecipient, IntPtr notificationFilter, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnregisterDeviceNotification(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIconW(IntPtr hInst, string lpszExeFileName, uint nIconIndex);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconDataW lpData);
}
