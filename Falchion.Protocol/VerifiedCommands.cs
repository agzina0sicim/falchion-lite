using System.Collections.Frozen;

namespace Falchion.Protocol;

public enum TouchLedMode : byte
{
    SyncWithKeyboard = 0x00,
    BatteryMode = 0x01
}

public enum SleepTimerPreset : byte
{
    Minutes1 = 0x00,
    Minutes2 = 0x01,
    Minutes3 = 0x02,
    Minutes5 = 0x03,
    Minutes10 = 0x04,
    Never = 0xFF
}

public enum BatteryWarningPreset : byte
{
    Never = 0x00,
    Percent10 = 0x01,
    Percent20 = 0x02,
    Percent30 = 0x03,
    Percent40 = 0x04,
    Percent50 = 0x05
}

public enum PowerSaveAction : byte
{
    Off = 0x00,
    TurnOffKeyboardLeds = 0x01,
    DimKeyboardLeds = 0x02
}

public enum ReactiveSpeed : byte
{
    Fast = 0x08,
    Normal = 0x0F,
    Slow = 0x16
}

public enum LightingEffectPreset : byte
{
    Static = 0x00,
    Breathing = 0x01,
    ColorCycle = 0x02,
    Reactive = 0x03,
    Rainbow = 0x04,
    Ripple = 0x05,
    StarryNight = 0x06,
    Quicksand = 0x07,
    Current = 0x08,
    Raindrop = 0x09
}

public enum LightingColorMode : byte
{
    SingleOrPattern = 0x00,
    Random = 0x01,
    Double = 0x10
}

public enum LightingDirection : byte
{
    Right = 0x00,
    UpLeft = 0x01,
    Down = 0x02,
    UpRight = 0x03,
    Left = 0x04,
    DownRight = 0x05,
    Up = 0x06,
    DownLeft = 0x07,
    Center = 0x08,
    None = 0xFF
}

public enum LightingWidth : byte
{
    Low = 0x00,
    Normal = 0x01,
    High = 0x02,
    None = 0xFF
}

public enum QuicksandSpeed : byte
{
    Fast = 0x0C,
    Normal = 0x0F,
    Slow = 0x14
}

public enum StarryNightSpeed : byte
{
    Fast = 0x0A,
    Normal = 0x0F,
    Slow = 0x19
}

public enum RaindropSpeed : byte
{
    Fast = 0x0E,
    Normal = 0x14,
    Slow = 0x1B
}

public enum LightingSpeedLevel
{
    Slow,
    Normal,
    Fast
}

public readonly record struct GradientStop(byte PositionPercent, byte R, byte G, byte B);

public readonly record struct DirectLedColor(byte AuraAddress, byte R, byte G, byte B);

/// <summary>
/// Offline builders for strictly capture-verified wired (0B05:193C) 65-byte Windows HID reports
/// (leading 0x00 prefix followed by 64 payload bytes).
/// </summary>
public static partial class VerifiedCommands
{
    public const byte KeyA = 0x1F;
    public const byte KeyS = 0x20;
    public const byte KeyIsoNonUsBackslash = 0x2D;
    public const byte KeyC = 0x30;
    public const byte KeyB = 0x32;

    public const byte TouchSwipeUp = 0xC1;
    public const byte TouchSwipeDown = 0xC2;
    public const byte TouchTapTop = 0xC3;
    public const byte TouchTapMiddle = 0xC4;
    public const byte TouchTapBottom = 0xC5;

    public const byte TargetDisabled = 0x00;
    public const byte TargetMediaNext = 0xB4;
    public const byte TargetMediaPrev = 0xB5;
    public const byte TargetMediaStop = 0xB6;
    public const byte TargetMediaPlayPause = 0xB7;
    public const byte TargetMediaVolumeUp = 0xBB;
    public const byte TargetMediaVolumeDown = 0xBC;
    public const byte TargetZoom = 0xC7;
    public const byte TargetDefault = 0xFF;

    public const int DirectLedCount = 144;
    public const int DirectLedsPerPacket = 15;
    public const int DirectLedPacketCount = 10;

