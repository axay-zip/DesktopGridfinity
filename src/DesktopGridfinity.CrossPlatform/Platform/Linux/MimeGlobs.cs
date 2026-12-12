namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>File-name → MIME type from the shared-mime-info globs2 files (extension and literal-name globs).</summary>
public sealed class MimeGlobs
{
    private readonly List<(int Weight, string Mime, string Glob, bool CaseSensitive)> _globs;

    private MimeGlobs(List<(int, string, string, bool)> globs) => _globs = globs;

    public static MimeGlobs Parse(string contents)
    {
        var list = new List<(int Weight, string Mime, string Glob, bool CaseSensitive)>();
        foreach (var raw in contents.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split(':');
            if (parts.Length < 3 || !int.TryParse(parts[0], out var weight)) continue;
            var cs = parts.Length > 3 && parts[3].Split(',').Contains("cs");
            list.Add((weight, parts[1], parts[2], cs));
        }

        // Highest weight first; among equals the longest glob (".tar.gz" before ".gz").
        list.Sort((a, b) => a.Weight != b.Weight ? b.Weight.CompareTo(a.Weight) : b.Glob.Length.CompareTo(a.Glob.Length));
        return new MimeGlobs(list);
    }

    private static readonly Lazy<MimeGlobs> System = new(LoadSystem);

    /// <summary>All globs2 files under $XDG_DATA_HOME and $XDG_DATA_DIRS, parsed once.</summary>
    public static MimeGlobs Shared => System.Value;

    private static MimeGlobs LoadSystem()
    {
        var text = string.Join('\n', XdgDirs.DataDirs()
            .Select(d => Path.Combine(d, "mime", "globs2"))
            .Where(File.Exists)
            .Select(p => { try { return File.ReadAllText(p); } catch (IOException) { return string.Empty; } }));
        return Parse(text);
    }

    public string? MimeFor(string path)
    {
        var name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(name)) return null;

        foreach (var (_, mime, glob, cs) in _globs)
        {
            var comparison = cs ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (glob.StartsWith("*.", StringComparison.Ordinal) && glob.IndexOfAny(['*', '?', '['], 1) < 0)
            {
                if (name.EndsWith(glob[1..], comparison) && name.Length > glob.Length - 1) return mime;
            }
            else if (glob.IndexOfAny(['*', '?', '[']) < 0 && name.Equals(glob, comparison))
            {
                return mime;
            }
        }

        return null;
    }
}

internal static class XdgDirs
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string? Rooted(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } v && Path.IsPathRooted(v) ? v : null;

    public static string DataHome => Rooted("XDG_DATA_HOME") ?? Path.Combine(Home, ".local", "share");

    public static string ConfigHome => Rooted("XDG_CONFIG_HOME") ?? Path.Combine(Home, ".config");

    /// <summary>$XDG_DATA_HOME first, then each of $XDG_DATA_DIRS (default /usr/local/share:/usr/share).</summary>
    public static IReadOnlyList<string> DataDirs()
    {
        var dirs = (Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } v ? v : "/usr/local/share:/usr/share")
            .Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathRooted);
        return [DataHome, .. dirs];
    }
}
