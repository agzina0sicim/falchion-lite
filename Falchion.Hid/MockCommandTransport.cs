using Falchion.Protocol;

namespace Falchion.Hid;

public sealed record MockLightingState(
    LightingEffectPreset Preset = LightingEffectPreset.Static,
    byte BrightnessPercent = 50,
    ReactiveSpeed Speed = ReactiveSpeed.Normal,
    byte R = 0x2E,
    byte G = 0xC4,
    byte B = 0xD6,
    bool IsOff = false);

public sealed record MockDeviceState(
    TouchLedMode TouchLedMode,
    SleepTimerPreset SleepTimer,
    BatteryWarningPreset BatteryWarning,
    PowerSaveAction PowerSaveAction,
    MockLightingState Lighting,
    IReadOnlyDictionary<string, byte> KeyTargetOverrides,
    IReadOnlyDictionary<byte, byte> TouchBindings);

/// <summary>
/// In-memory Falchion simulator (0B05:193C, FW 32.92.02) with a single device state.
/// Safe for offline development, UI interaction, and unit tests.
/// </summary>
public sealed class MockCommandTransport : IFalchionCommandTransport, IDirectLedTransport
{
    private readonly object _gate = new();
    private readonly List<CommandExecutionResult> _history = [];
    private readonly Dictionary<string, byte> _keyTargetOverrides = new(StringComparer.Ordinal);
    private readonly Dictionary<byte, byte> _touchBindings = [];

    private TouchLedMode _touchLedMode = TouchLedMode.BatteryMode;
    private SleepTimerPreset _sleepTimer = SleepTimerPreset.Minutes3;
    private BatteryWarningPreset _batteryWarning = BatteryWarningPreset.Percent20;
    private PowerSaveAction _powerSaveAction = PowerSaveAction.TurnOffKeyboardLeds;
    private MockLightingState _lighting = new();

    private static readonly Dictionary<byte, string> LabelByKeyCode = DeIsoLayout.Keys
        .Where(k => k.FirmwareKeyCode.HasValue)
        .ToDictionary(k => k.FirmwareKeyCode!.Value, k => k.Label);

    private static readonly HashSet<byte> TouchZones =
    [
        VerifiedCommands.TouchSwipeUp,
        VerifiedCommands.TouchSwipeDown,
        VerifiedCommands.TouchTapTop,
        VerifiedCommands.TouchTapMiddle,
        VerifiedCommands.TouchTapBottom
    ];

    private byte _rollingStatusCounter;

    public MockCommandTransport()
    {
        LastDevice = new HidCollection(
            FalchionDevice.VendorId,
            FalchionDevice.Wired,
            @"\\?\hid#vid_0b05&pid_193c&mi_01#mock",
            [(uint)FalchionDevice.VendorPage << 16 | 1],
            StatusQuery.ReportSize,
            StatusQuery.ReportSize,
            0,
            Unnumbered: true);
    }

    public string TransportName => "Simulation (In-Memory)";
    public bool SupportsWrites => true;
    public bool IsSimulated => true;
    public int? ProductId => FalchionDevice.Wired;
    public HidCollection? LastDevice { get; }

    public byte BatteryPercent { get; set; } = 85;
    public byte BatteryGauge { get; set; } = 9;
    public byte ChargeFlag { get; set; } = 1;

    public IReadOnlyList<CommandExecutionResult> History
    {
        get
        {
            lock (_gate)
                return _history.ToArray();
        }
    }

    public MockDeviceState GetStateSnapshot()
    {
        lock (_gate)
        {
            return new MockDeviceState(
                _touchLedMode,
                _sleepTimer,
                _batteryWarning,
                _powerSaveAction,
                _lighting,
                new Dictionary<string, byte>(_keyTargetOverrides, StringComparer.Ordinal),
                new Dictionary<byte, byte>(_touchBindings));
        }
    }

    public void ClearHistory()
    {
        lock (_gate)
            _history.Clear();
    }