    /// <summary>Exact 7 default gradient stops captured from Rainbow/Ripple (09b, 14c, 14k2).</summary>
    public static IReadOnlyList<GradientStop> DefaultRainbowStops { get; } = Array.AsReadOnly<GradientStop>(
    [
        new(14, 0xF5, 0x00, 0xFF),
        new(29, 0x00, 0x06, 0xFF),
        new(43, 0x00, 0xFA, 0xFF),
        new(57, 0x01, 0xFF, 0x00),
        new(72, 0xFF, 0xF6, 0x00),
        new(86, 0xFF, 0x78, 0x07),
        new(100, 0xFF, 0x00, 0x0D)
    ]);

    private static readonly byte[] PaletteRainbowPayload =
    [
        0x51, 0x2C, 0x04, 0x00, 0x3E, 0x32, 0x00, 0x00, 0x02, 0x07, 0x0E, 0xF5,
        0x00, 0xFF, 0x1D, 0x00, 0x06, 0xFF, 0x2B, 0x00, 0xFA, 0xFF, 0x39, 0x01,
        0xFF, 0x00, 0x48, 0xFF, 0xF6, 0x00, 0x56, 0xFF, 0x78, 0x07, 0x64, 0xFF,
        0x00, 0x0D
    ];

    private static readonly byte[] PaletteRipplePayload =
    [
        0x51, 0x2C, 0x05, 0x00, 0x64, 0x32, 0x00, 0xFF, 0x02, 0x07, 0x0E, 0xF5,
        0x00, 0xFF, 0x1D, 0x00, 0x06, 0xFF, 0x2B, 0x00, 0xFA, 0xFF, 0x39, 0x01,
        0xFF, 0x00, 0x48, 0xFF, 0xF6, 0x00, 0x56, 0xFF, 0x78, 0x07, 0x64, 0xFF,
        0x00, 0x0D
    ];

    private static readonly byte[] PaletteQuicksandPayload =
    [
        0x51, 0x2C, 0x07, 0x00, 0x0F, 0x32, 0x00, 0x02, 0xFF, 0xFF, 0x00, 0x00,
        0xD1, 0x00, 0xDF, 0x00, 0x18, 0xE7, 0x00, 0xE7, 0xDA, 0x06, 0xFF, 0x02
    ];

    /// <summary>All 73 measured source codes: 68 DE-ISO keys from <see cref="DeIsoLayout.Keys"/> plus 5 touch zones.</summary>
    public static IReadOnlySet<byte> KnownSourceCodes { get; } = DeIsoLayout.Keys
        .Where(k => k.FirmwareKeyCode.HasValue)
        .Select(k => k.FirmwareKeyCode!.Value)
        .Concat([TouchSwipeUp, TouchSwipeDown, TouchTapTop, TouchTapMiddle, TouchTapBottom])
        .ToFrozenSet();

