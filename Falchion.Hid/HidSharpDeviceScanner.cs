using Falchion.Protocol;
using HidSharp;

namespace Falchion.Hid;

/// <summary>
/// Read-only discovery helper that inspects all connected ASUS ROG Falchion HID collections
/// (0B05:193C wired and 0B05:193E wireless) without opening output streams or sending commands.
/// </summary>
public static class HidSharpDeviceScanner
{
    public static IReadOnlyList<HidCollection> ScanFalchionDevices()
    {
        try
        {
            return DeviceList.Local.GetHidDevices(FalchionDevice.VendorId)
                .Where(d => FalchionDevice.IsTarget(d.VendorID, d.ProductID))
                .Select(HidCollection.Inspect)
                .OrderBy(c => c.ProductId)
                .ThenByDescending(c => c.IsStatusInterface)
                .ThenBy(c => c.DevicePath, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            return [];
        }
    }
}
