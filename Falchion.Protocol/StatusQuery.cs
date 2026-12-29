namespace Falchion.Protocol;

public sealed class StatusQuery
{
    public const int PayloadSize = 64;
    public const int ReportSize = PayloadSize + 1;
    private const byte Command = 0x12;
    private readonly byte _selector;

    public static StatusQuery Battery { get; } = new(0x01);
    public static StatusQuery Firmware { get; } = new(0x00);

    private StatusQuery(byte selector) => _selector = selector;

    // Windows reserves byte zero even for an unnumbered HID collection.
    public byte[] CreateReport()
    {
        var report = new byte[ReportSize];
        report[1] = Command;
        report[2] = _selector;
        return report;
    }

    internal void Validate(ReadOnlySpan<byte> report)
    {
        if (report.Length != ReportSize || report[0] != 0 ||
            report[1] != Command || report[2] != _selector)
        {
            throw new InvalidDataException(
                $"Expected {ReportSize} bytes with header 00 {Command:X2} {_selector:X2}.");
        }
    }
}

public readonly record struct BatteryInfo(byte Percent, byte Gauge, byte ChargeFlag, byte? SleepTimerRaw = null)
{
    public bool? IsCharging => ChargeFlag switch { 0 => false, 1 => true, _ => null };
}

public readonly record struct BatteryStatus(byte Percent, byte Gauge, byte ChargeFlag)
{
    public bool? IsCharging => ChargeFlag switch { 0 => false, 1 => true, _ => null };

    public static BatteryStatus Parse(ReadOnlySpan<byte> report)
    {
        var info = ParseInfo(report);
        return new BatteryStatus(info.Percent, info.Gauge, info.ChargeFlag);
    }

    public static BatteryInfo ParseInfo(ReadOnlySpan<byte> report)
    {
        StatusQuery.Battery.Validate(report);
        // G-Helper Falchion.ParseBattery overrides the generic keyboard gauge decoder.
        if (report[11] > 100)
            throw new InvalidDataException($"Invalid battery level at index 11 ({report[11]}).");

        // Windows index 7 (payload offset 6) was 0x02 with Sleep=3 min and 0xFF with Sleep=Never (10_power_all #85).
        return new BatteryInfo(report[11], report[6], report[9], report[7]);
    }
}

public readonly record struct FirmwareInfo(string? Version);

public static class FirmwareStatus
{
    public static string? Parse(ReadOnlySpan<byte> report, int productId) =>
        ParseInfo(report, productId).Version;

    public static FirmwareInfo ParseInfo(ReadOnlySpan<byte> report, int productId)
    {
        StatusQuery.Firmware.Validate(report);
        if (productId == FalchionDevice.Wireless)
            return new FirmwareInfo(null);
        if (productId != FalchionDevice.Wired)
            throw new ArgumentOutOfRangeException(nameof(productId));
        if (report[5] == 0xFA)
            throw new InvalidDataException("Version query rejected by device.");

        return new FirmwareInfo($"{report[7]:X2}.{report[6]:X2}.{report[5]:X2}");
    }
}