    /// <summary>
    /// All 105 target codes directly capture-verified with exact echo (01–01f, 03, 03b, 11, 13a–13i).
    /// Note: Comma (0x35), Dot (0x36), Alt (0x3C), AltGr (0x3E), RWin, PrintScr, Pause, and 0x9F remain unverified as targets.
    /// </summary>
    public static IReadOnlyDictionary<byte, string> VerifiedKeyTargetLabels { get; } = new Dictionary<byte, string>
    {
        // Special / Media / Zoom
        [TargetDisabled] = "Disable",
        [TargetDefault] = "Default",
        [TargetMediaNext] = "Next Track",
        [TargetMediaPrev] = "Previous Track",
        [TargetMediaStop] = "Stop",
        [TargetMediaPlayPause] = "Play / Pause",
        [TargetMediaVolumeUp] = "Volume Up",
        [TargetMediaVolumeDown] = "Volume Down",
        [TargetZoom] = "Zoom",

        // Digits (13a, 13a2, 13b)
        [0x02] = "1", [0x03] = "2", [0x04] = "3", [0x05] = "4", [0x06] = "5",
        [0x07] = "6", [0x08] = "7", [0x09] = "8", [0x0A] = "9", [0x0B] = "0",

        // DE-ISO umlauts & punctuation (13b, 13b2)
        [0x0C] = "ß", [0x0D] = "´", [0x1B] = "Ü", [0x1C] = "+",
        [0x28] = "Ö", [0x29] = "Ä", [0x2A] = "#", [0x2D] = "<>|", [0x37] = "-",

        // Letters A–Z (01–01f, 13a, 13a2)
        [0x11] = "Q", [0x12] = "W", [0x13] = "E", [0x14] = "R", [0x15] = "T",
        [0x16] = "Z", [0x17] = "U", [0x18] = "I", [0x19] = "O", [0x1A] = "P",
        [0x1F] = "A", [0x20] = "S", [0x21] = "D", [0x22] = "F", [0x23] = "G",
        [0x24] = "H", [0x25] = "J", [0x26] = "K", [0x27] = "L",
        [0x2E] = "Y", [0x2F] = "X", [0x30] = "C", [0x31] = "V", [0x32] = "B",
        [0x33] = "N", [0x34] = "M",

        // Modifiers & control keys (13d, 13g)
        [0x0F] = "Backspace",
        [0x10] = "Tab",
        [0x1E] = "Caps Lock",
        [0x2B] = "Enter",
        [0x2C] = "Shift L",
        [0x39] = "Shift R",
        [0x3A] = "Ctrl L",
        [0x3B] = "Win",
        [0x3D] = "Space",
        [0x40] = "Ctrl R",
        [0x41] = "Menu",
        [0x6E] = "Esc",

        // Navigation & arrows (13c, 13f)
        [0x4B] = "Ins",
        [0x4C] = "Del",
        [0x4F] = "←",
        [0x50] = "Home",
        [0x51] = "End",
        [0x53] = "↑",
        [0x54] = "↓",
        [0x55] = "PgUp",
        [0x56] = "PgDn",
        [0x59] = "→",

        // Lock & numpad digits/operators (13g, 13h, 13i)
        [0x5A] = "Num Lock",
        [0x63] = "Num 0", [0x5D] = "Num 1", [0x62] = "Num 2", [0x67] = "Num 3", [0x5C] = "Num 4",
        [0x61] = "Num 5", [0x66] = "Num 6", [0x5B] = "Num 7", [0x60] = "Num 8", [0x65] = "Num 9",
        [0x68] = "Num .",
        [0x5F] = "Num /",
        [0x64] = "Num *",
        [0x69] = "Num -",
        [0x6A] = "Num +",
        [0x7D] = "Scroll Lock",

        // Function keys F1–F12 (13e)
        [0x70] = "F1", [0x71] = "F2", [0x72] = "F3", [0x73] = "F4",
        [0x74] = "F5", [0x75] = "F6", [0x76] = "F7", [0x77] = "F8",
        [0x78] = "F9", [0x79] = "F10", [0x7A] = "F11", [0x7B] = "F12"
    }.ToFrozenDictionary();

    /// <summary>All 105 target codes directly verified in captures 01–01f, 03, 03b, 11_touch_all, and 13a–13i.</summary>
    public static IReadOnlySet<byte> KnownTargetCodes { get; } = VerifiedKeyTargetLabels.Keys.ToFrozenSet();

    /// <summary>Builds 00 50 55 00... (verified commit/apply packet echoed after setting changes).</summary>
    public static byte[] Commit()
    {
        var report = new byte[StatusQuery.ReportSize];
        report[1] = 0x50;
        report[2] = 0x55;
        return report;
    }

    /// <summary>Builds 00 51 0A 00 00 &lt;mode&gt; 00... (verified in 03c, 06b, 06b_reverse).</summary>
    public static byte[] SetTouchLedMode(TouchLedMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown touch LED mode.");
        return BuildSetting(0x0A, (byte)mode);
    }

    /// <summary>Builds 00 51 38 00 00 &lt;preset&gt; 00... (verified in 05, 06b, 06b_reverse, 10_power_all).</summary>
    public static byte[] SetSleepTimer(SleepTimerPreset preset)
    {
        if (!Enum.IsDefined(preset))
            throw new ArgumentOutOfRangeException(nameof(preset), preset, "Only verified sleep presets (1/2/3/5/10 min, Never) are allowed.");
        return BuildSetting(0x38, (byte)preset);
    }

    /// <summary>Builds 00 51 3A 00 00 &lt;preset&gt; 00... (verified in 05b, 06b, 06b_reverse, 10_power_all).</summary>
    public static byte[] SetBatteryWarning(BatteryWarningPreset preset)
    {
        if (!Enum.IsDefined(preset))
            throw new ArgumentOutOfRangeException(nameof(preset), preset, "Only verified warning thresholds (Never, 10–50%) are allowed.");
        return BuildSetting(0x3A, (byte)preset);
    }

