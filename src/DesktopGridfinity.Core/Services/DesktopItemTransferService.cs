using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.Core.Services;

/// <summary>
/// Handles testable file/shortcut Move, Copy, and Restore operations for Gridfinity items.
/// </summary>
public static class DesktopItemTransferService
{
    public static string GetItemsStorageDirectory(string gridfinityId, string? appDataOverride = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(appDataOverride)
            ? AppPaths.DataRoot
            : appDataOverride;

        return Path.Combine(baseDir, "Items", gridfinityId);
    }

    public static string GetUniqueDestinationPath(string directory, string fileName)
    {
        var candidate = Path.Combine(directory, fileName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
            return candidate;

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (var n = 2; n < 1000; n++)
        {
            var next = Path.Combine(directory, $"{stem} ({n}){ext}");
            if (!File.Exists(next) && !Directory.Exists(next))
                return next;
        }
        return Path.Combine(directory, $"{stem}_{Guid.NewGuid():N}{ext}");
    }

    public static string FormatDisplayName(string path) => FormatDisplayName(path, HostOsInfo.Current);

    /// <summary>The file name, without the extension when it is a shortcut/launcher type on <paramref name="os"/>.</summary>
    public static string FormatDisplayName(string path, HostOs os)
    {
        var name = PathRules.GetFileName(path, os);
        foreach (var ext in PathRules.ShortcutExtensions(os))
        {
            if (name.Length > ext.Length && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return name[..^ext.Length];
        }
        return name;
    }

    public static bool TryMoveEntry(string source, string destination, bool isFolder) =>
        TryMoveEntry(source, destination, isFolder, Directory.Move);

    /// <summary>
    /// Moves a file or folder. A folder that <see cref="Directory.Move"/> cannot move because the destination is on
    /// another device or volume is copied and then deleted. Any other failure (a locked or open file, missing
    /// permission) leaves everything where it was and returns false. If the copy fails, the partial copy is
    /// removed; if deleting the source fails partway, the deleted files are put back and the copy is removed, so a
    /// folder is never left split between two places.
    /// </summary>
    internal static bool TryMoveEntry(
        string source,
        string destination,
        bool isFolder,
        Action<string, string> directoryMove,
        Action<string, string>? copyFile = null,
        Action<string>? deleteDirectory = null)
    {
        try
        {
            var destDir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(destDir))
                Directory.CreateDirectory(destDir);

            if (!isFolder)
            {
                File.Move(source, destination); // already copies across volumes
                return true;
            }

            if (IsInside(destination, source, HostOsInfo.Current))
                return false;

            try
            {
                directoryMove(source, destination);
                return true;
            }
            catch (IOException ex) when (IsCrossDeviceFailure(ex, source, destination, HostOsInfo.Current)
                                         && Directory.Exists(source) && !Directory.Exists(destination))
            {
                return CopyThenDelete(source, destination,
                    copyFile ?? ((from, to) => File.Copy(from, to)),
                    deleteDirectory ?? (dir => Directory.Delete(dir, recursive: true)));
            }
        }
        catch
        {
            return false;
        }
    }

    private const int EXDEV = 18;                                          // same value on Linux and macOS
    private const int ERROR_NOT_SAME_DEVICE = unchecked((int)0x80070011);

    /// <summary>
    /// True only when <paramref name="ex"/> means "source and destination are on different devices": EXDEV on
    /// Linux and macOS; on Windows ERROR_NOT_SAME_DEVICE, or any failure between different drive roots (.NET
    /// refuses those before trying).
    /// </summary>
    internal static bool IsCrossDeviceFailure(IOException ex, string source, string destination, HostOs os)
    {
        if (os != HostOs.Windows)
            return ex.HResult == EXDEV;

        return ex.HResult == ERROR_NOT_SAME_DEVICE
            || !string.Equals(WindowsRoot(source), WindowsRoot(destination), StringComparison.OrdinalIgnoreCase);
    }

    private static string WindowsRoot(string path)
    {
        if (path.Length >= 2 && path[1] == ':')
            return path[..2];
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            var parts = path.TrimStart('\\').Split('\\');
            return parts.Length >= 2 ? $@"\\{parts[0]}\{parts[1]}" : path;
        }
        return string.Empty;
    }

