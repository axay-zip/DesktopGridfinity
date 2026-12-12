using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.Core.Services;

public static class DesktopPaths
{
    /// <summary>True when <paramref name="path"/> sits directly in one of <paramref name="desktopDirs"/>.</summary>
    public static bool IsOnDesktop(string path, IReadOnlyList<string> desktopDirs, HostOs os)
    {
        ArgumentNullException.ThrowIfNull(desktopDirs);
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var parent = PathRules.GetParent(path, os);
        if (string.IsNullOrEmpty(parent))
            return false;

        var comparison = PathRules.Comparison(os);
        foreach (var dir in desktopDirs)
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            if (string.Equals(parent, PathRules.TrimTrailingSeparators(dir, os), comparison))
                return true;
        }
        return false;
    }
}