    /// <summary>Builds 00 51 39 00 00 &lt;action&gt; 00... (verified in 05d, 06b, 06b_reverse, 10_power_all).</summary>
    public static byte[] SetPowerSaveAction(PowerSaveAction action)
    {
        if (!Enum.IsDefined(action))
            throw new ArgumentOutOfRangeException(nameof(action), action, "Only verified power-save actions (Off, LEDs Off, Dim) are allowed.");
        return BuildSetting(0x39, (byte)action);
    }

    /// <summary>Builds 00 51 20 &lt;src&gt; 00 &lt;dst&gt; 00... for verified source and target codes.</summary>
    public static byte[] RemapAction(byte sourceCode, byte targetCode)
    {
        if (!KnownSourceCodes.Contains(sourceCode))
            throw new ArgumentOutOfRangeException(nameof(sourceCode), $"0x{sourceCode:X2}", "Source code is not verified by captures.");
        if (!KnownTargetCodes.Contains(targetCode))
            throw new ArgumentOutOfRangeException(nameof(targetCode), $"0x{targetCode:X2}", "Target code is not verified by captures.");

        var report = new byte[StatusQuery.ReportSize];
        report[1] = 0x51;
        report[2] = 0x20;
        report[3] = sourceCode;
        report[5] = targetCode;
        return report;
    }

    /// <summary>Disables any of the 73 verified key or touch sources (target 0x00).</summary>
    public static byte[] DisableAction(byte sourceCode) => RemapAction(sourceCode, TargetDisabled);

    /// <summary>Resets any of the 73 verified key or touch sources to firmware default (target 0xFF).</summary>
    public static byte[] ResetActionToDefault(byte sourceCode) => RemapAction(sourceCode, TargetDefault);

    /// <summary>
    /// Builds 00 51 2C 00 00 FF &lt;brightness&gt; 00 FF FF &lt;r&gt; &lt;g&gt; &lt;b&gt; 00...
    /// Brightness 0..100 (measured points: 0, 25, 50, 75, 100).
    /// Payload [6]=0x00 (single/pattern), [7]=0xFF (no direction), [8]=0xFF (no width).
    /// </summary>
    public static byte[] SetLightingStatic(byte r, byte g, byte b, byte brightnessPercent = 50) =>
        BuildSingleColorLighting(LightingEffectPreset.Static, 0xFF, brightnessPercent, r, g, b);

    /// <summary>
    /// Builds 00 51 2C 01 00 1E &lt;brightness&gt; 00 FF FF &lt;r&gt; &lt;g&gt; &lt;b&gt; 00...
    /// Single-color Breathing (verified in 09b_rgb_matrix / 14a_rgb_single_modes).
    /// </summary>
    public static byte[] SetLightingBreathing(byte r, byte g, byte b, byte brightnessPercent = 50) =>
        BuildSingleColorLighting(LightingEffectPreset.Breathing, 0x1E, brightnessPercent, r, g, b);

