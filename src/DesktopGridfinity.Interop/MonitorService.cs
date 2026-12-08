using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Enumerates connected monitors using physical working-area pixels (avoiding mixed-DPI overlap)
/// paired with PerMonitorV2 DPI scale factors and stable PnP device-ID hashes.
/// </summary>
public static class MonitorService
{
    public static IReadOnlyList<MonitorDescriptor> GetMonitors()
    {
        var results = new List<MonitorDescriptor>();

        NativeMethods.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
            {
                var info = new NativeMethods.MONITORINFOEX
                {
                    cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>()
                };

                if (!NativeMethods.GetMonitorInfo(hMonitor, ref info))
                    return true;

                uint dpiX = 96;
                if (NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out var x, out _) == 0 && x > 0)
                    dpiX = x;

                var dpiScale = dpiX / 96.0;
                // Store physical working-area pixels so mixed-DPI monitors never overlap
                var work = new ScreenRect(
                    info.rcWork.Left,
                    info.rcWork.Top,
                    info.rcWork.Right - info.rcWork.Left,
                    info.rcWork.Bottom - info.rcWork.Top);

                var deviceIdHash = ComputeMonitorIdentityHash(info.szDevice);
                var isPrimary = (info.dwFlags & 1) != 0;

                results.Add(new MonitorDescriptor(info.szDevice, deviceIdHash, work, dpiScale, isPrimary));
                return true;
            },
            IntPtr.Zero);

        return results;
    }

    private static string ComputeMonitorIdentityHash(string deviceName)
    {
        var dd = new NativeMethods.DISPLAY_DEVICE { cb = Marshal.SizeOf<NativeMethods.DISPLAY_DEVICE>() };
        var rawId = deviceName;

        if (NativeMethods.EnumDisplayDevices(deviceName, 0, ref dd, 0) && !string.IsNullOrWhiteSpace(dd.DeviceID))
            rawId = dd.DeviceID;

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawId));
        return Convert.ToHexString(hashBytes)[..12];
    }
}
