using Falchion.Protocol;

namespace Falchion.App.Models;

public enum AppSection
{
    Keys = 0,
    Touch = 1,
    Lighting = 2,
    Power = 3,
    Log = 4
}

public enum BannerKind
{
    Info,
    Success,
    Warning,
    Danger
}

public sealed record ChoiceOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

public enum DirectLedMode
{
    Solid,
    WasdArrows
}

public sealed record LightingPresetInfo(
    LightingEffectPreset Preset,
    string Label,
    bool SupportsColor,
    bool SupportsSpeed,
    bool SupportsBrightness,
    string SwatchHex,
    bool SupportsDoubleColor = false,
    bool SupportsRandom = false,
    bool SupportsDirection = false,
    bool SupportsQuicksandDirection = false,
    bool SupportsWidth = false,
    bool SupportsBackground = false,
    bool SupportsGradientStops = false);

public sealed record ColorSwatch(string Name, string Hex, byte R, byte G, byte B);

public sealed record TouchZoneDefinition(
    byte SourceCode,
    string Label,
    string IconKey);

public static class AppCatalogs
{
    public static IReadOnlyList<ChoiceOption<byte>> VerifiedTargets { get; } = BuildVerifiedTargets();

    private static IReadOnlyList<ChoiceOption<byte>> BuildVerifiedTargets()
    {
        // Preferred order: Default, Disable, Letters A-Z, Digits 0-9, DE-ISO punctuation,
        // F1-F12, Navigation & Arrows, Modifiers & Control, Lock & Numpad ops, Media/Zoom.
        byte[] ordered =
        [
            VerifiedCommands.TargetDefault,
            VerifiedCommands.TargetDisabled,
            // Letters A-Z
            0x1F, 0x32, 0x30, 0x21, 0x13, 0x22, 0x23, 0x24, 0x18, 0x25, 0x26, 0x27, 0x34,
            0x33, 0x19, 0x1A, 0x11, 0x14, 0x20, 0x15, 0x17, 0x31, 0x12, 0x2F, 0x2E, 0x16,
            // Digits 0-9
            0x0B, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A,
            // DE-ISO umlauts & punctuation
            0x0C, 0x0D, 0x1B, 0x1C, 0x28, 0x29, 0x2A, 0x2D, 0x37,
            // Function keys F1-F12
            0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B,
            // Navigation & Arrows
            0x4B, 0x4C, 0x50, 0x51, 0x55, 0x56, 0x4F, 0x53, 0x54, 0x59,
            // Modifiers & Control
            0x6E, 0x10, 0x1E, 0x2B, 0x0F, 0x3D, 0x2C, 0x39, 0x3A, 0x40, 0x3B, 0x41,
            // Lock & Numpad digits/operators
            0x5A, 0x7D,
            0x63, 0x5D, 0x62, 0x67, 0x5C, 0x61, 0x66, 0x5B, 0x60, 0x65, 0x68,
            0x5F, 0x64, 0x69, 0x6A,
            // Media / Volume / Zoom
            VerifiedCommands.TargetMediaPlayPause,
            VerifiedCommands.TargetMediaNext,
            VerifiedCommands.TargetMediaPrev,
            VerifiedCommands.TargetMediaStop,
            VerifiedCommands.TargetMediaVolumeUp,
            VerifiedCommands.TargetMediaVolumeDown,
            VerifiedCommands.TargetZoom
        ];

        return ordered
            .Select(code => new ChoiceOption<byte>(code, VerifiedCommands.VerifiedKeyTargetLabels[code]))
            .ToArray();
    }

    public static IReadOnlyList<TouchZoneDefinition> TouchZones { get; } =
    [
        new(VerifiedCommands.TouchSwipeUp, "Swipe Up", "IconArrowUp"),
        new(VerifiedCommands.TouchTapTop, "Tap Top", "IconTap"),
        new(VerifiedCommands.TouchTapMiddle, "Tap Middle", "IconTapRing"),
        new(VerifiedCommands.TouchTapBottom, "Tap Bottom", "IconTap"),
        new(VerifiedCommands.TouchSwipeDown, "Swipe Down", "IconArrowDown")
    ];

