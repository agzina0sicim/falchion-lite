using System.Buffers.Binary;
using System.Text;
using Falchion.ProtocolProbe;

namespace Falchion.Tests;

public class CaptureTests
{
    private readonly StringWriter _output = new();

    [Fact]
    public void HexSupportsCommonSeparatorsAndSkipsOtherLengths()
    {
        byte[] report = new byte[64];
        string dump = $"{Convert.ToHexString(report)}\n";
        dump += $"{new string('F', 126)}\n{new string('F', 132)}\n";
        report[0] = 0xA1;
        report[63] = 0xEF;
        dump += BitConverter.ToString(report) + "\n" + BitConverter.ToString(report).Replace('-', ':');

        HexDump.Read(Text(dump), new CaptureAnalyzer(_output));
        var result = _output.ToString();
        Assert.Contains("#4", result);
        Assert.Contains("[0] 00->A1  [63] 00->EF", result);
        Assert.Contains("identical", result);
        Assert.DoesNotContain("FF", result);
    }

    [Fact]
    public void OffsetDumpUsesOnlyDataBytesAndKeepsSeparateReportIds()
    {
        var dump = new StringBuilder();
        foreach (byte id in new byte[] { 1, 2, 1 })
        {
            dump.AppendLine($"0000   {id:X2} {string.Concat(Enumerable.Repeat("00 ", 15))}  ................");
            for (int i = 16; i < 64; i += 16)
                dump.AppendLine($"{i:X4}   {string.Concat(Enumerable.Repeat("00 ", 16))}  ................");
            dump.AppendLine("0040   00                                                  .");
        }

        HexDump.Read(Text(dump.ToString()), new CaptureAnalyzer(_output));
        var result = _output.ToString();
        Assert.Contains("ID=0x02", result);
        Assert.Contains("ID=0x01  identical", result);
    }

    [Fact]
    public async Task JsonAssociatesDescriptorAndSeparatesEndpointsWithoutDuplicateFields()
    {
        var first = new string('0', 128);
        var second = "05" + first[2..];
        var json = $$$$$"""
        [
          {"_source":{"layers":{"usb":{"usb.bus_id":"1","usb.device_address":"3"},
            "descriptor":{"usb.idVendor":"0x0b05","usb.idProduct":"0x193e"}}}},
          {"usb.bus_id":1,"usb.device_address":3,"usb.endpoint_address":"0x01",
            "usb.transfer_type":"0x01","usb.capdata":"{{{{{first}}}}}","data.data":"{{{{{first}}}}}"},
          {"usb.bus_id":1,"usb.device_address":3,"usb.endpoint_address":"0x81",
            "usb.transfer_type":"1","usbhid.data.vendor":["{{{{{first}}}}}"]},
          {"usb.bus_id":1,"usb.device_address":3,"usb.endpoint_address":"0x01",
            "usb.transfer_type":1,"frame.number":["88"],"usbhid.data":"{{{{{second}}}}}"},
          {"usb.bus_id":1,"usb.device_address":3,"usb.transfer_type":"3","usb.capdata":"{{{{{second}}}}}"},
          {"usb.bus_id":2,"usb.device_address":3,"usb.capdata":"{{{{{second}}}}}"},
          {"usb.bus_id":1,"usb.device_address":3,"usb.idVendor":"0xAAAA","usb.idProduct":"0x193E"},
          {"usb.bus_id":1,"usb.device_address":3,"usb.capdata":"{{{{{second}}}}}"}
        ]
        """;
        await WiresharkJson.ReadAsync(Text(json), new CaptureAnalyzer(_output));
        var result = _output.ToString();
        Assert.Contains("USB 1:3 = 0B05:193E", result);
        Assert.Contains("#88 1:3 INT 0x01  [0] 00->05", result);
        Assert.Equal(3, Lines(result).Count());
        Assert.DoesNotContain("identical", result);
    }

