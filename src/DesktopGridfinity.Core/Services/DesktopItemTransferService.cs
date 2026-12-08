using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Services;

/// <summary>
/// Handles testable file/shortcut Move, Copy, and Restore operations for Gridfinity items.
/// </summary>
public static class DesktopItemTransferService
{
    public static string GetItemsStorageDirectory(string gridfinityId, string? appDataOverride = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(appDataOverride)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopGridfinity")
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

    public static string FormatDisplayName(string path)
    {
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetFileNameWithoutExtension(name);
        }
        return name;
    }

    public static bool TryMoveEntry(string source, string destination, bool isFolder)
    {
        try
        {
            var destDir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(destDir))
                Directory.CreateDirectory(destDir);

            if (isFolder)
                Directory.Move(source, destination);
            else
                File.Move(source, destination);

            return true;
        }
        catch
        {
            return false;
        }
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