    public static IReadOnlyList<ChoiceOption<TouchLedMode>> TouchLedModes { get; } =
    [
        new(TouchLedMode.BatteryMode, "Battery Level"),
        new(TouchLedMode.SyncWithKeyboard, "Synced")
    ];

    public static IReadOnlyList<ChoiceOption<SleepTimerPreset>> SleepTimers { get; } =
    [
        new(SleepTimerPreset.Minutes1, "1 Minute"),
        new(SleepTimerPreset.Minutes2, "2 Minutes"),
        new(SleepTimerPreset.Minutes3, "3 Minutes"),
        new(SleepTimerPreset.Minutes5, "5 Minutes"),
        new(SleepTimerPreset.Minutes10, "10 Minutes"),
        new(SleepTimerPreset.Never, "Never")
    ];

    public static IReadOnlyList<ChoiceOption<BatteryWarningPreset>> BatteryWarnings { get; } =
    [
        new(BatteryWarningPreset.Never, "Never"),
        new(BatteryWarningPreset.Percent10, "10%"),
        new(BatteryWarningPreset.Percent20, "20%"),
        new(BatteryWarningPreset.Percent30, "30%"),
        new(BatteryWarningPreset.Percent40, "40%"),
        new(BatteryWarningPreset.Percent50, "50%")
    ];

    public static IReadOnlyList<ChoiceOption<PowerSaveAction>> PowerSaveActions { get; } =
    [
        new(PowerSaveAction.Off, "Off"),
        new(PowerSaveAction.TurnOffKeyboardLeds, "LEDs Off"),
        new(PowerSaveAction.DimKeyboardLeds, "Dim")
    ];

    public static IReadOnlyList<ChoiceOption<ReactiveSpeed>> ReactiveSpeeds { get; } =
    [
        new(ReactiveSpeed.Slow, "Slow"),
        new(ReactiveSpeed.Normal, "Normal"),
        new(ReactiveSpeed.Fast, "Fast")
    ];

    public static IReadOnlyList<ChoiceOption<LightingSpeedLevel>> LightingSpeedLevels { get; } =
    [
        new(LightingSpeedLevel.Slow, "Slow"),
        new(LightingSpeedLevel.Normal, "Normal"),
        new(LightingSpeedLevel.Fast, "Fast")
    ];

    public static IReadOnlyList<ChoiceOption<LightingDirection>> LightingDirections { get; } =
    [
        new(LightingDirection.Right, "→ Right"),
        new(LightingDirection.UpRight, "↗ Up-Right"),
        new(LightingDirection.Up, "↑ Up"),
        new(LightingDirection.UpLeft, "↖ Up-Left"),
        new(LightingDirection.Left, "← Left"),
        new(LightingDirection.DownLeft, "↙ Down-Left"),
        new(LightingDirection.Down, "↓ Down"),
        new(LightingDirection.DownRight, "↘ Down-Right"),
        new(LightingDirection.Center, "⇔ Center")
    ];

    public static IReadOnlyList<ChoiceOption<LightingDirection>> QuicksandDirections { get; } =
    [
        new(LightingDirection.Up, "↑ Up"),
        new(LightingDirection.Down, "↓ Down")
    ];

    public static IReadOnlyList<ChoiceOption<LightingWidth>> LightingWidths { get; } =
    [
        new(LightingWidth.Low, "Low"),
        new(LightingWidth.Normal, "Normal"),
        new(LightingWidth.High, "High")
    ];

    public static IReadOnlyList<ChoiceOption<DirectLedMode>> DirectLedModes { get; } =
    [
        new(DirectLedMode.Solid, "Solid"),
        new(DirectLedMode.WasdArrows, "WASD + Arrows")
    ];

