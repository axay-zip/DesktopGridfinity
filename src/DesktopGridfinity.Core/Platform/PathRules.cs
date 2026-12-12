namespace DesktopGridfinity.Core.Platform;

/// <summary>File-system conventions that differ between operating systems.</summary>
public static class PathRules
{
    private static readonly string[] WindowsShortcuts = [".lnk", ".url"];
    private static readonly string[] MacShortcuts = [".lnk", ".url", ".webloc", ".app"];
    private static readonly string[] LinuxShortcuts = [".lnk", ".url", ".desktop"];

    /// <summary>Linux file systems are case-sensitive; Windows and (default) macOS ones are not.</summary>
    public static StringComparison Comparison(HostOs os) =>
        os == HostOs.Linux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <summary>Extensions hidden from display names because the file is a launcher for something else.</summary>
    public static IReadOnlyList<string> ShortcutExtensions(HostOs os) => os switch
    {
        HostOs.Windows => WindowsShortcuts,
        HostOs.MacOS => MacShortcuts,
        _ => LinuxShortcuts
    };

    /// <summary>True for a directory separator on <paramref name="os"/> ('\' counts only on Windows).</summary>
    internal static bool IsSeparator(char c, HostOs os) => c == '/' || (os == HostOs.Windows && c == '\\');

    internal static string TrimTrailingSeparators(string path, HostOs os)
    {
        var end = path.Length;
        while (end > 1 && IsSeparator(path[end - 1], os))
            end--;
        return path[..end];
    }

    /// <summary>The last path segment, using <paramref name="os"/>'s separators (works for any OS's paths on any host).</summary>
    internal static string GetFileName(string path, HostOs os)
    {
        var trimmed = TrimTrailingSeparators(path, os);
        for (var i = trimmed.Length - 1; i >= 0; i--)
            if (IsSeparator(trimmed[i], os))
                return trimmed[(i + 1)..];
        return trimmed;
    }

    /// <summary>The parent directory, or null when there is none.</summary>
    internal static string? GetParent(string path, HostOs os)
    {
        var trimmed = TrimTrailingSeparators(path, os);
        for (var i = trimmed.Length - 1; i >= 0; i--)
        {
            if (!IsSeparator(trimmed[i], os)) continue;
            if (i == 0) return trimmed.Length > 1 ? trimmed[..1] : null; // "/x" → "/", "/" → none
            return trimmed[..i];
        }
        return null;
    }
}
