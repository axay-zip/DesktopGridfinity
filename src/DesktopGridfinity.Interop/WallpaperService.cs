using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopGridfinity.Interop;

public static class WallpaperService
{
    private const uint SPI_GETDESKWALLPAPER = 0x0073;
    private const int MaxPath = 260;

    /// <summary>
    /// The path of an image file showing the current desktop wallpaper, or null when the background is a
    /// solid colour. Windows often reports the original picture even after that file was moved or deleted,
    /// so its own cached copy (TranscodedWallpaper, then CachedFiles) is used as a fallback.
    /// </summary>
    public static string? TryGetWallpaperPath()
    {
        var reported = TryGetReportedPath();
        if (reported is not null && File.Exists(reported))
            return reported;

        // An empty reported path means "no picture" (solid colour background).
        if (string.IsNullOrWhiteSpace(reported))
            return null;

        try
        {
            var themes = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Windows", "Themes");

            var transcoded = Path.Combine(themes, "TranscodedWallpaper");
            if (File.Exists(transcoded))
                return transcoded;

            var cached = Path.Combine(themes, "CachedFiles");
            if (Directory.Exists(cached))
            {
                return new DirectoryInfo(cached).GetFiles()
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Select(f => f.FullName)
                    .FirstOrDefault();
            }
        }
        catch
        {
            // Fall through: no readable copy.
        }

        return null;
    }

    private static string? TryGetReportedPath()
    {
        try
        {
            var buffer = new StringBuilder(MaxPath * 4);
            return SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0)
                ? buffer.ToString()
                : null;
        }
        catch
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);
}
