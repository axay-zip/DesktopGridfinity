using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopGridfinity.Interop;

public static class WallpaperService
{
    private const uint SPI_GETDESKWALLPAPER = 0x0073;
    private const int MaxPath = 260;

    /// <summary>
    /// The current desktop wallpaper image path, or null when the background is a solid colour,
    /// a slideshow item that no longer exists, or the call fails.
    /// </summary>
    public static string? TryGetWallpaperPath()
    {
        try
        {
            var buffer = new StringBuilder(MaxPath * 4);
            if (!SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0))
                return null;

            var path = buffer.ToString();
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? path : null;
        }
        catch
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);
}