    public static IReadOnlyList<LightingPresetInfo> LightingPresets { get; } =
    [
        new(LightingEffectPreset.Static, "Static", true, false, true, "#2EC4D6"),
        new(LightingEffectPreset.Breathing, "Breathing", true, false, true, "#38BDF8", SupportsDoubleColor: true),
        new(LightingEffectPreset.ColorCycle, "Color Cycle", false, false, false, "#A78BFA"),
        new(LightingEffectPreset.Reactive, "Reactive", true, true, true, "#F59E0B", SupportsDoubleColor: true),
        new(LightingEffectPreset.Rainbow, "Rainbow", false, false, true, "#F472B6", SupportsDirection: true, SupportsWidth: true, SupportsGradientStops: true),
        new(LightingEffectPreset.Ripple, "Ripple", false, false, true, "#22D3EE", SupportsWidth: true),
        new(LightingEffectPreset.StarryNight, "Starry Night", true, true, true, "#818CF8"),
        new(LightingEffectPreset.Quicksand, "Quicksand", false, true, true, "#FB923C", SupportsRandom: true, SupportsQuicksandDirection: true),
        new(LightingEffectPreset.Current, "Current", true, false, true, "#2DD4BF", SupportsBackground: true),
        new(LightingEffectPreset.Raindrop, "Raindrop", true, true, true, "#60A5FA", SupportsBackground: true)
    ];

    public static IReadOnlyList<ColorSwatch> ColorSwatches { get; } =
    [
        new("Cyan", "#2EC4D6", 0x2E, 0xC4, 0xD6),
        new("Red", "#EF4444", 0xEF, 0x44, 0x44),
        new("Amber", "#F59E0B", 0xF5, 0x9E, 0x0B),
        new("Emerald", "#10B981", 0x10, 0xB9, 0x81),
        new("Violet", "#8B5CF6", 0x8B, 0x5C, 0xF6),
        new("Pink", "#EC4899", 0xEC, 0x48, 0x99),
        new("Yellow", "#FACC15", 0xFA, 0xCC, 0x15),
        new("White", "#FFFFFF", 0xFF, 0xFF, 0xFF)
    ];

    public static IReadOnlyList<int> QuickBrightnessSteps { get; } = [0, 25, 50, 75, 100];

    public static ChoiceOption<byte> FindTargetOption(byte targetCode)
    {
        return VerifiedTargets.FirstOrDefault(t => t.Value == targetCode) ?? VerifiedTargets[0];
    }

    public static string GetTargetLabel(byte targetCode)
    {
        return VerifiedTargets.FirstOrDefault(t => t.Value == targetCode)?.Label ?? "Unknown";
    }

    public static string GetTargetShortLabel(byte targetCode) => targetCode switch
    {
        VerifiedCommands.TargetDefault => string.Empty,
        VerifiedCommands.TargetDisabled => "Off",
        VerifiedCommands.TargetMediaPlayPause => "Play",
        VerifiedCommands.TargetMediaNext => "Next",
        VerifiedCommands.TargetMediaPrev => "Prev",
        VerifiedCommands.TargetMediaStop => "Stop",
        VerifiedCommands.TargetMediaVolumeUp => "Vol+",
        VerifiedCommands.TargetMediaVolumeDown => "Vol−",
        VerifiedCommands.TargetZoom => "Zoom",
        0x0F => "BS",
        0x1E => "Caps",
        0x2B => "↵",
        0x2C => "LSh",
        0x39 => "RSh",
        0x3A => "LCtl",
        0x40 => "RCtl",
        0x3D => "Spc",
        0x5A => "Num",
        0x63 => "N0",
        0x5D => "N1",
        0x62 => "N2",
        0x67 => "N3",
        0x5C => "N4",
        0x61 => "N5",
        0x66 => "N6",
        0x5B => "N7",
        0x60 => "N8",
        0x65 => "N9",
        0x68 => "N.",
        0x7D => "Scr",
        _ => VerifiedCommands.VerifiedKeyTargetLabels.TryGetValue(targetCode, out var label)
            ? label
            : "Remap"
    };

    public static string FormatSleepRaw(byte? raw) => raw switch
    {
        null => "—",
        0x00 => "1 min",
        0x01 => "2 min",
        0x02 => "3 min",
        0x03 => "5 min",
        0x04 => "10 min",
        0xFF => "Never",
        _ => "—"
    };

    public static string FormatCommandSummary(VerifiedCommand command)
    {
        var (label, value) = DescribeSetting(command.CopyReport65());
        return string.IsNullOrEmpty(label) ? command.Name : $"{label} · {value}";
    }