    [Fact]
    public async Task TSharkRawControlResponseMatchesPcapNgDeviceIdentification()
    {
        var descriptor = Descriptor(0x193C);
        var report = new byte[64];
        using var capture = BuildPcap(Packet(descriptor, endpoint: 0x80, stage: 3), Packet(report));
        var expected = new StringWriter();
        PcapNgReader.Read(capture, new CaptureAnalyzer(expected));
        await WiresharkJson.ReadAsync(Text(RawControlCapture(descriptor)), new CaptureAnalyzer(_output));

        Assert.Contains("USB 1:5 = 0B05:193C", _output.ToString());
        Assert.Single(Lines(_output.ToString()));
        Assert.Equal(expected.ToString(), _output.ToString());
    }

    [Theory]
    [InlineData(0, 3, 0x80, 1)]
    [InlineData(2, 0, 0x80, 0)]
    [InlineData(2, 3, 0x01, 0)]
    [InlineData(2, 3, 0x80, 1)]
    [InlineData(1, 3, 0x80, 0)]
    public async Task RawResponseRequiresSuccessfulControlIn(int transfer, int stage, int endpoint, int status)
    {
        var json = RawControlCapture(Descriptor(0x193C), transfer, stage, endpoint, status);
        await WiresharkJson.ReadAsync(Text(json), new CaptureAnalyzer(_output));
        Assert.Empty(_output.ToString());
    }

    [Fact]
    public async Task RawDescriptorForDifferentProductExcludesManualAddress()
    {
        var json = RawControlCapture(Descriptor(0x193D));
        await WiresharkJson.ReadAsync(Text(json), new CaptureAnalyzer(_output, new UsbAddress(1, 5)));
        Assert.Empty(_output.ToString());
    }

    private static string RawControlCapture(byte[] descriptor, int transfer = 2,
        int stage = 3, int endpoint = 0x80, int status = 0) => $$$"""
        [
          {"usb":{"usb.bus_id":"1","usb.device_address":"5","usb.transfer_type":"0x{{{transfer:X2}}}",
            "usb.control_stage":"{{{stage}}}","usb.endpoint_address":"0x{{{endpoint:X2}}}",
            "usb.usbd_status":"0x{{{status:X8}}}","usb.data_len":"18"},
            "usb.control.Response":"{{{BitConverter.ToString(descriptor).Replace('-', ':')}}}"},
          {"usb.bus_id":1,"usb.device_address":5,"usb.endpoint_address":"0x01",
            "usb.transfer_type":"0x01","usb.capdata":"{{{new string('0', 128)}}}"}
        ]
        """;

    [Fact]
    public async Task ExplicitAddressAcceptsUnknownDeviceButNeverOverridesConflictingIds()
    {
        var data = new string('0', 128);
        var json = $$"""
            [
              {"usb.bus_id":2,"usb.device_address":5,"usb.data_fragment":"{{data}}"},
              {"usb.bus_id":1,"usb.device_address":5,"usb.data_fragment":"{{data}}"},
              {"usb.bus_id":2,"usb.device_address":5,"usb.idVendor":"0b05","usb.idProduct":"193D"},
              {"usb.bus_id":2,"usb.device_address":5,"usb.data_fragment":"{{data}}"}
            ]
            """;
        await WiresharkJson.ReadAsync(Text(json), new CaptureAnalyzer(_output, UsbAddress.Parse("2:5")));
        Assert.StartsWith("#1 ", Assert.Single(Lines(_output.ToString())));
    }

