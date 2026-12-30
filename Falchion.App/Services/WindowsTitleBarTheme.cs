using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Falchion.App.Services;

internal static class WindowsTitleBarTheme
{
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const uint WmNcActivate = 0x0086;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    // COLORREF = 0x00BBGGRR
    private static readonly uint LightCaptionColor = ToColorRef(0xF4, 0xF5, 0xF7); // #F4F5F7 -> 0x00F7F5F4
    private static readonly uint LightTextColor = ToColorRef(0x14, 0x17, 0x1C);    // #14171C -> 0x001C1714
    private static readonly uint LightBorderColor = ToColorRef(0xE1, 0xE5, 0xEC);  // #E1E5EC -> 0x00ECE5E1

    private static readonly uint DarkCaptionColor = ToColorRef(0x0F, 0x12, 0x18);  // #0F1218 -> 0x0018120F
    private static readonly uint DarkTextColor = ToColorRef(0xED, 0xF1, 0xF7);     // #EDF1F7 -> 0x00F7F1ED
    private static readonly uint DarkBorderColor = ToColorRef(0x25, 0x2C, 0x3B);   // #252C3B -> 0x003B2C25

    public static void Apply(Window window)
    {
        if (!OperatingSystem.IsWindows())
            return;

        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
            return;

        var isDark = window.ActualThemeVariant == ThemeVariant.Dark;
        var useDarkMode = isDark ? 1 : 0;

        var hr = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDarkMode, sizeof(int));
        if (hr != 0)
            _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDarkMode, sizeof(int));

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            var captionColor = isDark ? DarkCaptionColor : LightCaptionColor;
            var textColor = isDark ? DarkTextColor : LightTextColor;
            var borderColor = isDark ? DarkBorderColor : LightBorderColor;

            _ = DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(uint));
            _ = DwmSetWindowAttribute(handle, DwmwaTextColor, ref textColor, sizeof(uint));
            _ = DwmSetWindowAttribute(handle, DwmwaBorderColor, ref borderColor, sizeof(uint));
        }

        // Windows 10 builds may not repaint the non-client caption bar until frame-changed and WM_NCACTIVATE fire.
        _ = SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            var active = window.IsActive ? new IntPtr(1) : IntPtr.Zero;
            var inactive = window.IsActive ? IntPtr.Zero : new IntPtr(1);
            _ = SendMessageW(handle, WmNcActivate, inactive, IntPtr.Zero);
            _ = SendMessageW(handle, WmNcActivate, active, IntPtr.Zero);
        }
    }

    private static uint ToColorRef(byte r, byte g, byte b) =>
        (uint)(r | (g << 8) | (b << 16));

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref uint pvAttribute, int cbAttribute);

    [DllImport("user32.dll", SetLastError = false)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = false)]
    private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
