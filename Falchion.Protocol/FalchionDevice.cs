namespace Falchion.Protocol;

public static class FalchionDevice
{
    public const int VendorId = 0x0B05;
    public const int Wired = 0x193C;
    public const int Wireless = 0x193E;
    public const int VendorPage = 0xFF00;

    public static bool IsTarget(int vendorId, int productId) =>
        vendorId == VendorId && productId is Wired or Wireless;
}

// Operations not yet fully verified across captures or not wired to any HID transport.
// Verified single-command builders for measured wired 193C packets live offline in VerifiedCommands.
public enum PendingOperation
{
    Keymap,          // Source table verified (68/68 keys + 5 touch zones); target codes measured for subset only (see VerifiedCommands).
    FnLayer,         // Open: no capture yet.
    WinLock,         // Open on USB level: Alt+Tab (02) and Alt+F4 (02b) sent only 50 55 00 without 51 xx.
    TouchPanel,      // Verified: all 5 zones (C1..C5), LED mode (51 0A), and 7 media/zoom targets (11_touch_all).
    Macro,           // Open: Macros module unavailable/greyed out in Armoury Crate.
    SleepTimer,      // Verified (51 38): 1/2/3/5/10 min and Never; power-save (51 39): Off/LED off/Dim (10_power_all, 05, 05d).
    BatteryWarning,  // Verified (51 3A): Never/10/20/30/40/50 % (10_power_all, 05b).
    ProfileSwitch,   // Partial (51 00): Profile 1 (01) and Profile 5 (05) verified; Profiles 2-4 and Default open.
    ProfileCommit,   // Wired echo verified (50 55 00) after every setting change; no separate save button in AC.
    Lighting         // Partial (51 2C): 10 presets, brightness 0..100, Reactive speed, single-color RGB verified; per-key & palette internals open.
}