    private static bool IsInside(string candidate, string folder, HostOs os)
    {
        var sep = Path.DirectorySeparatorChar;
        var c = Path.GetFullPath(candidate).TrimEnd(sep, Path.AltDirectorySeparatorChar) + sep;
        var f = Path.GetFullPath(folder).TrimEnd(sep, Path.AltDirectorySeparatorChar) + sep;
        return c.StartsWith(f, PathRules.Comparison(os));
    }

    private static bool CopyThenDelete(string source, string destination, Action<string, string> copyFile,
        Action<string> deleteDirectory)
    {
        try
        {
            CopyDirectory(source, destination, copyFile);
        }
        catch
        {
            try { if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true); }
            catch { /* best effort: the source is still intact */ }
            return false;
        }

        try
        {
            deleteDirectory(source);
            return true;
        }
        catch
        {
            // Something in the source is locked. Put back what was already deleted so the folder stays whole in
            // its original place, then drop the copy.
            try
            {
                PutBackMissing(destination, source);
            }
            catch
            {
                return true; // the copy is the only complete version: keep it and point at it
            }
            try { Directory.Delete(destination, recursive: true); }
            catch { /* best effort: the source is whole again */ }
            return false;
        }
    }

    private static void PutBackMissing(string copy, string original)
    {
        Directory.CreateDirectory(original);
        foreach (var file in Directory.EnumerateFiles(copy))
        {
            var target = Path.Combine(original, Path.GetFileName(file));
            if (!File.Exists(target))
                File.Copy(file, target);
        }
        foreach (var dir in Directory.EnumerateDirectories(copy))
            PutBackMissing(dir, Path.Combine(original, Path.GetFileName(dir)));
    }

    private static void CopyDirectory(string source, string destination, Action<string, string> copyFile)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            copyFile(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var dir in Directory.EnumerateDirectories(source))
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)), copyFile);
    }

    public static GridfinityItem? ImportEntry(
        string sourcePath,
        bool isFolder,
        bool isFromDesktop,
        bool moveFromDesktop,
        string storageDir)
    {
        var finalPath = sourcePath;
        string? originalDesktopPath = null;

        if (isFromDesktop)
        {
            if (moveFromDesktop)
            {
                Directory.CreateDirectory(storageDir);
                var name = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var destPath = GetUniqueDestinationPath(storageDir, name);
                if (TryMoveEntry(sourcePath, destPath, isFolder))
                {
                    originalDesktopPath = sourcePath;
                    finalPath = destPath;
                }
            }
            else
            {
                var ext = Path.GetExtension(sourcePath);
                if (!isFolder &&
                    (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".url", StringComparison.OrdinalIgnoreCase)))
                {
                    Directory.CreateDirectory(storageDir);
                    var destPath = GetUniqueDestinationPath(storageDir, Path.GetFileName(sourcePath));
                    File.Copy(sourcePath, destPath, overwrite: false);
                    finalPath = destPath;
                }
            }
        }

        return new GridfinityItem
        {
            Name = FormatDisplayName(finalPath),
            TargetPath = finalPath,
            IsFolder = isFolder,
            OriginalDesktopPath = originalDesktopPath
        };
    }

    public static bool TryRestoreToDesktop(GridfinityItem item)
    {
        if (string.IsNullOrWhiteSpace(item.OriginalDesktopPath))
            return false;

        var parent = Path.GetDirectoryName(item.OriginalDesktopPath);
        if (string.IsNullOrWhiteSpace(parent))
            return false;

        var fileName = Path.GetFileName(item.OriginalDesktopPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var dest = GetUniqueDestinationPath(parent, fileName);
        return TryMoveEntry(item.TargetPath, dest, item.IsFolder);
    }

    public static IReadOnlyList<GridfinityItem> GetMovedDesktopItems(GridfinityConfig gridfinity)
    {
        return gridfinity.Tabs
            .SelectMany(t => t.Items)
            .Where(i => !string.IsNullOrWhiteSpace(i.OriginalDesktopPath))
            .ToList();
    }

    public static IReadOnlyList<GridfinityItem> GetMovedDesktopItems(GridfinityTab tab)
    {
        return tab.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.OriginalDesktopPath))
            .ToList();
    }
}
