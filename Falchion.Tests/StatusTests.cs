using Falchion.Hid;
using Falchion.Protocol;
using Falchion.ProtocolProbe;

namespace Falchion.Tests;

public class StatusTests
{
    // Captured directly from 0B05:193C MI_01 with HidSharp, including the zero prefix.
    private static byte[] WiredBattery() =>
        Convert.FromHexString("0012010000000A020101026406".PadRight(130, '0'));

    private static byte[] WiredFirmware() =>
        Convert.FromHexString("0012000000029232000600010001".PadRight(130, '0'));

    [Fact]
    public void QuerySequenceOnlySendsExactStatusReports()
    {
        var mock = new MockHidTransport(WiredBattery(), WiredFirmware());
        var status = BatteryStatus.Parse(mock.Query(StatusQuery.Battery));
        var version = FirmwareStatus.Parse(mock.Query(StatusQuery.Firmware), FalchionDevice.Wired);

        Assert.Equal(100, status.Percent);
        Assert.Equal(10, status.Gauge);
        Assert.True(status.IsCharging);
        Assert.Equal("32.92.02", version);
        Assert.Collection(mock.Requests,
            r => Assert.Equal("001201".PadRight(130, '0'), Convert.ToHexString(r)),
            r => Assert.Equal("001200".PadRight(130, '0'), Convert.ToHexString(r)));
    }

