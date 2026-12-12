using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>
/// A small freedesktop icon-theme lookup: the user's theme (and the themes it inherits), then hicolor, then flat
/// pixmap folders. Each theme folder is indexed once.
/// </summary>
public sealed partial class FreedesktopIcons
{
    private const int Scalable = int.MaxValue;

    private readonly IReadOnlyList<string> _baseDirs;
    private readonly IReadOnlyList<string> _themes;
    private readonly Func<string, string?> _mimeForPath;
    private readonly ConcurrentDictionary<string, Dictionary<string, List<(int Size, string Path)>>> _index = new();

    public FreedesktopIcons(IReadOnlyList<string> iconBaseDirs, string themeName, Func<string, string?> mimeForPath)
    {
        _baseDirs = iconBaseDirs ?? throw new ArgumentNullException(nameof(iconBaseDirs));
        _mimeForPath = mimeForPath ?? throw new ArgumentNullException(nameof(mimeForPath));
        _themes = ThemeChain(string.IsNullOrWhiteSpace(themeName) ? "hicolor" : themeName);
    }

    /// <summary>An icon file for a name (or an absolute path, returned as is): nearest size ≥ requested, else the largest; PNG before SVG.</summary>
    public string? ResolveIconFile(string iconNameOrPath, int sizePx)
    {
        if (string.IsNullOrWhiteSpace(iconNameOrPath)) return null;
        if (Path.IsPathRooted(iconNameOrPath)) return File.Exists(iconNameOrPath) ? iconNameOrPath : null;

        foreach (var theme in _themes)
        {
            var candidates = _baseDirs
                .SelectMany(b => Index(Path.Combine(b, theme)).GetValueOrDefault(iconNameOrPath) ?? [])
                .ToList();
            if (candidates.Count == 0) continue;

            static int Rank(string p) => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            var larger = candidates.Where(c => c.Size >= sizePx).OrderBy(c => c.Size).ThenBy(c => Rank(c.Path)).ToList();
            return larger.Count > 0
                ? larger[0].Path
                : candidates.OrderByDescending(c => c.Size).ThenBy(c => Rank(c.Path)).First().Path;
        }

        foreach (var dir in _baseDirs)
        foreach (var ext in new[] { ".png", ".svg" })
        {
            var flat = Path.Combine(dir, iconNameOrPath + ext);
            if (File.Exists(flat)) return flat;
        }

        return null;
    }

    /// <summary>The icon name for a file or folder: "folder", a launcher's Icon=, or a MIME icon with generic fallbacks.</summary>
    public string IconNameForPath(string path, bool isFolder)
    {
        if (isFolder) return "folder";

        if (path.EndsWith(".desktop", StringComparison.Ordinal) && DesktopEntry.TryLoad(path)?.Icon is { Length: > 0 } icon)
            return icon;

        if (_mimeForPath(path) is { Length: > 0 } mime)
        {
            var specific = mime.Replace('/', '-');
            if (ResolveIconFile(specific, 48) is not null) return specific;
            var generic = mime.Split('/')[0] + "-x-generic";
            if (ResolveIconFile(generic, 48) is not null) return generic;
        }

        return "text-x-generic";
    }

    private Dictionary<string, List<(int Size, string Path)>> Index(string themeDir) => _index.GetOrAdd(themeDir, dir =>
    {
        var result = new Dictionary<string, List<(int, string)>>(StringComparer.Ordinal);
        if (!Directory.Exists(dir)) return result;
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*.*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true }))
            {
                var ext = Path.GetExtension(file);
                if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".svg", StringComparison.OrdinalIgnoreCase))
                    continue;
                var size = SizeOf(Path.GetRelativePath(dir, file));
                var name = Path.GetFileNameWithoutExtension(file);
                if (!result.TryGetValue(name, out var list)) result[name] = list = [];
                list.Add((size, file));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        return result;
    });

    /// <summary>"48x48/apps", "apps/48", "48x48@2/apps" (→ 96) or "scalable/apps" (→ any size).</summary>
    private static int SizeOf(string relativePath)
    {
        foreach (var segment in relativePath.Split('/', '\\'))
        {
            if (segment == "scalable") return Scalable;
            var m = SizeSegment().Match(segment);
            if (m.Success)
                return int.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 1);
        }

        return 0;
    }

    [GeneratedRegex(@"^(\d+)(?:x\d+)?(?:@(\d+))?$")]
    private static partial Regex SizeSegment();

    /// <summary>The theme, then the themes its index.theme Inherits= (depth-first), then hicolor.</summary>
    private List<string> ThemeChain(string theme)
    {
        var chain = new List<string>();
        void Add(string t, int depth)
        {
            if (depth > 6 || chain.Contains(t) || t == "hicolor") return;
            chain.Add(t);
            foreach (var parent in Inherits(t)) Add(parent, depth + 1);
        }

        Add(theme, 0);
        chain.Add("hicolor");
        return chain;
    }

    private IEnumerable<string> Inherits(string theme)
    {
        foreach (var dir in _baseDirs)
        {
            var index = Path.Combine(dir, theme, "index.theme");
            if (!File.Exists(index)) continue;
            string text;
            try { text = File.ReadAllText(index); } catch (IOException) { continue; }
            var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("Inherits=", StringComparison.Ordinal));
            return line is null ? [] : line["Inherits=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return [];
    }
}
