namespace Falchion.Protocol;

public sealed record PhysicalKey(
    string Label, int Row, int Column, int LedIndex, byte AuraCode, byte? HidUsage,
    string? FnFunction = null, int RowSpan = 1, byte? FirmwareKeyCode = null);

public static class DeIsoLayout
{
    public const string Model = "90MP01Y0-BKDA01";
    public const ushort KeyboardUsagePage = 0x07;

    // Columns use the sparse OpenRGB ISO grid. ISO Enter has two cells but just one LED.
    // Aura codes are lighting addresses, never keymap offsets. Fn has no standard usage or remap code.
    // FirmwareKeyCode values are directly measured from 12_keys_de_iso.pcapng (68/68 unique, 1-based IBM-102/104 positions).
    public static IReadOnlyList<PhysicalKey> Keys { get; } = Array.AsReadOnly<PhysicalKey>(
    [
        new("Esc",       0,  0,  0, 0x00, 0x29, FirmwareKeyCode: 0x6E),
        new("1",         0,  1,  5, 0x08, 0x1E, FirmwareKeyCode: 0x02),
        new("2",         0,  2,  8, 0x10, 0x1F, FirmwareKeyCode: 0x03),
        new("3",         0,  3, 13, 0x18, 0x20, FirmwareKeyCode: 0x04),
        new("4",         0,  4, 17, 0x20, 0x21, FirmwareKeyCode: 0x05),
        new("5",         0,  5, 21, 0x28, 0x22, FirmwareKeyCode: 0x06),
        new("6",         0,  6, 25, 0x30, 0x23, FirmwareKeyCode: 0x07),
        new("7",         0,  7, 30, 0x38, 0x24, FirmwareKeyCode: 0x08),
        new("8",         0,  8, 34, 0x40, 0x25, FirmwareKeyCode: 0x09),
        new("9",         0,  9, 38, 0x48, 0x26, FirmwareKeyCode: 0x0A),
        new("0",         0, 10, 42, 0x50, 0x27, FirmwareKeyCode: 0x0B),
        new("ß",         0, 11, 47, 0x58, 0x2D, FirmwareKeyCode: 0x0C),
        new("´",         0, 12, 52, 0x60, 0x2E, FirmwareKeyCode: 0x0D),
        new("Backspace", 0, 13, 57, 0x68, 0x2A, FirmwareKeyCode: 0x0F),
        new("Ins",       0, 15, 64, 0x70, 0x49, FirmwareKeyCode: 0x4B),

        new("Tab",       1,  0,  1, 0x01, 0x2B, FirmwareKeyCode: 0x10),
        new("Q",         1,  2,  9, 0x09, 0x14, "Play/Pause", FirmwareKeyCode: 0x11),
        new("W",         1,  3, 14, 0x11, 0x1A, "Stop", FirmwareKeyCode: 0x12),
        new("E",         1,  4, 18, 0x19, 0x08, "Previous Track", FirmwareKeyCode: 0x13),
        new("R",         1,  5, 22, 0x21, 0x15, "Next Track", FirmwareKeyCode: 0x14),
        new("T",         1,  6, 26, 0x29, 0x17, "Mute", FirmwareKeyCode: 0x15),
        new("Z",         1,  7, 31, 0x31, 0x1C, "Volume Down", FirmwareKeyCode: 0x16),
        new("U",         1,  8, 35, 0x39, 0x18, "Volume Up", FirmwareKeyCode: 0x17),
        new("I",         1,  9, 39, 0x41, 0x0C, FirmwareKeyCode: 0x18),
        new("O",         1, 10, 43, 0x49, 0x12, FirmwareKeyCode: 0x19),
        new("P",         1, 11, 48, 0x51, 0x13, FirmwareKeyCode: 0x1A),
        new("Ü",         1, 12, 53, 0x59, 0x2F, FirmwareKeyCode: 0x1B),
        new("+",         1, 13, 58, 0x61, 0x30, FirmwareKeyCode: 0x1C),
        new("Enter",     1, 14, 61, 0x6A, 0x28, RowSpan: 2, FirmwareKeyCode: 0x2B),
        new("Del",       1, 15, 65, 0x71, 0x4C, FirmwareKeyCode: 0x4C),

        new("Caps Lock", 2,  0,  2, 0x02, 0x39, FirmwareKeyCode: 0x1E),
        new("A",         2,  2, 10, 0x0A, 0x04, "Profile 1", FirmwareKeyCode: 0x1F),
        new("S",         2,  3, 15, 0x12, 0x16, "Profile 2", FirmwareKeyCode: 0x20),
        new("D",         2,  4, 19, 0x1A, 0x07, "Profile 3", FirmwareKeyCode: 0x21),
        new("F",         2,  5, 23, 0x22, 0x09, "Profile 4", FirmwareKeyCode: 0x22),
        new("G",         2,  6, 27, 0x2A, 0x0A, "Profile 5", FirmwareKeyCode: 0x23),
        new("H",         2,  7, 32, 0x32, 0x0B, "Default Profile", FirmwareKeyCode: 0x24),
        new("J",         2,  8, 36, 0x3A, 0x0D, FirmwareKeyCode: 0x25),
        new("K",         2,  9, 40, 0x42, 0x0E, FirmwareKeyCode: 0x26),
        new("L",         2, 10, 44, 0x4A, 0x0F, FirmwareKeyCode: 0x27),
        new("Ö",         2, 11, 49, 0x52, 0x33, FirmwareKeyCode: 0x28),
        new("Ä",         2, 12, 54, 0x5A, 0x34, FirmwareKeyCode: 0x29),
        new("#",         2, 13, 59, 0x62, 0x32, FirmwareKeyCode: 0x2A),
        new("PgUp",      2, 15, 66, 0x72, 0x4B, FirmwareKeyCode: 0x55),

        new("Shift L",   3,  0,  3, 0x03, 0xE1, FirmwareKeyCode: 0x2C),
        new("<>|",       3,  1,  6, 0x0B, 0x64, FirmwareKeyCode: 0x2D),
        new("Y",         3,  2, 11, 0x13, 0x1D, FirmwareKeyCode: 0x2E),
        new("X",         3,  3, 16, 0x1B, 0x1B, FirmwareKeyCode: 0x2F),
        new("C",         3,  4, 20, 0x23, 0x06, FirmwareKeyCode: 0x30),
        new("V",         3,  5, 24, 0x2B, 0x19, FirmwareKeyCode: 0x31),
        new("B",         3,  6, 28, 0x33, 0x05, FirmwareKeyCode: 0x32),
        new("N",         3,  7, 33, 0x3B, 0x11, FirmwareKeyCode: 0x33),
        new("M",         3,  8, 37, 0x43, 0x10, FirmwareKeyCode: 0x34),
        new(",",         3,  9, 41, 0x4B, 0x36, FirmwareKeyCode: 0x35),
        new(".",         3, 10, 45, 0x53, 0x37, FirmwareKeyCode: 0x36),
        new("-",         3, 11, 50, 0x5B, 0x38, FirmwareKeyCode: 0x37),
        new("Shift R",   3, 12, 55, 0x63, 0xE5, FirmwareKeyCode: 0x39),
        new("↑",         3, 14, 62, 0x6B, 0x52, "Brightness Up", FirmwareKeyCode: 0x53),
        new("PgDn",      3, 15, 67, 0x73, 0x4E, FirmwareKeyCode: 0x56),

        new("Ctrl L",    4,  0,  4, 0x04, 0xE0, FirmwareKeyCode: 0x3A),
        new("Win",       4,  1,  7, 0x0C, 0xE3, "Win Lock", FirmwareKeyCode: 0x3B),
        new("Alt",       4,  2, 12, 0x14, 0xE2, "Macro Record", FirmwareKeyCode: 0x3C),
        new("Space",     4,  6, 29, 0x34, 0x2C, FirmwareKeyCode: 0x3D),
        // User's physical DE-ISO photo shows Alt Gr | Strg | Fn | ← | ↓ | →.
        // LedIndex/AuraCode keep OpenRGB's hardware addresses (0x54 / 0x5C) and 12c_keys_reset_all.pcapng lists 0x3E, 0x9F, 0x40.
        new("AltGr",     4, 10, 46, 0x4C, 0xE6, FirmwareKeyCode: 0x3E),
        new("Ctrl R",    4, 11, 56, 0x5C, 0xE4, FirmwareKeyCode: 0x40),
        new("Fn",        4, 12, 51, 0x54, null),
        new("←",         4, 13, 60, 0x64, 0x50, "Previous Lighting Effect", FirmwareKeyCode: 0x4F),
        new("↓",         4, 14, 63, 0x6C, 0x51, "Brightness Down", FirmwareKeyCode: 0x54),
        new("→",         4, 15, 68, 0x74, 0x4F, "Next Lighting Effect", FirmwareKeyCode: 0x59)
    ]);
}