    [Fact]
    public void ReportBuffersAreIsolated()
    {
        var output = StatusQuery.Battery.CreateReport();
        Array.Fill(output, (byte)0xFF);
        Assert.Equal("001201".PadRight(130, '0'), Convert.ToHexString(StatusQuery.Battery.CreateReport()));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(77, 1, true)]
    [InlineData(99, 2, null)]
    public void DecodesPercentageIndependentlyOfGauge(byte percent, byte flag, bool? expected)
    {
        var raw = WiredBattery();
        raw[11] = percent;
        raw[9] = flag;
        var status = BatteryStatus.Parse(raw);
        Assert.Equal(percent, status.Percent);
        Assert.Equal(expected, status.IsCharging);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0xFF)]
    [InlineData(2, 0)]
    [InlineData(11, 101)]
    public void RejectsWrongReplyOrInvalidPercentage(int index, byte value)
    {
        var raw = WiredBattery();
        raw[index] = value;
        Assert.Throws<InvalidDataException>(() => BatteryStatus.Parse(raw));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(64)]
    [InlineData(66)]
    public void RejectsNonWindowsLengths(int length)
    {
        var raw = WiredBattery();
        Array.Resize(ref raw, length);
        Assert.Throws<InvalidDataException>(() => BatteryStatus.Parse(raw));
    }

    [Fact]
    public void WiredVersionMatchesArmouryCrateWithDifferentTrailingStatusBytes()
    {
        var reply = Convert.FromHexString("001200000002923200060201002A".PadRight(130, '0'));
        Assert.Equal("32.92.02", FirmwareStatus.Parse(reply, FalchionDevice.Wired));
    }

    [Fact]
    public void ParseInfoExtractsVersionForWiredAndNullForWireless()
    {
        var wiredReply = Convert.FromHexString("00120000000292320006030500BC".PadRight(130, '0'));
        var info = FirmwareStatus.ParseInfo(wiredReply, FalchionDevice.Wired);
        Assert.Equal("32.92.02", info.Version);

        // Wireless receiver fields remain unverified
        var wirelessInfo = FirmwareStatus.ParseInfo(wiredReply, FalchionDevice.Wireless);
        Assert.Null(wirelessInfo.Version);
    }

    [Fact]
    public void BatteryParseInfoExtractsObservedPowerFields()
    {
        // Standard 3 min / LEDs Off / 20% capture (06b #13: [7]=02, [8]=01, [10]=02)
        var sleep3Reply = Convert.FromHexString("0012010000000A02010102640B".PadRight(130, '0'));
        var info3 = BatteryStatus.ParseInfo(sleep3Reply);
        Assert.Equal((byte)100, info3.Percent);
        Assert.Equal((byte)10, info3.Gauge);
        Assert.True(info3.IsCharging);
        Assert.Equal((byte)0x02, info3.SleepTimerRaw);
        Assert.Equal((byte)0x01, info3.PowerSaveActionRaw);
        Assert.Equal((byte)0x02, info3.BatteryWarningRaw);

        // 10_power_all #85 during SLEEP_NEVER ([7]=FF, [8]=01, [10]=02)
        var sleepNeverReply = Convert.FromHexString("0012010000000AFF0101026403".PadRight(130, '0'));
        var infoNever = BatteryStatus.ParseInfo(sleepNeverReply);
        Assert.Equal((byte)100, infoNever.Percent);
        Assert.Equal((byte)0xFF, infoNever.SleepTimerRaw);
        Assert.Equal((byte)0x01, infoNever.PowerSaveActionRaw);
        Assert.Equal((byte)0x02, infoNever.BatteryWarningRaw);

        // Live-verified 0B05:193C (FW 32.92.02): Never / Dim (02) / 50% (05)
        var liveReply = Convert.FromHexString("0012010000000AFF0201056406".PadRight(130, '0'));
        var infoLive = BatteryStatus.ParseInfo(liveReply);
        Assert.Equal((byte)0xFF, infoLive.SleepTimerRaw);
        Assert.Equal((byte)0x02, infoLive.PowerSaveActionRaw);
        Assert.Equal((byte)0x05, infoLive.BatteryWarningRaw);

        // Live-verified 0B05:193C: Never / Off (00) / Never (00)
        var offReply = Convert.FromHexString("0012010000000AFF0001006406".PadRight(130, '0'));
        var infoOff = BatteryStatus.ParseInfo(offReply);
        Assert.Equal((byte)0xFF, infoOff.SleepTimerRaw);
        Assert.Equal((byte)0x00, infoOff.PowerSaveActionRaw);
        Assert.Equal((byte)0x00, infoOff.BatteryWarningRaw);
    }

    [Fact]
    public void ProbeShowsWiredVersionWithoutProfileOutput()
    {
        var transport = new MockHidTransport(WiredFirmware()) { ProductId = FalchionDevice.Wired };
        using var output = new StringWriter();
        Assert.Equal(0, Program.ShowStatus(transport, StatusQuery.Firmware, output));
        Assert.Equal(StatusQuery.Firmware.CreateReport(), Assert.Single(transport.Requests));
        Assert.Contains("Keyboard version [7,6,5] = 32.92.02", output.ToString());
        Assert.DoesNotContain("Profile", output.ToString());
    }

    [Fact]
    public void ProbeDoesNotInterpretWiredFieldsOnReceiver()
    {
        var transport = new MockHidTransport(WiredFirmware(), WiredBattery()) { ProductId = FalchionDevice.Wireless };
        using var output = new StringWriter();
        Assert.Equal(0, Program.ShowStatus(transport, StatusQuery.Firmware, output));
        Assert.Equal(0, Program.ShowStatus(transport, StatusQuery.Battery, output));
        Assert.DoesNotContain("Profile", output.ToString());
        Assert.DoesNotContain("Sleep", output.ToString());
        Assert.DoesNotContain("Power Save", output.ToString());
        Assert.DoesNotContain("Battery Warning", output.ToString());
        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact]
    public void WiredOffsetsAreNeverAppliedToReceiverOrOtherProducts()
    {
        Assert.Null(FirmwareStatus.Parse(WiredFirmware(), FalchionDevice.Wireless));
        Assert.Throws<ArgumentOutOfRangeException>(() => FirmwareStatus.Parse(WiredFirmware(), 0x193D));
    }

    [Fact]
    public void ProbeRequiresKnownTransportBeforeShowingFirmware()
    {
        var unknown = new MockHidTransport(WiredFirmware());
        Assert.Throws<InvalidOperationException>(() => Program.ShowStatus(unknown, StatusQuery.Firmware));
        var wired = new MockHidTransport(WiredFirmware()) { ProductId = FalchionDevice.Wired };
        Assert.Equal(0, Program.ShowStatus(wired, StatusQuery.Firmware));
        Assert.Single(wired.Requests);
    }

    [Fact]
    public void FirmwareRejectsBatteryReplyAndTruncation()
    {
        Assert.Throws<InvalidDataException>(() => FirmwareStatus.Parse(WiredBattery(), FalchionDevice.Wired));
        Assert.Throws<InvalidDataException>(() => FirmwareStatus.Parse(WiredFirmware()[..64], FalchionDevice.Wired));
    }

    [Fact]
    public void RejectsVersionNak()
    {
        var raw = WiredFirmware();
        raw[5] = 0xFA;
        Assert.Throws<InvalidDataException>(() => FirmwareStatus.Parse(raw, FalchionDevice.Wired));
    }

    [Fact]
    public void DoesNotRetryOnTimeoutOrInvalidInput()
    {
        var mock = new MockHidTransport(WiredFirmware());
        Assert.Throws<InvalidDataException>(() => Program.ShowStatus(mock, StatusQuery.Battery));
        Assert.Single(mock.Requests);
        Assert.Throws<TimeoutException>(() => Program.ShowStatus(mock, StatusQuery.Battery));
        Assert.Equal(2, mock.Requests.Count);
    }

    [Theory]
    [InlineData(0x193C, "mi_01", 0xFF00, 65, 65, true, true)]
    [InlineData(0x193E, "MI_01", 0xFF00, 65, 65, true, true)]
    [InlineData(0x193D, "mi_01", 0xFF00, 65, 65, true, false)]
    [InlineData(0x193E, "mi_02", 0xFF00, 65, 65, true, false)]
    [InlineData(0x193C, "mi_01", 0xFFC0, 65, 65, true, false)]
    [InlineData(0x193C, "mi_01", 0xFF00, 64, 65, true, false)]
    [InlineData(0x193C, "mi_01", 0xFF00, 65, 64, true, false)]
    [InlineData(0x193C, "mi_01", 0xFF00, 65, 65, false, false)]
    public void FiltersCollections(int pid, string mi, uint page, int input, int output,
        bool unnumbered, bool expected)
    {
        var info = new HidCollection(0x0B05, pid, $@"\\?\hid#vid_0b05&pid_{pid:X4}&{mi}#test",
            [page << 16 | 1], input, output, 0, unnumbered);
        Assert.Equal(expected, info.IsStatusInterface);
        Assert.False((info with { VendorId = 0x1234 }).IsStatusInterface);
        Assert.False((info with { Error = "failed" }).IsStatusInterface);
    }
}