    /// <summary>
    /// Builds 00 51 2C 03 00 &lt;speed&gt; &lt;brightness&gt; 00 FF FF &lt;r&gt; &lt;g&gt; &lt;b&gt; 00...
    /// Brightness 0..100 (measured points: 0, 25, 50, 75, 100).
    /// Payload [6]=0x00 (single/pattern), [7]=0xFF (no direction), [8]=0xFF (no width).
    /// </summary>
    public static byte[] SetLightingReactive(byte r, byte g, byte b, byte brightnessPercent = 50,
        ReactiveSpeed speed = ReactiveSpeed.Normal)
    {
        if (!Enum.IsDefined(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Only verified speed presets (Fast, Normal, Slow) are allowed.");
        return BuildSingleColorLighting(LightingEffectPreset.Reactive, (byte)speed, brightnessPercent, r, g, b);
    }

    /// <summary>
    /// Builds a double-color lighting packet (verified in 14a_rgb_single_modes for Reactive and Breathing):
    /// 00 51 2C &lt;eff&gt; 00 &lt;speed&gt; &lt;brightness&gt; 10 FF FF &lt;r1&gt; &lt;g1&gt; &lt;b1&gt; &lt;r2&gt; &lt;g2&gt; &lt;b2&gt; 00...
    /// </summary>
    public static byte[] SetLightingDoubleColor(
        LightingEffectPreset effect,
        byte r1, byte g1, byte b1,
        byte r2, byte g2, byte b2,
        byte brightnessPercent = 50,
        ReactiveSpeed reactiveSpeed = ReactiveSpeed.Normal)
    {
        if (brightnessPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(brightnessPercent), brightnessPercent, "Brightness must be between 0 and 100%.");
        if (effect is not (LightingEffectPreset.Reactive or LightingEffectPreset.Breathing))
            throw new ArgumentOutOfRangeException(nameof(effect), effect, "Double-color mode is capture-verified only for Reactive and Breathing.");
        if (!Enum.IsDefined(reactiveSpeed))
            throw new ArgumentOutOfRangeException(nameof(reactiveSpeed), reactiveSpeed, "Only verified speed presets (Fast, Normal, Slow) are allowed.");

        var speed = effect == LightingEffectPreset.Breathing ? (byte)0x1E : (byte)reactiveSpeed;
        var report = new byte[StatusQuery.ReportSize];
        report[1] = 0x51;
        report[2] = 0x2C;
        report[3] = (byte)effect;
        report[5] = speed;
        report[6] = brightnessPercent;
        report[7] = (byte)LightingColorMode.Double;
        report[8] = (byte)LightingDirection.None;
        report[9] = (byte)LightingWidth.None;
        report[10] = r1;
        report[11] = g1;
        report[12] = b1;
        report[13] = r2;
        report[14] = g2;
        report[15] = b2;
        return report;
    }

    /// <summary>
    /// Builds Rainbow (04) with verified brightness, direction (0x00..0x08), width (0x00..0x02),
    /// and gradient stops ([9]=count, [10..]=count×4 bytes, 2..7 stops; verified in 14c/14g/14k2/14k3).
    /// </summary>
    public static byte[] SetLightingRainbow(
        byte brightnessPercent = 50,
        LightingDirection direction = LightingDirection.Right,
        LightingWidth width = LightingWidth.High,
        IReadOnlyList<GradientStop>? stops = null)
    {
        if (brightnessPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(brightnessPercent), brightnessPercent, "Brightness must be between 0 and 100%.");
        if (direction == LightingDirection.None || !Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Invalid Rainbow direction.");
        if (width == LightingWidth.None || !Enum.IsDefined(width))
            throw new ArgumentOutOfRangeException(nameof(width), width, "Invalid Rainbow width.");

        if (stops is null)
        {
            var report = FromPayload(PaletteRainbowPayload);
            report[6] = brightnessPercent;
            report[8] = (byte)direction;
            report[9] = (byte)width;
            return report;
        }

        if (stops.Count is < 2 or > 7)
            throw new ArgumentOutOfRangeException(nameof(stops), stops.Count, "Gradient stop count must be between 2 and 7.");

        var custom = new byte[StatusQuery.ReportSize];
        custom[1] = 0x51;
        custom[2] = 0x2C;
        custom[3] = (byte)LightingEffectPreset.Rainbow;
        custom[5] = 0x3E;
        custom[6] = brightnessPercent;
        custom[7] = (byte)LightingColorMode.SingleOrPattern;
        custom[8] = (byte)direction;
        custom[9] = (byte)width;
        custom[10] = (byte)stops.Count;
        for (var i = 0; i < stops.Count; i++)
        {
            if (stops[i].PositionPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(stops), stops[i].PositionPercent, "Stop position must be 0..100.");
            var off = 11 + i * 4;
            custom[off] = stops[i].PositionPercent;
            custom[off + 1] = stops[i].R;
            custom[off + 2] = stops[i].G;
            custom[off + 3] = stops[i].B;
        }
        return custom;
    }

    /// <summary>Builds Ripple (05) with verified brightness and width (0x00..0x02; 14c).</summary>
    public static byte[] SetLightingRipple(
        byte brightnessPercent = 50,
        LightingWidth width = LightingWidth.High)
    {
        if (brightnessPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(brightnessPercent), brightnessPercent, "Brightness must be between 0 and 100%.");
        if (width == LightingWidth.None || !Enum.IsDefined(width))
            throw new ArgumentOutOfRangeException(nameof(width), width, "Invalid Ripple width.");

        var report = FromPayload(PaletteRipplePayload);
        report[6] = brightnessPercent;
        report[8] = (byte)LightingDirection.None;
        report[9] = (byte)width;
        return report;
    }

    /// <summary>
    /// Builds Quicksand (07) with verified speed (0C/0F/14), brightness, random flag (00/01),
    /// direction (Up=06 / Down=02), [8]=FF, and 5 RGB triplets at payload [9..23] (14d/14k2).
    /// </summary>
    public static byte[] SetLightingQuicksand(
        byte brightnessPercent = 50,
        QuicksandSpeed speed = QuicksandSpeed.Normal,
        LightingDirection direction = LightingDirection.Down,
        bool random = false)
    {
        if (brightnessPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(brightnessPercent), brightnessPercent, "Brightness must be between 0 and 100%.");
        if (!Enum.IsDefined(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Invalid Quicksand speed.");
        if (direction is not (LightingDirection.Up or LightingDirection.Down))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Quicksand supports only Up (0x06) and Down (0x02).");

        var report = FromPayload(PaletteQuicksandPayload);
        report[5] = (byte)speed;
        report[6] = brightnessPercent;
        report[7] = (byte)(random ? LightingColorMode.Random : LightingColorMode.SingleOrPattern);
        report[8] = (byte)direction;
        report[9] = (byte)LightingWidth.None;
        return report;
    }

    /// <summary>Builds StarryNight (06) with verified speed (0A/0F/19), brightness, and RGB (14b/14i).</summary>
    public static byte[] SetLightingStarryNight(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        StarryNightSpeed speed = StarryNightSpeed.Normal)
    {
        if (!Enum.IsDefined(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Invalid StarryNight speed.");
        return BuildSingleColorLighting(LightingEffectPreset.StarryNight, (byte)speed, brightnessPercent, r, g, b);
    }

    /// <summary>
    /// Builds Current (08) with verified pattern RGB [9..11], optional background RGB [15..17] (14j),
    /// or background-off flag [15..16]=FF FF (14a/14k2).
    /// </summary>
    public static byte[] SetLightingCurrent(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        bool backgroundEnabled = false,
        byte bgR = 0xFF, byte bgG = 0xFF, byte bgB = 0x00) =>
        BuildPatternWithBackground(LightingEffectPreset.Current, 0x0A, brightnessPercent, r, g, b, backgroundEnabled, bgR, bgG, bgB);

    /// <summary>
    /// Builds Raindrop (09) with verified speed (0E/14/1B), pattern RGB [9..11], optional background RGB [15..17] (14j),
    /// or background-off flag [15..16]=FF FF (14b).
    /// </summary>
    public static byte[] SetLightingRaindrop(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        RaindropSpeed speed = RaindropSpeed.Normal,
        bool backgroundEnabled = false,
        byte bgR = 0xFF, byte bgG = 0xFF, byte bgB = 0x00)
    {
        if (!Enum.IsDefined(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Invalid Raindrop speed.");
        return BuildPatternWithBackground(LightingEffectPreset.Raindrop, (byte)speed, brightnessPercent, r, g, b, backgroundEnabled, bgR, bgG, bgB);
    }

    private static byte[] BuildPatternWithBackground(
        LightingEffectPreset effect, byte speed, byte brightnessPercent,
        byte r, byte g, byte b, bool backgroundEnabled, byte bgR, byte bgG, byte bgB)
    {
        var report = BuildSingleColorLighting(effect, speed, brightnessPercent, r, g, b);
        if (backgroundEnabled)
        {
            report[16] = bgR;
            report[17] = bgG;
            report[18] = bgB;
        }
        else
        {
            report[16] = 0xFF;
            report[17] = 0xFF;
            report[18] = 0x00;
        }
        return report;
    }

    /// <summary>
    /// Builds the exact 10-packet direct per-key RGB streaming sequence captured in 14e_aura_sync_stream.pcapng:
    /// 00 C0 81 &lt;remaining&gt; 00 [&lt;auraAddr&gt; &lt;R&gt; &lt;G&gt; &lt;B&gt;]×15 (144 slots = 18 cols × 8 rows, final packet carries 9 LEDs).
    /// Expected hardware reply after packet 10: 00 C0 82 90 00...
    /// Exit direct mode by sending a regular 51 2C lighting command (verified in 14f_aura_sync_disable).
    /// </summary>
    public static byte[][] BuildDirectLedPackets(IReadOnlyList<DirectLedColor> leds)
    {
        ArgumentNullException.ThrowIfNull(leds);
        if (leds.Count != DirectLedCount)
            throw new ArgumentOutOfRangeException(nameof(leds), leds.Count, $"Direct LED frames require exactly {DirectLedCount} entries (18x8 Aura grid).");

        var packets = new byte[DirectLedPacketCount][];
        for (var p = 0; p < DirectLedPacketCount; p++)
        {
            var report = new byte[StatusQuery.ReportSize];
            var start = p * DirectLedsPerPacket;
            var remaining = DirectLedCount - start;
            var count = Math.Min(DirectLedsPerPacket, remaining);
            report[1] = 0xC0;
            report[2] = 0x81;
            report[3] = (byte)remaining;
            report[4] = 0x00;
            for (var i = 0; i < count; i++)
            {
                var led = leds[start + i];
                var offset = 5 + i * 4;
                report[offset] = led.AuraAddress;
                report[offset + 1] = led.R;
                report[offset + 2] = led.G;
                report[offset + 3] = led.B;
            }
            packets[p] = report;
        }

        return packets;
    }

    /// <summary>Builds the exact LED-off packet captured in 09b_rgb_matrix #159 (Static, 100 %, RGB 0,0,0).</summary>
    public static byte[] SetLightingOff() => SetLightingStatic(0, 0, 0, 100);

    /// <summary>
    /// Builds the exact 65-byte report for each of the 10 effect presets captured in 09b_rgb_matrix.pcapng.
    /// Payload [6]=color mode (00 single/pattern, 01 random, 10 double), [7]=direction (0x00..0x08, FF none),
    /// [8]=width (00 low, 01 normal, 02 high, FF none), [9..23]=Quicksand 5×RGB (14k2), [9..37]=Rainbow/Ripple gradient stops (14k3),
    /// [15..17]=Current/Raindrop background RGB or FF FF 00 bg-off (14a/14b/14j/14k2).
    /// </summary>
    public static byte[] SetLightingPreset(LightingEffectPreset preset) => preset switch
    {
        LightingEffectPreset.Static => SetLightingStatic(0xFF, 0xFF, 0x00, 50),
        LightingEffectPreset.Breathing => BuildSingleColorLighting(preset, 0x1E, 50, 0xFF, 0xFF, 0x00),
        LightingEffectPreset.ColorCycle => BuildSingleColorLighting(preset, 0x1F, 50, 0x00, 0x00, 0x00),
        LightingEffectPreset.Reactive => SetLightingReactive(0xFF, 0xFF, 0x00, 50, ReactiveSpeed.Normal),
        LightingEffectPreset.Rainbow => FromPayload(PaletteRainbowPayload),
        LightingEffectPreset.Ripple => FromPayload(PaletteRipplePayload),
        LightingEffectPreset.StarryNight => BuildSingleColorLighting(preset, 0x0F, 50, 0xFF, 0xFF, 0x00),
        LightingEffectPreset.Quicksand => FromPayload(PaletteQuicksandPayload),
        LightingEffectPreset.Current => BuildSingleColorLighting(preset, 0x0A, 50, 0xFF, 0xFF, 0x00),
        LightingEffectPreset.Raindrop => BuildSingleColorLighting(preset, 0x14, 50, 0xFF, 0xFF, 0x00),
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Unknown lighting preset.")
    };

    /// <summary>Checks whether a 65-byte response matches the exact command echo observed across wired captures.</summary>
    public static bool MatchesEcho(ReadOnlySpan<byte> command65, ReadOnlySpan<byte> response65) =>
        command65.Length == StatusQuery.ReportSize &&
        response65.Length == StatusQuery.ReportSize &&
        command65.SequenceEqual(response65);

    private static byte[] BuildSingleColorLighting(LightingEffectPreset effect, byte speed,
        byte brightnessPercent, byte r, byte g, byte b)
    {
        if (brightnessPercent > 100)
            throw new ArgumentOutOfRangeException(nameof(brightnessPercent), brightnessPercent, "Brightness must be between 0 and 100%.");

        var report = new byte[StatusQuery.ReportSize];
        report[1] = 0x51;
        report[2] = 0x2C;
        report[3] = (byte)effect;
        report[5] = speed;
        report[6] = brightnessPercent;
        report[8] = 0xFF;
        report[9] = 0xFF;
        report[10] = r;
        report[11] = g;
        report[12] = b;
        return report;
    }

    private static byte[] FromPayload(ReadOnlySpan<byte> payloadPrefix)
    {
        var report = new byte[StatusQuery.ReportSize];
        payloadPrefix.CopyTo(report.AsSpan(1));
        return report;
    }

    private static byte[] BuildSetting(byte selector, byte value)
    {
        var report = new byte[StatusQuery.ReportSize];
        report[1] = 0x51;
        report[2] = selector;
        report[5] = value;
        return report;
    }
}
