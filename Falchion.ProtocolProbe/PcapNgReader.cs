using static System.Buffers.Binary.BinaryPrimitives;

namespace Falchion.ProtocolProbe;

internal static class PcapNgReader
{
    private const ushort UsbPcap = 249;
    private const uint SectionHeader = 0x0A0D0D0A;

    public static void Read(Stream stream, CaptureAnalyzer analyzer)
    {
        using var reader = new BinaryReader(stream);
        var interfaces = new List<ushort>();
        var decoder = new UsbPcapDecoder(analyzer);
        bool inSection = false, hasUsb = false;
        long number = 0;
        while (stream.Position < stream.Length)
        {
            var type = reader.ReadUInt32();
            var length = reader.ReadUInt32();
            if (length is < 12 or > 16 * 1024 * 1024 || length % 4 != 0 ||
                length - 8 > stream.Length - stream.Position)
                throw new InvalidDataException("Invalid or truncated PCAPNG block length.");

            byte[] body = reader.ReadBytes((int)length - 12);
            if (reader.ReadUInt32() != length)
                throw new InvalidDataException("Mismatched PCAPNG block lengths.");
            if (!inSection && type != SectionHeader)
                throw new InvalidDataException("Missing PCAPNG section header block.");

            switch (type)
            {
                case SectionHeader:
                    if (body.Length < 16 || ReadUInt32LittleEndian(body) != 0x1A2B3C4D)
                        throw new InvalidDataException("Only little-endian PCAPNG is supported.");
                    interfaces.Clear();
                    analyzer.NewSection();
                    decoder = new UsbPcapDecoder(analyzer);
                    inSection = true;
                    break;
                case 1: // Interface Description Block
                    if (body.Length < 8)
                        throw new InvalidDataException("Incomplete interface description block.");
                    var linkType = ReadUInt16LittleEndian(body);
                    interfaces.Add(linkType);
                    hasUsb |= linkType == UsbPcap;
                    break;
                case 6: // Enhanced Packet Block
                    number++;
                    if (body.Length < 20)
                        throw new InvalidDataException($"Frame {number} has an incomplete header.");
                    var index = ReadUInt32LittleEndian(body);
                    var captured = ReadUInt32LittleEndian(body.AsSpan(12));
                    var original = ReadUInt32LittleEndian(body.AsSpan(16));
                    if (index >= interfaces.Count || captured > body.Length - 20 || captured > original)
                        throw new InvalidDataException($"Frame {number} has invalid metadata.");
                    if (interfaces[(int)index] == UsbPcap && captured == original)
                        decoder.Decode(number, body.AsSpan(20, (int)captured));
                    break;
                case 2 or 3:
                    throw new InvalidDataException("Export as PCAPNG with Enhanced Packet Blocks.");
            }
        }

        if (!hasUsb)
            throw new InvalidDataException("No USBPcap interface (LinkType 249) found in capture.");
    }
}

internal sealed class UsbPcapDecoder(CaptureAnalyzer analyzer)
{
    private readonly Dictionary<(UsbAddress, ulong Irp), (ushort Interface, ushort Length)> _reads = [];

    public void Decode(long number, ReadOnlySpan<byte> packet)
    {
        if (packet.Length < 27)
            throw new InvalidDataException($"Incomplete USBPcap header in frame {number}.");

        var header = ReadUInt16LittleEndian(packet);
        var length = ReadUInt32LittleEndian(packet[23..]);
        if (header < 27 || header > packet.Length || length > packet.Length - header)
            throw new InvalidDataException($"Invalid USBPcap length in frame {number}.");

        var address = new UsbAddress(ReadUInt16LittleEndian(packet[17..]), ReadUInt16LittleEndian(packet[19..]));
        var endpoint = packet[21];
        var payload = packet.Slice(header, (int)length);
        if (packet[22] == 1)
        {
            analyzer.Accept(number, address, $"INT 0x{endpoint:X2}", payload);
            return;
        }

        if (packet[22] != 2 || header < 28)
            return;

        var irp = (address, ReadUInt64LittleEndian(packet[2..]));
        var stage = packet[27];
        if (stage == 0 && payload.Length >= 8)
        {
            // USBPcap >= 1.5 places SET_REPORT data after the eight setup bytes.
            _reads.Remove(irp);
            var index = ReadUInt16LittleEndian(payload[4..]);
            var expected = ReadUInt16LittleEndian(payload[6..]);
            if (payload[0] == 0x21 && payload[1] == 9 && payload.Length - 8 == expected)
                analyzer.Accept(number, address, $"SET_REPORT IF={index}", payload[8..]);
            if (payload[0] == 0xA1 && payload[1] == 1 && expected is 64 or 65)
                _reads[irp] = (index, expected);
            return;
        }

        if (stage is not (1 or 3))
            return;

        if (_reads.Remove(irp, out var request))
        {
            if (request.Length == payload.Length)
                analyzer.Accept(number, address, $"GET_REPORT IF={request.Interface}", payload);
            return;
        }

        if ((packet[16] & 1) != 0 && ReadUInt32LittleEndian(packet[10..]) == 0)
            analyzer.IdentifyDescriptor(address, payload);
    }
}
