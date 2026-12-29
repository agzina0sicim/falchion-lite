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

public sealed record LightingPresetInfo(
    LightingEffectPreset Preset,
    string Label,
    bool SupportsColor,
    bool SupportsSpeed,
    bool SupportsBrightness,
    string SwatchHex);

public sealed record ColorSwatch(string Name, string Hex, byte R, byte G, byte B);

public sealed record TouchZoneDefinition(
    byte SourceCode,
    string Label,
    string IconKey);

public static class AppCatalogs
{
    public static IReadOnlyList<ChoiceOption<byte>> VerifiedTargets { get; } =
    [
        new(VerifiedCommands.TargetDefault, "Default"),
        new(VerifiedCommands.TargetDisabled, "Disable"),
        new(VerifiedCommands.KeyA, "A"),
        new(VerifiedCommands.KeyB, "B"),
        new(VerifiedCommands.KeyC, "C"),
        new(VerifiedCommands.TargetMediaPlayPause, "Play / Pause"),
        new(VerifiedCommands.TargetMediaNext, "Next Track"),
        new(VerifiedCommands.TargetMediaPrev, "Previous Track"),
        new(VerifiedCommands.TargetMediaStop, "Stop"),
        new(VerifiedCommands.TargetMediaVolumeUp, "Volume Up"),
        new(VerifiedCommands.TargetMediaVolumeDown, "Volume Down"),
        new(VerifiedCommands.TargetZoom, "Zoom")
    ];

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

    public static IReadOnlyList<LightingPresetInfo> LightingPresets { get; } =
    [
        new(LightingEffectPreset.Static, "Static", true, false, true, "#2EC4D6"),
        new(LightingEffectPreset.Breathing, "Breathing", false, false, false, "#38BDF8"),
        new(LightingEffectPreset.ColorCycle, "Color Cycle", false, false, false, "#A78BFA"),
        new(LightingEffectPreset.Reactive, "Reactive", true, true, true, "#F59E0B"),
        new(LightingEffectPreset.Rainbow, "Rainbow", false, false, false, "#F472B6"),
        new(LightingEffectPreset.Ripple, "Ripple", false, false, false, "#22D3EE"),
        new(LightingEffectPreset.StarryNight, "Starry Night", false, false, false, "#818CF8"),
        new(LightingEffectPreset.Quicksand, "Quicksand", false, false, false, "#FB923C"),
        new(LightingEffectPreset.Current, "Current", false, false, false, "#2DD4BF"),
        new(LightingEffectPreset.Raindrop, "Raindrop", false, false, false, "#60A5FA")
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
        VerifiedCommands.KeyA => "A",
        VerifiedCommands.KeyB => "B",
        VerifiedCommands.KeyC => "C",
        VerifiedCommands.TargetMediaPlayPause => "Play",
        VerifiedCommands.TargetMediaNext => "Next",
        VerifiedCommands.TargetMediaPrev => "Prev",
        VerifiedCommands.TargetMediaStop => "Stop",
        VerifiedCommands.TargetMediaVolumeUp => "Vol+",
        VerifiedCommands.TargetMediaVolumeDown => "Vol−",
        VerifiedCommands.TargetZoom => "Zoom",
        _ => "Remap"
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
        if (!preset.SupportsColor)
            return preset.Label;
        if (preset.Preset == LightingEffectPreset.Static && report[6] == 100 &&
            report[10] == 0 && report[11] == 0 && report[12] == 0)
            return "Off";

        var speed = preset.SupportsSpeed
            ? $" · {ReactiveSpeeds.First(s => (byte)s.Value == report[5]).Label}"
            : string.Empty;
        return $"{preset.Label} #{report[10]:X2}{report[11]:X2}{report[12]:X2} · {report[6]}%{speed}";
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
