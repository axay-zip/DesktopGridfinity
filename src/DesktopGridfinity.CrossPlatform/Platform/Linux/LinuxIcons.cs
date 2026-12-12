using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Svg.Skia;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>Theme icons for paths (PNG or SVG), decoded off the UI thread and cached per file and size.</summary>
internal sealed class LinuxIcons
{
    private readonly Lazy<FreedesktopIcons> _theme = new(() =>
    {
        var baseDirs = BaseDirs();
        var theme = ChooseTheme(CurrentThemeName(), t => baseDirs.Any(b => File.Exists(Path.Combine(b, t, "index.theme"))));
        return new FreedesktopIcons(baseDirs, theme, MimeGlobs.Shared.MimeFor);
    });
    private readonly ConcurrentDictionary<(string File, int Size), Bitmap?> _cache = new();

    public Task<Bitmap?> GetAsync(Core.Models.GridfinityItem item, int sizePx, CancellationToken ct) => Task.Run(() =>
    {
        ct.ThrowIfCancellationRequested();
        string? file = null;
        if (!string.IsNullOrWhiteSpace(item.CustomIconPath) && File.Exists(item.CustomIconPath))
            file = item.CustomIconPath;
        else if (!string.IsNullOrWhiteSpace(item.TargetPath))
            file = _theme.Value.ResolveIconFile(_theme.Value.IconNameForPath(item.TargetPath, item.IsFolder), sizePx)
                   ?? _theme.Value.ResolveIconFile(item.IsFolder ? "folder" : "text-x-generic", sizePx);

        return file is null ? null : _cache.GetOrAdd((file, sizePx), key => Decode(key.File, key.Size));
    }, ct);

    private static Bitmap? Decode(string file, int sizePx)
    {
        try
        {
            if (file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                return RenderSvg(file, sizePx);
            using var stream = File.OpenRead(file);
            return Bitmap.DecodeToWidth(stream, sizePx, BitmapInterpolationMode.HighQuality);
        }
        catch (Exception ex)
        {
            CrashLog.Write("LinuxIcons.Decode", ex);
            return null;
        }
    }

    private static Bitmap? RenderSvg(string file, int sizePx)
    {
        using var svg = new SKSvg();
        if (svg.Load(file) is not { } picture) return null;
        var bounds = picture.CullRect;
        if (bounds.Width <= 0 || bounds.Height <= 0) return null;

        using var bitmap = new SKBitmap(sizePx, sizePx, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            var scale = sizePx / Math.Max(bounds.Width, bounds.Height);
            canvas.Translate((sizePx - bounds.Width * scale) / 2, (sizePx - bounds.Height * scale) / 2);
            canvas.Scale(scale);
            canvas.Translate(-bounds.Left, -bounds.Top);
            canvas.DrawPicture(picture);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return new Bitmap(png.AsStream());
    }

    /// <summary>$XDG_DATA_HOME/icons, ~/.icons, each $XDG_DATA_DIRS/icons, then /usr/share/pixmaps.</summary>
    private static IReadOnlyList<string> BaseDirs() =>
    [
        .. XdgDirs.DataDirs().Take(1).Select(d => Path.Combine(d, "icons")),
        Path.Combine(XdgDirs.Home, ".icons"),
        .. XdgDirs.DataDirs().Skip(1).Select(d => Path.Combine(d, "icons")),
        "/usr/share/pixmaps"
    ];

    /// <summary>
    /// The detected theme; with none (no gsettings, no kdeglobals) Adwaita when installed, since hicolor alone has no
    /// folder or file-type icons.
    /// </summary>
    internal static string ChooseTheme(string? detected, Func<string, bool> themeInstalled) =>
        !string.IsNullOrWhiteSpace(detected) && detected != "hicolor" ? detected
        : themeInstalled("Adwaita") ? "Adwaita"
        : "hicolor";

    /// <summary>GNOME/XFCE through gsettings, KDE through kdeglobals; null when neither answers.</summary>
    internal static string? CurrentThemeName()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("gsettings", ["get", "org.gnome.desktop.interface", "icon-theme"])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            });
            if (p is not null && p.WaitForExit(2000) && p.ExitCode == 0)
            {
                var name = p.StandardOutput.ReadToEnd().Trim().Trim('\'');
                if (name.Length > 0 && !IsKde()) return name;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }

        var kdeglobals = Path.Combine(XdgDirs.ConfigHome, "kdeglobals");
        if (File.Exists(kdeglobals))
        {
            var inIcons = false;
            foreach (var raw in File.ReadLines(kdeglobals))
            {
                var line = raw.Trim();
                if (line.StartsWith('[')) { inIcons = line == "[Icons]"; continue; }
                if (inIcons && line.StartsWith("Theme=", StringComparison.Ordinal) && line.Length > 6) return line[6..];
            }

            if (IsKde()) return "breeze";
        }

        return null;
    }

    private static bool IsKde() =>
        (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase);
}
