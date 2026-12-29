using System.Globalization;
using System.Text.Json;
using Falchion.Protocol;

namespace Falchion.ProtocolProbe;

internal static class WiresharkJson
{
    private static readonly string[] PayloadFields =
    [
        "usbhid.data.vendor", "usbhid.data", "usbhid.data.unknown", "usb.capdata",
        "usb.data_fragment", "usb.control.Response", "data.data"
    ];

    public static async Task ReadAsync(Stream stream, CaptureAnalyzer analyzer)
    {
        long packet = 0;
        await foreach (var item in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream))
        {
            packet++;
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            Collect(item, fields);
            var vendor = Number("usb.idVendor");
            var product = Number("usb.idProduct");
            var bus = Number("usb.bus_id");
            var device = Number("usb.device_address");
            UsbAddress? address = bus is >= 0 and <= ushort.MaxValue && device is >= 0 and <= ushort.MaxValue
                ? new((ushort)bus, (ushort)device) : null;

            if (address is { } source && vendor.HasValue && product.HasValue)
                analyzer.Identify(source, vendor.Value, product.Value);

            if ((vendor.HasValue && vendor != FalchionDevice.VendorId) ||
                (product.HasValue && product is not (FalchionDevice.Wired or FalchionDevice.Wireless)))
                continue;

            int? transfer = Number("usb.transfer_type");
            if (transfer is not (null or 1 or 2))
                continue;
            var endpoint = Number("usb.endpoint_address");
            // TShark can export the raw descriptor when the matching setup packet is absent.
            if (address is { } deviceAddress && vendor is null && product is null &&
                transfer == 2 && endpoint == 0x80 && Number("usb.control_stage") is 1 or 3 &&
                Number("usb.usbd_status") == 0 && Number("usb.data_len") == 18 &&
                fields.TryGetValue("usb.control.Response", out var response) &&
                response.Length == 53)
            {
                var bytes = response.Split(':');
                if (bytes.Length == 18 && bytes.All(b => b.Length == 2 && b.All(char.IsAsciiHexDigit)))
                    analyzer.IdentifyDescriptor(deviceAddress, Convert.FromHexString(string.Concat(bytes)));
                continue;
            }
            var pipe = transfer switch { 1 => "INT", 2 => "CTRL", _ => "HID" };
            if (endpoint.HasValue)
                pipe += $" 0x{endpoint:X2}";
            foreach (var field in PayloadFields)
            {
                if (!fields.TryGetValue(field, out var value) || HexDump.TryParseReport(value) is not { } data)
                    continue;
                if (field == "data.data" && transfer is null)
                    continue;

                analyzer.Accept(Number("frame.number") ?? packet, address, pipe, data,
                    prefiltered: vendor.HasValue && product.HasValue);
                break;
            }

            int? Number(string name)
            {
                if (!fields.TryGetValue(name, out var text))
                    return null;
                if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    text = text[2..];
                else if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var dec))
                    return dec;
                return int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)
                    ? hex : null;
            }
        }
    }

    private static void Collect(JsonElement value, Dictionary<string, string> fields, string name = "")
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                    Collect(property.Value, fields, property.Name);
                break;
            case JsonValueKind.Array:
                foreach (var child in value.EnumerateArray())
                    Collect(child, fields, name);
                break;
            case JsonValueKind.String or JsonValueKind.Number:
                if (name.StartsWith("usb", StringComparison.Ordinal) || name is "data.data" or "frame.number")
                    fields.TryAdd(name, value.ToString());
                break;
        }
    }
}
