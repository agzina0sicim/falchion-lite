namespace Falchion.Protocol;

/// <summary>
/// Immutable, pre-validated 65-byte Windows HID command for the wired ROG Falchion (0B05:193C).
/// The constructor is internal so callers outside Falchion.Protocol cannot construct raw unvalidated payloads.
/// </summary>
public sealed class VerifiedCommand
{
    private readonly byte[] _report65;

    internal VerifiedCommand(string name, string description, byte[] report65, bool requiresCommit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(report65);
        if (report65.Length != StatusQuery.ReportSize)
            throw new ArgumentException($"Report must be exactly {StatusQuery.ReportSize} bytes long.", nameof(report65));
        if (report65[0] != 0)
            throw new ArgumentException("Windows prefix byte [0] must be 0x00.", nameof(report65));

        Name = name;
        Description = description;
        RequiresCommit = requiresCommit;
        _report65 = report65.ToArray();
    }

    public string Name { get; }
    public string Description { get; }
    public bool RequiresCommit { get; }

    /// <summary>Returns a defensive copy of the 65-byte Windows HID report (leading 0x00 prefix + 64 payload bytes).</summary>
    public byte[] CopyReport65() => _report65.ToArray();

    /// <summary>Returns the 64 payload bytes (excluding the Windows 0x00 prefix) as a compact uppercase hex string.</summary>
    public string ToHexPayload() => Convert.ToHexString(_report65.AsSpan(1));
}

public static partial class VerifiedCommands
{
    public static VerifiedCommand CommitCommand() =>
        new("Commit", "Apply changes (50 55)", Commit(), requiresCommit: false);

    public static VerifiedCommand SetTouchLedModeCommand(TouchLedMode mode) =>
        new("SetTouchLedMode", mode switch
        {
            TouchLedMode.SyncWithKeyboard => "Sync touch LEDs with keyboard lighting",
            TouchLedMode.BatteryMode => "Set touch LEDs to battery mode",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        }, SetTouchLedMode(mode), requiresCommit: true);

    public static VerifiedCommand SetSleepTimerCommand(SleepTimerPreset preset) =>
        new("SetSleepTimer", preset switch
        {
            SleepTimerPreset.Minutes1 => "Set sleep timer to 1 minute",
            SleepTimerPreset.Minutes2 => "Set sleep timer to 2 minutes",
            SleepTimerPreset.Minutes3 => "Set sleep timer to 3 minutes",
            SleepTimerPreset.Minutes5 => "Set sleep timer to 5 minutes",
            SleepTimerPreset.Minutes10 => "Set sleep timer to 10 minutes",
            SleepTimerPreset.Never => "Disable sleep timer (Never)",
            _ => throw new ArgumentOutOfRangeException(nameof(preset))
        }, SetSleepTimer(preset), requiresCommit: true);

    public static VerifiedCommand SetBatteryWarningCommand(BatteryWarningPreset preset) =>
        new("SetBatteryWarning", preset switch
        {
            BatteryWarningPreset.Never => "Disable battery warning LED (Never)",
            BatteryWarningPreset.Percent10 => "Set battery warning LED to 10%",
            BatteryWarningPreset.Percent20 => "Set battery warning LED to 20%",
            BatteryWarningPreset.Percent30 => "Set battery warning LED to 30%",
            BatteryWarningPreset.Percent40 => "Set battery warning LED to 40%",
            BatteryWarningPreset.Percent50 => "Set battery warning LED to 50%",
            _ => throw new ArgumentOutOfRangeException(nameof(preset))
        }, SetBatteryWarning(preset), requiresCommit: true);

    public static VerifiedCommand SetPowerSaveActionCommand(PowerSaveAction action) =>
        new("SetPowerSaveAction", action switch
        {
            PowerSaveAction.Off => "Disable power-save mode",
            PowerSaveAction.TurnOffKeyboardLeds => "Power-save mode: turn off keyboard LEDs",
            PowerSaveAction.DimKeyboardLeds => "Power-save mode: dim keyboard LEDs",
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        }, SetPowerSaveAction(action), requiresCommit: true);

    public static VerifiedCommand RemapActionCommand(byte sourceCode, byte targetCode) =>
        new("RemapAction", $"Source 0x{sourceCode:X2} → Target 0x{targetCode:X2}",
            RemapAction(sourceCode, targetCode), requiresCommit: true);

    public static VerifiedCommand DisableActionCommand(byte sourceCode) =>
        new("DisableAction", $"Disable source 0x{sourceCode:X2}",
            DisableAction(sourceCode), requiresCommit: true);

    public static VerifiedCommand ResetActionToDefaultCommand(byte sourceCode) =>
        new("ResetActionToDefault", $"Reset source 0x{sourceCode:X2} to default",
            ResetActionToDefault(sourceCode), requiresCommit: true);

    public static VerifiedCommand SetLightingStaticCommand(byte r, byte g, byte b, byte brightnessPercent = 50) =>
        new("SetLightingStatic", $"Static #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%)",
            SetLightingStatic(r, g, b, brightnessPercent), requiresCommit: true);

    public static VerifiedCommand SetLightingBreathingCommand(byte r, byte g, byte b, byte brightnessPercent = 50) =>
        new("SetLightingBreathing", $"Breathing #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%)",
            SetLightingBreathing(r, g, b, brightnessPercent), requiresCommit: true);

    public static VerifiedCommand SetLightingReactiveCommand(byte r, byte g, byte b, byte brightnessPercent = 50,
        ReactiveSpeed speed = ReactiveSpeed.Normal) =>
        new("SetLightingReactive", $"Reactive #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%, {speed})",
            SetLightingReactive(r, g, b, brightnessPercent, speed), requiresCommit: true);