    [Fact]
    public void PcapNgTracksInterruptAndHidSetupAndCompletion()
    {
        byte[] data = new byte[64];
        byte[] changed = new byte[64];
        changed[11] = 0x44;
        using var capture = BuildPcap(
            Packet(Descriptor(0x193C), stage: 3),
            Packet(data),
            Packet(changed, endpoint: 0x81),
            Packet(changed),
            Packet([0x21, 9, 0, 2, 1, 0, 64, 0, .. data], stage: 0),
            Packet([0x21, 9, 0, 2, 1, 0, 64, 0, .. changed], stage: 0),
            Packet([0xA1, 1, 0, 3, 1, 0, 64, 0], stage: 0),
            Packet(data, stage: 3),
            Packet(data, stage: 3),
            Packet(new byte[8]),
            Packet(Descriptor(0x9999), stage: 3),
            Packet(changed));
        PcapNgReader.Read(capture, new CaptureAnalyzer(_output));
        var result = _output.ToString();
        Assert.Equal(6, Lines(result).Count());
        Assert.Contains("#3 1:5 INT 0x81", result);
        Assert.Contains("#4 1:5 INT 0x01  [11] 00->44", result);
        Assert.Contains("#6 1:5 SET_REPORT IF=1  [11] 00->44", result);
        Assert.Contains("#8 1:5 GET_REPORT IF=1", result);
    }

    [Fact]
    public void PcapNgRejectsTruncatedAndOversizedBlocks()
    {
        using var truncated = BuildPcap(Packet(new byte[64]));
        truncated.SetLength(truncated.Length - 1);
        Assert.Throws<InvalidDataException>(() => PcapNgReader.Read(truncated, new CaptureAnalyzer(_output)));
        using var oversized = new MemoryStream([10, 13, 13, 10, 0xFC, 0xFF, 0xFF, 0xFF]);
        Assert.Throws<InvalidDataException>(() => PcapNgReader.Read(oversized, new CaptureAnalyzer(_output)));
    }

    [Theory]
    [InlineData("-1:1")]
    [InlineData("x:1")]
    [InlineData("0x02:0x45")]
    [InlineData("1:70000")]
    [InlineData("1")]
    public void RequiresDecimalBusAndDevice(string text) =>
        Assert.Throws<ArgumentException>(() => UsbAddress.Parse(text));

    private static MemoryStream Text(string value) => new(Encoding.UTF8.GetBytes(value));

    private static IEnumerable<string> Lines(string text) =>
        text.Split('\n').Where(line => line.StartsWith('#'));

    private static byte[] Descriptor(ushort pid)
    {
        byte[] descriptor = [18, 1, 0, 2, 0, 0, 0, 64, 5, 11, 0, 0, 0, 1, 1, 2, 0, 1];
        BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(10), pid);
        return descriptor;
    }

    private static byte[] Packet(byte[] data, byte endpoint = 1, byte? stage = null)
    {
        int header = stage.HasValue ? 28 : 27;
        byte[] packet = new byte[header + data.Length];
        packet[0] = (byte)header;
        packet[16] = (byte)(stage == 3 || endpoint >= 0x80 ? 1 : 0);
        packet[17] = 1;
        packet[19] = 5;
        packet[21] = endpoint;
        packet[22] = (byte)(stage.HasValue ? 2 : 1);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(23), data.Length);
        if (stage.HasValue)
            packet[27] = stage.Value;
        data.CopyTo(packet, header);
        return packet;
    }

    private static MemoryStream BuildPcap(params byte[][] packets)
    {
        var file = new MemoryStream();
        using var writer = new BinaryWriter(file, Encoding.UTF8, leaveOpen: true);
        writer.Write(Convert.FromHexString("0A0D0D0A1C0000004D3C2B1A01000000FFFFFFFFFFFFFFFF1C000000"));
        writer.Write(Convert.FromHexString("0100000014000000F9000000FFFF000014000000"));
        foreach (var packet in packets)
        {
            int padding = (4 - packet.Length % 4) % 4;
            int size = 32 + packet.Length + padding;
            writer.Write(6);
            writer.Write(size);
            writer.Write(new byte[12]);
            writer.Write(packet.Length);
            writer.Write(packet.Length);
            writer.Write(packet);
            writer.Write(new byte[padding]);
            writer.Write(size);
        }
        file.Position = 0;
        return file;
    }
}
