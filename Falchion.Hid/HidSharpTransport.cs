using Falchion.Protocol;
using HidSharp;

namespace Falchion.Hid;

public sealed class HidSharpTransport(int? productId = null) : IHidTransport
{
    private readonly object _gate = new();

    public HidCollection? LastDevice { get; private set; }
    public int? ProductId => LastDevice?.ProductId;

    private static IEnumerable<HidDevice> Devices() =>
        DeviceList.Local.GetHidDevices(FalchionDevice.VendorId)
            .Where(d => FalchionDevice.IsTarget(d.VendorID, d.ProductID));

    public static IEnumerable<HidCollection> ListDevices() => Devices().Select(HidCollection.Inspect);

    public byte[] Query(StatusQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        lock (_gate)
        {
            // A short-lived handle avoids stale paths after sleep or a cable/RF switch.
            LastDevice = null;
            var candidates = Devices()
                .Where(d => productId is null || d.ProductID == productId)
                .Select(d => (Device: d, Info: HidCollection.Inspect(d)))
                .Where(pair => pair.Info.IsStatusInterface).Take(2).ToArray();

            if (candidates.Length != 1)
                throw new IOException(candidates.Length == 0
                    ? "No matching Falchion collection (MI_01, FF00, 65/65). See --list-devices."
                    : "Multiple matching devices found. Specify --pid 193C or --pid 193E, or disconnect one.");

            var (device, info) = candidates[0];
            using var stream = device.Open();
            stream.WriteTimeout = 500;
            stream.ReadTimeout = 1000;
            LastDevice = info;

            stream.Write(query.CreateReport());
            var response = new byte[StatusQuery.ReportSize];
            var count = stream.Read(response);
            return response[..count];
        }
    }
}
