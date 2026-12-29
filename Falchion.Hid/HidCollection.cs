using Falchion.Protocol;
using HidSharp;

namespace Falchion.Hid;

public sealed record HidCollection(
    int VendorId, int ProductId, string DevicePath, IReadOnlyList<uint> Usages,
    int InputLength, int OutputLength, int FeatureLength, bool Unnumbered, string? Error = null)
{
    public bool IsStatusInterface =>
        Error is null && FalchionDevice.IsTarget(VendorId, ProductId) &&
        DevicePath.Split('#', 3).ElementAtOrDefault(1)?.Split('&')
            .Contains("mi_01", StringComparer.OrdinalIgnoreCase) == true &&
        Usages.Count == 1 && (Usages[0] >> 16) == FalchionDevice.VendorPage &&
        Unnumbered && InputLength == StatusQuery.ReportSize && OutputLength == StatusQuery.ReportSize;

    internal static HidCollection Inspect(HidDevice device)
    {
        int input = 0, output = 0, feature = 0;
        try
        {
            input = device.GetMaxInputReportLength();
            output = device.GetMaxOutputReportLength();
            feature = device.GetMaxFeatureReportLength();
            var descriptor = device.GetReportDescriptor();
            var usages = descriptor.DeviceItems.SelectMany(item => item.Usages.GetAllValues()).ToArray();
            return new(device.VendorID, device.ProductID, device.DevicePath,
                usages, input, output, feature, !descriptor.ReportsUseID);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or
                                  NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return new(device.VendorID, device.ProductID, device.DevicePath,
                [], input, output, feature, false, e.Message);
        }
    }
}
