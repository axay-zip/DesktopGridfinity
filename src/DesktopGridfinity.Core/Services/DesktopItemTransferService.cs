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
    /// Moves a file or folder. Folders that cannot be moved directly (for example across mounts, where
    /// <see cref="Directory.Move"/> throws) are copied and then deleted; if the copy fails the partial copy is
    /// removed and the source is left untouched.
    /// </summary>
    internal static bool TryMoveEntry(
        string source,
        string destination,
        bool isFolder,
        Action<string, string> directoryMove,
        Action<string, string>? copyFile = null)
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

            try
            {
                directoryMove(source, destination);
                return true;
            }
            catch (IOException) when (Directory.Exists(source) && !Directory.Exists(destination))
            {
                return CopyThenDelete(source, destination, copyFile ?? ((from, to) => File.Copy(from, to)));
            }
        }
        catch
        {
            return false;
        }
    }

    private static bool CopyThenDelete(string source, string destination, Action<string, string> copyFile)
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
            Directory.Delete(source, recursive: true);
        }
        catch
        {
            // Everything is safely at the destination; a leftover source is better than lost data.
        }
        return true;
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