    internal static (string Label, string Value) DescribeSetting(byte[] report)
    {
        var value = report[5];
        return report[2] switch
        {
            0x0A => ("Touch LED", TouchLedModes.First(m => (byte)m.Value == value).Label),
            0x38 => ("Sleep Timer", FormatSleepRaw(value)),
            0x39 => ("Power Save", PowerSaveActions.First(a => (byte)a.Value == value).Label),
            0x3A => ("Battery Warning", BatteryWarnings.First(w => (byte)w.Value == value).Label),
            0x20 => (SourceLabel(report[3]), GetTargetLabel(value)),
            0x2C => ("Lighting", DescribeLighting(report)),
            _ => (string.Empty, string.Empty)
        };
    }

    private static string SourceLabel(byte source) =>
        TouchZones.FirstOrDefault(z => z.SourceCode == source)?.Label
        ?? $"Key {DeIsoLayout.Keys.First(k => k.FirmwareKeyCode == source).Label}";

    private static string DescribeLighting(byte[] report)
    {
        var preset = LightingPresets.First(p => (byte)p.Preset == report[3]);
        if (preset.Preset == LightingEffectPreset.Static && report[6] == 100 &&
            report[10] == 0 && report[11] == 0 && report[12] == 0)
            return "Off";

        if (preset.Preset == LightingEffectPreset.ColorCycle)
            return preset.Label;

        var parts = new List<string> { preset.Label };
        if (preset.Preset == LightingEffectPreset.Quicksand)
        {
            parts.Add(report[7] == (byte)LightingColorMode.Random ? "Random" : "Pattern");
            parts.Add($"{report[6]}%");
            var dir = Enum.IsDefined((LightingDirection)report[8]) ? ((LightingDirection)report[8]).ToString() : $"0x{report[8]:X2}";
            parts.Add(dir);
            if (Enum.IsDefined((QuicksandSpeed)report[5]))
                parts.Add(((QuicksandSpeed)report[5]).ToString());
            return string.Join(" · ", parts);
        }

        if (preset.Preset is LightingEffectPreset.Rainbow or LightingEffectPreset.Ripple)
        {
            parts.Add($"{report[6]}%");
            if (preset.Preset == LightingEffectPreset.Rainbow && Enum.IsDefined((LightingDirection)report[8]))
                parts.Add(((LightingDirection)report[8]).ToString());
            if (Enum.IsDefined((LightingWidth)report[9]))
                parts.Add($"W:{(LightingWidth)report[9]}");
            if (report[10] is >= 2 and <= 7)
                parts.Add($"{report[10]} stops");
            return string.Join(" · ", parts);
        }

        if (report[7] == (byte)LightingColorMode.Double)
            parts.Add($"#{report[10]:X2}{report[11]:X2}{report[12]:X2}/#{report[13]:X2}{report[14]:X2}{report[15]:X2}");
        else
            parts.Add($"#{report[10]:X2}{report[11]:X2}{report[12]:X2}");

        parts.Add($"{report[6]}%");

        if (preset.Preset is LightingEffectPreset.Current or LightingEffectPreset.Raindrop)
        {
            var bgOff = report[16] == 0xFF && report[17] == 0xFF && report[18] == 0x00;
            var bgAny = report[16] != 0 || report[17] != 0 || report[18] != 0;
            if (!bgOff && bgAny)
                parts.Add($"BG #{report[16]:X2}{report[17]:X2}{report[18]:X2}");
        }

        var speedLabel = preset.Preset switch
        {
            LightingEffectPreset.Reactive when Enum.IsDefined((ReactiveSpeed)report[5]) => ((ReactiveSpeed)report[5]).ToString(),
            LightingEffectPreset.StarryNight when Enum.IsDefined((StarryNightSpeed)report[5]) => ((StarryNightSpeed)report[5]).ToString(),
            LightingEffectPreset.Raindrop when Enum.IsDefined((RaindropSpeed)report[5]) => ((RaindropSpeed)report[5]).ToString(),
            _ => string.Empty
        };
        if (!string.IsNullOrEmpty(speedLabel))
            parts.Add(speedLabel);

        return string.Join(" · ", parts);
    }

    public static string FormatHexGrouped(string compactHex, int maxBytes = 64)
    {
        if (string.IsNullOrEmpty(compactHex))
            return string.Empty;

        var totalBytes = Math.Min(compactHex.Length / 2, maxBytes);
        var parts = new string[totalBytes];
        for (var i = 0; i < totalBytes; i++)
        {
            parts[i] = compactHex.Substring(i * 2, 2);
        }

        return string.Join(' ', parts);
    }
}
