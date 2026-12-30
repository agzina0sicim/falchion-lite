using System.Text;
using System.Text.Json;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.ProtocolProbe;

internal static class Program
{
    private const string Usage = """
        Falchion.ProtocolProbe (.NET 8)
          --list-devices
          --battery [--pid 193C|193E | --mock]
          --firmware [--pid 193C|193E]
          --analyze-pcap <file.pcapng|.json|.hex|.txt> [--device BUS:ADDRESS]
          --summarize-remaps <file.pcapng|.json|.hex|.txt> [--device BUS:ADDRESS]
          --inspect-rgb <file.pcapng|.json|.hex|.txt> [--device BUS:ADDRESS]

        --battery and --firmware send a single fixed status query (Output/IN).
        No configuration or write commands. --mock and analysis run offline.
        --inspect-rgb shows offline hypotheses ONLY (not verified protocol).
        Use --device only with decimal bus number and address confirmed in Wireshark.
        """;

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            switch (args)
            {
                case [] or ["--help"] or ["-h"]:
                    Console.WriteLine(Usage);
                    return 0;
                case ["--list-devices"]:
                    return ListDevices();
                case ["--battery", "--mock"]:
                    Console.WriteLine("SIMULATION | synthetic response, no device access");
                    return ShowStatus(new MockHidTransport(SimulatedBattery()), StatusQuery.Battery);
                case ["--battery" or "--firmware"]:
                case ["--battery" or "--firmware", "--pid", "193C" or "193E" or "193c" or "193e"]:
                    int? pid = args.Length == 3 ? Convert.ToInt32(args[2], 16) : null;
                    return ShowStatus(new HidSharpTransport(pid),
                        args[0] == "--battery" ? StatusQuery.Battery : StatusQuery.Firmware);
                case ["--analyze-pcap", _]:
                case ["--analyze-pcap", _, "--device", _]:
                    UsbAddress? address = args.Length == 4 ? UsbAddress.Parse(args[3]) : null;
                    return await new CaptureAnalyzer(Console.Out, address).AnalyzeAsync(args[1]) > 0 ? 0 : 3;
                case ["--summarize-remaps", _]:
                case ["--summarize-remaps", _, "--device", _]:
                    UsbAddress? remapAddr = args.Length == 4 ? UsbAddress.Parse(args[3]) : null;
                    var remapSink = new RemapSummarySink();
                    await new CaptureAnalyzer(
                        Console.Out,
                        remapAddr,
                        (num, pipe, payload) => remapSink.Accept(num, pipe, payload),
                        () => remapSink.WriteReport(Console.Out)).AnalyzeAsync(args[1]);
                    return remapSink.Count > 0 ? 0 : 3;
                case ["--inspect-rgb", _]:
                case ["--inspect-rgb", _, "--device", _]:
                    UsbAddress? rgbAddr = args.Length == 4 ? UsbAddress.Parse(args[3]) : null;
                    var rgbSink = new RgbHypothesisSink();
                    await new CaptureAnalyzer(
                        Console.Out,
                        rgbAddr,
                        (num, pipe, payload) => rgbSink.Accept(num, pipe, payload),
                        () => rgbSink.WriteReport(Console.Out)).AnalyzeAsync(args[1]);
                    return rgbSink.Count > 0 ? 0 : 3;
                default:
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or TimeoutException
            or UnauthorizedAccessException or ArgumentException or JsonException or NotSupportedException
            or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
        }
    }

    private static int ListDevices()
    {
        int count = 0;
        foreach (var device in HidSharpTransport.ListDevices().OrderBy(d => d.DevicePath))
        {
            count++;
            var usages = device.Usages.Select(u => $"0x{u >> 16:X4}:0x{u & 0xFFFF:X4}");
            Console.WriteLine($"{device.VendorId:X4}:{device.ProductId:X4}  " +
                $"UsagePage:Usage={string.Join(", ", usages)}  " +
                $"IN={device.InputLength} OUT={device.OutputLength} FEATURE={device.FeatureLength}" +
                (device.IsStatusInterface ? "  [Status]" : ""));
            Console.WriteLine($"  {device.DevicePath}");
            if (device.Error is not null)
                Console.WriteLine($"  Descriptor error: {device.Error}");
        }

        Console.WriteLine($"{count} Falchion HID collections found.");
        return count == 0 ? 3 : 0;
    }

    internal static int ShowStatus(IHidTransport transport, StatusQuery query, TextWriter? output = null)
    {
        output ??= Console.Out;
        var raw = transport.Query(query);
        var productId = transport.ProductId;
        if (productId.HasValue)
            output.WriteLine($"{FalchionDevice.VendorId:X4}:{productId:X4}  MI_01  UsagePage=FF00");

        output.WriteLine($"OUT ({StatusQuery.ReportSize}) {BitConverter.ToString(query.CreateReport())}");
        output.WriteLine($"IN  ({raw.Length}) {BitConverter.ToString(raw)}");
        if (query == StatusQuery.Battery)
        {
            var status = BatteryStatus.ParseInfo(raw);
            var charging = status.IsCharging switch
            {
                true => "charging",
                false => "not charging",
                null => "unknown"
            };
            output.WriteLine($"Battery [11] = {status.Percent}% | Gauge [6] = {status.Gauge}/10 | " +
                $"ChargeFlag [9] = 0x{status.ChargeFlag:X2} ({charging})");
            if (productId == FalchionDevice.Wired)
            {
                output.WriteLine($"Sleep [7] = 0x{status.SleepTimerRaw:X2}");
                output.WriteLine($"Power Save [8] = 0x{status.PowerSaveActionRaw:X2}");
                output.WriteLine($"Battery Warning [10] = 0x{status.BatteryWarningRaw:X2}");
            }
        }
        else
        {
            if (productId is null)
                throw new InvalidOperationException("Product ID is required to parse firmware version.");
            var firmware = FirmwareStatus.ParseInfo(raw, productId.Value);
            if (firmware.Version is null)
            {
                output.WriteLine("Wireless connection: version fields for keyboard and receiver are not yet verified.");
                return 0;
            }

            output.WriteLine($"Keyboard version [7,6,5] = {firmware.Version}");
        }
        return 0;
    }

    private static byte[] SimulatedBattery()
    {
        var sample = StatusQuery.Battery.CreateReport();
        sample[6] = 8;
        sample[9] = 1;
        sample[11] = 77;
        return sample;
    }
}