    public byte[] Query(StatusQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        lock (_gate)
        {
            var report = query.CreateReport();
            if (query == StatusQuery.Battery)
            {
                report[6] = BatteryGauge;
                report[7] = (byte)_sleepTimer;
                report[8] = (byte)_powerSaveAction;
                report[9] = ChargeFlag;
                report[10] = (byte)_batteryWarning;
                report[11] = BatteryPercent;
                return report;
            }

            if (query == StatusQuery.Firmware)
            {
                report[5] = 0x02;
                report[6] = 0x92;
                report[7] = 0x32;
                report[9] = 0x06;
                report[13] = _rollingStatusCounter++;
                return report;
            }

            throw new NotSupportedException("Unknown status query.");
        }
    }

    public CommandExecutionResult Execute(VerifiedCommand command, bool? commit = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        lock (_gate)
        {
            var report = command.CopyReport65();
            ApplyCommand(report);

            var shouldCommit = commit ?? command.RequiresCommit;
            var commitResponse = shouldCommit ? VerifiedCommands.Commit() : null;
            var result = new CommandExecutionResult(
                command,
                IsDryRun: false,
                CommitSent: shouldCommit,
                EchoMatched: true,
                CommitEchoMatched: shouldCommit,
                Response65: report,
                CommitResponse65: commitResponse,
                TimestampUtc: DateTimeOffset.UtcNow.ToString("O"));

            _history.Add(result);
            return result;
        }
    }

    public int DirectLedFrameCount { get; private set; }

    public DirectLedExecutionResult SendDirectLedFrame(DirectLedFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        lock (_gate)
        {
            DirectLedFrameCount++;
            var ack = new byte[StatusQuery.ReportSize];
            ack[1] = 0xC0;
            ack[2] = 0x82;
            ack[3] = 0x90;
            return new DirectLedExecutionResult(
                IsDryRun: false,
                AckMatched: true,
                AckReport65: ack,
                ElapsedMs: 18,
                TimestampUtc: DateTimeOffset.UtcNow.ToString("O"));
        }
    }

    private void ApplyCommand(ReadOnlySpan<byte> report)
    {
        if (report[1] == 0x50 && report[2] == 0x55)
            return;

        if (report[1] != 0x51)
            return;

        switch (report[2])
        {
            case 0x0A:
                if (Enum.IsDefined((TouchLedMode)report[5]))
                    _touchLedMode = (TouchLedMode)report[5];
                break;
            case 0x38:
                if (Enum.IsDefined((SleepTimerPreset)report[5]))
                    _sleepTimer = (SleepTimerPreset)report[5];
                break;
            case 0x3A:
                if (Enum.IsDefined((BatteryWarningPreset)report[5]))
                    _batteryWarning = (BatteryWarningPreset)report[5];
                break;
            case 0x39:
                if (Enum.IsDefined((PowerSaveAction)report[5]))
                    _powerSaveAction = (PowerSaveAction)report[5];
                break;
            case 0x20:
                ApplyRemap(report[3], report[5]);
                break;
            case 0x2C:
                ApplyLighting(report);
                break;
        }
    }

    private void ApplyRemap(byte source, byte target)
    {
        if (TouchZones.Contains(source))
        {
            if (target == VerifiedCommands.TargetDefault)
                _touchBindings.Remove(source);
            else
                _touchBindings[source] = target;
            return;
        }

        if (LabelByKeyCode.TryGetValue(source, out var label))
        {
            if (target == VerifiedCommands.TargetDefault)
                _keyTargetOverrides.Remove(label);
            else
                _keyTargetOverrides[label] = target;
        }
    }

    private void ApplyLighting(ReadOnlySpan<byte> report)
    {
        var preset = (LightingEffectPreset)report[3];
        var speedByte = report[5];
        var brightness = report[6];
        var r = report[10];
        var g = report[11];
        var b = report[12];
        var isOff = preset == LightingEffectPreset.Static && speedByte == 0xFF &&
                    brightness == 100 && r == 0 && g == 0 && b == 0;
        var speed = Enum.IsDefined((ReactiveSpeed)speedByte) ? (ReactiveSpeed)speedByte : _lighting.Speed;

        _lighting = new MockLightingState(
            Preset: Enum.IsDefined(preset) ? preset : _lighting.Preset,
            BrightnessPercent: brightness,
            Speed: speed,
            R: r,
            G: g,
            B: b,
            IsOff: isOff);
    }
}
