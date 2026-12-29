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

/// <summary>
/// Offline builders for strictly capture-verified wired (0B05:193C) 65-byte Windows HID reports
/// (leading 0x00 prefix followed by 64 payload bytes). Not wired into any HID transport.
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

    /// <summary>Target codes directly verified in captures 01–01f, 03, 03b, 11_touch_all.</summary>
    public static IReadOnlySet<byte> KnownTargetCodes { get; } = new HashSet<byte>
    {
        TargetDisabled,
        KeyA,
        KeyC,
        KeyB,
        TargetMediaNext,
        TargetMediaPrev,
        TargetMediaStop,
        TargetMediaPlayPause,
        TargetMediaVolumeUp,
        TargetMediaVolumeDown,
        TargetZoom,
        TargetDefault
    }.ToFrozenSet();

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
    /// Brightness 0..100 (measured points: 0, 25, 50, 75, 100). Payload bytes [7..8]=FF FF are observed constants whose internal meaning remains open.
    /// </summary>
    public static byte[] SetLightingStatic(byte r, byte g, byte b, byte brightnessPercent = 50) =>
        BuildSingleColorLighting(LightingEffectPreset.Static, 0xFF, brightnessPercent, r, g, b);

    /// <summary>
    /// Builds 00 51 2C 03 00 &lt;speed&gt; &lt;brightness&gt; 00 FF FF &lt;r&gt; &lt;g&gt; &lt;b&gt; 00...
    /// Brightness 0..100 (measured points: 0, 25, 50, 75, 100). Payload bytes [7..8]=FF FF are observed constants whose internal meaning remains open.
    /// </summary>
    public static byte[] SetLightingReactive(byte r, byte g, byte b, byte brightnessPercent = 50,
        ReactiveSpeed speed = ReactiveSpeed.Normal)
    {
        if (!Enum.IsDefined(speed))
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Only verified speed presets (Fast, Normal, Slow) are allowed.");
        return BuildSingleColorLighting(LightingEffectPreset.Reactive, (byte)speed, brightnessPercent, r, g, b);
    }

    /// <summary>Builds the exact LED-off packet captured in 09b_rgb_matrix #159 (Static, 100 %, RGB 0,0,0).</summary>
    public static byte[] SetLightingOff() => SetLightingStatic(0, 0, 0, 100);

    /// <summary>
    /// Builds the exact 65-byte report for each of the 10 effect presets captured in 09b_rgb_matrix.pcapng.
    /// NOTE: Internal semantics of payload bytes [7..8] in single-color modes, [7..37] in Rainbow/Ripple,
    /// and [7..23] in Quicksand remain unverified and are emitted verbatim from the capture.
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
