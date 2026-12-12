using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopGridfinity.Interop;

/// <summary>
/// Extracts independent high-DPI BitmapSource icons (copying pixels before destroying HICON)
/// and resolves/launches files, folders, and system executables cleanly.
/// </summary>
public static class ShellIconService
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static string ResolveTargetPath(string targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return string.Empty;

        var expanded = Environment.ExpandEnvironmentVariables(targetPath.Trim());
        if (File.Exists(expanded) || Directory.Exists(expanded))
            return expanded;

        if (!Path.IsPathRooted(expanded))
        {
            var candidates = new List<string>
            {
                Path.Combine(Environment.SystemDirectory, expanded),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), expanded),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", expanded)
            };

            var pathVar = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrWhiteSpace(pathVar))
            {
                foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                    candidates.Add(Path.Combine(dir.Trim(), expanded));
            }

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return expanded;
    }

    public static ImageSource? GetIcon(string path, bool isFolder, bool jumbo = true)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var resolved = ResolveTargetPath(path);
        var cacheKey = $"{resolved}|{isFolder}|{jumbo}";
        if (Cache.TryGetValue(cacheKey, out var cached))
            return cached;

        var source = ExtractIconInternal(resolved, isFolder, jumbo);
        if (source is not null)
        {
            source.Freeze();
            Cache[cacheKey] = source;
        }
        return source;
    }

    private static readonly StaIconWorker Worker = new();
    private static readonly HashSet<string> ImageFileExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".ico" };

    /// <summary>
    /// Loads an item's icon on the background STA icon worker. A custom icon (image file, or an .exe/.dll to
    /// extract from) wins when its file exists; otherwise the shell icon of the target is used. Results are frozen and cached.
    /// </summary>
    public static Task<ImageSource?> GetIconAsync(DesktopGridfinity.Core.Models.GridfinityItem item, bool jumbo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var custom = item.CustomIconPath;
        if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
        {
            return ImageFileExtensions.Contains(Path.GetExtension(custom))
                ? Worker.Run(() => LoadImageFile(custom), ct)
                : Worker.Run(() => GetIcon(custom, isFolder: false, jumbo), ct);
        }

        return Worker.Run(() => GetIcon(item.TargetPath, item.IsFolder, jumbo), ct);
    }

    private static ImageSource? LoadImageFile(string path)
    {
        var cacheKey = $"image|{path}|{File.GetLastWriteTimeUtc(path).Ticks}";
        if (Cache.TryGetValue(cacheKey, out var cached))
            return cached;

        try
        {
            var decoder = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
            frame.Freeze();
            Cache[cacheKey] = frame;
            return frame;
        }
        catch
        {
            return null;
        }
    }

    public static bool Launch(string targetPath, string? arguments = null)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return false;

        var resolved = ResolveTargetPath(targetPath);

        try
        {
            var workingDir = File.Exists(resolved)
                ? Path.GetDirectoryName(resolved)
                : Directory.Exists(resolved)
                    ? resolved
                    : null;

            var psi = new ProcessStartInfo
            {
                FileName = resolved,
                Arguments = arguments ?? string.Empty,
                WorkingDirectory = workingDir ?? string.Empty,
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{resolved}\"",
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private static ImageSource? ExtractIconInternal(string path, bool isFolder, bool jumbo)
    {
        var shfi = new NativeMethods.SHFILEINFO();
        var exists = File.Exists(path) || Directory.Exists(path);
        var flags = NativeMethods.SHGFI_SYSICONINDEX;
        uint attrs = 0;

        if (!exists)
        {
            flags |= NativeMethods.SHGFI_USEFILEATTRIBUTES;
            attrs = isFolder ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY : NativeMethods.FILE_ATTRIBUTE_NORMAL;
        }

        var result = NativeMethods.SHGetFileInfo(
            path,
            attrs,
            ref shfi,
            (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
            flags);

        if (result != IntPtr.Zero)
        {
            var iidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
            int[] listOrder = jumbo
                ? [NativeMethods.SHIL_JUMBO, NativeMethods.SHIL_EXTRALARGE, NativeMethods.SHIL_LARGE]
                : [NativeMethods.SHIL_EXTRALARGE, NativeMethods.SHIL_LARGE];

            foreach (var listIndex in listOrder)
            {
                if (NativeMethods.SHGetImageList(listIndex, ref iidImageList, out var imageList) == 0 && imageList is not null)
                {
                    if (imageList.GetIcon(shfi.iIcon, 0x00000001 /* ILD_TRANSPARENT */, out var hIcon) == 0 && hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            var bmp = IconHandleToManagedBitmapSource(hIcon);
                            if (bmp is not null)
                                return bmp;
                        }
                        finally
                        {
                            NativeMethods.DestroyIcon(hIcon);
                        }
                    }
                }
            }
        }

        var fallback = FallbackShGetFileInfoIcon(path, isFolder);
        if (fallback is not null)
            return fallback;

        if (File.Exists(path))
        {
            try
            {
                using var assoc = Icon.ExtractAssociatedIcon(path);
                if (assoc is not null)
                    return BitmapToBitmapSource(assoc.ToBitmap());
            }
            catch
            {
            }
        }

        return null;
    }

    private static ImageSource? FallbackShGetFileInfoIcon(string path, bool isFolder)
    {
        var shfi = new NativeMethods.SHFILEINFO();
        var exists = File.Exists(path) || Directory.Exists(path);
        var flags = NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_LARGEICON;
        uint attrs = 0;

        if (!exists)
        {
            flags |= NativeMethods.SHGFI_USEFILEATTRIBUTES;
            attrs = isFolder ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY : NativeMethods.FILE_ATTRIBUTE_NORMAL;
        }

        var res = NativeMethods.SHGetFileInfo(
            path,
            attrs,
            ref shfi,
            (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
            flags);

        if (res == IntPtr.Zero || shfi.hIcon == IntPtr.Zero)
            return null;

        try
        {
            return IconHandleToManagedBitmapSource(shfi.hIcon);
        }
        finally
        {
            NativeMethods.DestroyIcon(shfi.hIcon);
        }
    }

    private static BitmapSource? IconHandleToManagedBitmapSource(IntPtr hIcon)
    {
        try
        {
            using var icon = Icon.FromHandle(hIcon);
            using var bitmap = icon.ToBitmap();
            return BitmapToBitmapSource(bitmap);
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource BitmapToBitmapSource(Bitmap bitmap)
    {
        var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            var source = BitmapSource.Create(
                bitmap.Width,
                bitmap.Height,
                96.0,
                96.0,
                PixelFormats.Bgra32,
                null,
                data.Scan0,
                data.Stride * bitmap.Height,
                data.Stride);
            source.Freeze();
            return source;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
