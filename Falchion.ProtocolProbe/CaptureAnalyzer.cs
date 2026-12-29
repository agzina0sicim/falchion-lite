using System.Buffers.Binary;
using System.Globalization;
using Falchion.Protocol;

namespace Falchion.ProtocolProbe;

internal readonly record struct UsbAddress(ushort Bus, ushort Device)
{
    public static UsbAddress Parse(string value)
    {
        if (value.Split(':') is [var bus, var address]
            && ushort.TryParse(bus, NumberStyles.None, CultureInfo.InvariantCulture, out var b)
            && ushort.TryParse(address, NumberStyles.None, CultureInfo.InvariantCulture, out var a))
            return new(b, a);

        throw new ArgumentException("Specify USB address as BUS:ADDRESS, e.g. 1:5.");
    }

    public override string ToString() => $"{Bus}:{Device}";
}

internal sealed class CaptureAnalyzer(
    TextWriter output,
    UsbAddress? selected = null,
    Action<long, string, byte[]>? customSink = null,
    Action? onComplete = null)
{
    private readonly Dictionary<UsbAddress, (int Vendor, int Product)> _devices = [];
    private readonly Dictionary<(UsbAddress? Address, string Pipe, byte? Id), byte[]> _previous = [];
    private int _count;
    private int _unidentified;

    public async Task<int> AnalyzeAsync(string path)
    {
        using var input = File.OpenRead(path);
        if (customSink is null)
            output.WriteLine("Diff per USB address, pipe, and report ID | 0-based payload offsets (decimal)");
        if (selected is not null)
            output.WriteLine($"Manual assignment USB {selected} unless contradicted by a descriptor.");
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".pcapng":
                PcapNgReader.Read(input, this);
                break;
            case ".json":
                await WiresharkJson.ReadAsync(input, this);
                break;
            case ".txt" or ".hex" when selected is null:
                if (customSink is null)
                    output.WriteLine("Hex without USB metadata: device assignment unchecked.");
                HexDump.Read(input, this);
                break;
            default:
                throw new ArgumentException("Expected .pcapng (USBPcap), .json, or .txt/.hex without --device.");
        }
        onComplete?.Invoke();
        if (customSink is null)
            output.WriteLine($"{_count} reports with 64-byte payload.");
        if (_unidentified > 0)
            output.WriteLine($"{_unidentified} candidates skipped without device assignment. " +
                "Include device enumeration in the capture or use --device BUS:ADDRESS.");
        return _count;
    }

    internal void NewSection()
    {
        _devices.Clear();
        _previous.Clear();
    }

    internal void IdentifyDescriptor(UsbAddress address, ReadOnlySpan<byte> descriptor)
    {
        // USB_DEVICE_DESCRIPTOR: bLength, bDescriptorType, then idVendor/idProduct at 8 and 10.
        if (descriptor.Length == 18 && descriptor[0] == 18 && descriptor[1] == 1)
            Identify(address, BinaryPrimitives.ReadUInt16LittleEndian(descriptor[8..]),
                BinaryPrimitives.ReadUInt16LittleEndian(descriptor[10..]));
    }

    internal void Identify(UsbAddress address, int vendor, int product)
    {
        if (_devices.TryGetValue(address, out var old) && old == (vendor, product))
            return;

        _devices[address] = (vendor, product);
        foreach (var key in _previous.Keys.Where(key => key.Address == address).ToArray())
            _previous.Remove(key);
        if (FalchionDevice.IsTarget(vendor, product) && customSink is null)
            output.WriteLine($"USB {address} = {vendor:X4}:{product:X4}");
    }

    internal void Accept(long number, UsbAddress? address, string pipe, ReadOnlySpan<byte> data,
        bool prefiltered = false)
    {
        if (data.Length is not (StatusQuery.PayloadSize or StatusQuery.ReportSize))
            return;

        if (selected is not null && address != selected)
            return;

        if (address is { } source && _devices.TryGetValue(source, out var ids))
        {
            if (!FalchionDevice.IsTarget(ids.Vendor, ids.Product))
                return;
        }
        else if (!prefiltered && selected is null)
        {
            _unidentified++;
            return;
        }

        byte? id = data.Length == StatusQuery.ReportSize ? data[0] : null;
        byte[] payload = data[^StatusQuery.PayloadSize..].ToArray();
        if (customSink is not null)
        {
            customSink(number, pipe, payload);
            _count++;
            return;
        }
        var key = (address, pipe, id);
        var label = id.HasValue ? $" ID=0x{id:X2}" : "";
        var sourceLabel = address is null ? "" : $"{address} ";
        output.Write($"#{number} {sourceLabel}{pipe}{label}  ");
        if (!_previous.TryGetValue(key, out var last))
            output.WriteLine(BitConverter.ToString(payload));
        else
        {
            var changes = Enumerable.Range(0, payload.Length)
                .Where(i => last[i] != payload[i])
                .Select(i => $"[{i}] {last[i]:X2}->{payload[i]:X2}").ToArray();
            output.WriteLine(changes.Length == 0 ? "identical" : string.Join("  ", changes));
        }

        _previous[key] = payload;
        _count++;
    }
}