    public static VerifiedCommand SetLightingOffCommand() =>
        new("SetLightingOff", "Turn off lighting (Static 100%, RGB 00/00/00)",
            SetLightingOff(), requiresCommit: true);

    public static VerifiedCommand SetLightingPresetCommand(LightingEffectPreset preset) =>
        new("SetLightingPreset", $"Lighting preset {preset}",
            SetLightingPreset(preset), requiresCommit: true);

    public static VerifiedCommand SetLightingDoubleColorCommand(
        LightingEffectPreset effect,
        byte r1, byte g1, byte b1,
        byte r2, byte g2, byte b2,
        byte brightnessPercent = 50,
        ReactiveSpeed reactiveSpeed = ReactiveSpeed.Normal) =>
        new("SetLightingDoubleColor", $"{effect} double #{r1:X2}{g1:X2}{b1:X2} / #{r2:X2}{g2:X2}{b2:X2} ({brightnessPercent}%)",
            SetLightingDoubleColor(effect, r1, g1, b1, r2, g2, b2, brightnessPercent, reactiveSpeed), requiresCommit: true);

    public static VerifiedCommand SetLightingRainbowCommand(
        byte brightnessPercent = 50,
        LightingDirection direction = LightingDirection.Right,
        LightingWidth width = LightingWidth.High,
        IReadOnlyList<GradientStop>? stops = null) =>
        new("SetLightingRainbow", $"Rainbow ({brightnessPercent}%, {direction}, {width})",
            SetLightingRainbow(brightnessPercent, direction, width, stops), requiresCommit: true);

    public static VerifiedCommand SetLightingRippleCommand(
        byte brightnessPercent = 50,
        LightingWidth width = LightingWidth.High) =>
        new("SetLightingRipple", $"Ripple ({brightnessPercent}%, {width})",
            SetLightingRipple(brightnessPercent, width), requiresCommit: true);

    public static VerifiedCommand SetLightingQuicksandCommand(
        byte brightnessPercent = 50,
        QuicksandSpeed speed = QuicksandSpeed.Normal,
        LightingDirection direction = LightingDirection.Down,
        bool random = false) =>
        new("SetLightingQuicksand", $"Quicksand ({brightnessPercent}%, {speed}, {direction}, {(random ? "Random" : "Pattern")})",
            SetLightingQuicksand(brightnessPercent, speed, direction, random), requiresCommit: true);

    public static VerifiedCommand SetLightingStarryNightCommand(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        StarryNightSpeed speed = StarryNightSpeed.Normal) =>
        new("SetLightingStarryNight", $"Starry Night #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%, {speed})",
            SetLightingStarryNight(r, g, b, brightnessPercent, speed), requiresCommit: true);

    public static VerifiedCommand SetLightingCurrentCommand(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        bool backgroundEnabled = false,
        byte bgR = 0xFF, byte bgG = 0xFF, byte bgB = 0x00) =>
        new("SetLightingCurrent", $"Current #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%, BG {(backgroundEnabled ? $"#{bgR:X2}{bgG:X2}{bgB:X2}" : "Off")})",
            SetLightingCurrent(r, g, b, brightnessPercent, backgroundEnabled, bgR, bgG, bgB), requiresCommit: true);

    public static VerifiedCommand SetLightingRaindropCommand(
        byte r, byte g, byte b,
        byte brightnessPercent = 50,
        RaindropSpeed speed = RaindropSpeed.Normal,
        bool backgroundEnabled = false,
        byte bgR = 0xFF, byte bgG = 0xFF, byte bgB = 0x00) =>
        new("SetLightingRaindrop", $"Raindrop #{r:X2}{g:X2}{b:X2} ({brightnessPercent}%, {speed}, BG {(backgroundEnabled ? $"#{bgR:X2}{bgG:X2}{bgB:X2}" : "Off")})",
            SetLightingRaindrop(r, g, b, brightnessPercent, speed, backgroundEnabled, bgR, bgG, bgB), requiresCommit: true);

    public static DirectLedFrame BuildDirectLedFrame(IReadOnlyList<DirectLedColor> leds) =>
        new(BuildDirectLedPackets(leds));

    public static DirectLedFrame BuildSolidDirectLedFrame(byte r, byte g, byte b)
    {
        var leds = new DirectLedColor[DirectLedCount];
        var index = 0;
        for (var row = 0; row < 8; row++)
        {
            for (var col = 0; col < 18; col++)
                leds[index++] = new DirectLedColor((byte)((col << 3) | row), r, g, b);
        }
        return BuildDirectLedFrame(leds);
    }
}

/// <summary>
/// Immutable, pre-validated 10-packet direct per-key RGB frame (14e_aura_sync_stream: C0 81 × 10 → C0 82 90 ACK).
/// </summary>
public sealed class DirectLedFrame
{
    private readonly byte[][] _packets;

    internal DirectLedFrame(byte[][] packets)
    {
        if (packets.Length != VerifiedCommands.DirectLedPacketCount)
            throw new ArgumentException($"Expected {VerifiedCommands.DirectLedPacketCount} packets.", nameof(packets));
        _packets = packets.Select(p => p.ToArray()).ToArray();
    }

    public int PacketCount => _packets.Length;

    public byte[][] CopyPackets65() => _packets.Select(p => p.ToArray()).ToArray();

    public string FirstPacketPayloadHex() => Convert.ToHexString(_packets[0].AsSpan(1));
}
