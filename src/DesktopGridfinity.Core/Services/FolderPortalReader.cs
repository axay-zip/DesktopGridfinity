using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.Core.Services;

/// <summary>
/// Lists the contents of a linked-folder portal tab as Gridfinity items.
/// </summary>
public static class FolderPortalReader
{
    /// <summary>
    /// Folders first, then files; each group sorted case-insensitively by name. Hidden entries are skipped
    /// (on Unix .NET reports dot-files as hidden). Returns an empty list when the folder is missing or unreadable.
    /// </summary>
    public static List<GridfinityItem> Read(string folderPath, int maxFolders = 120, int maxFiles = 200)
    {
        var results = new List<GridfinityItem>();
        if (string.IsNullOrWhiteSpace(folderPath))
            return results;

        try
        {
            var dir = new DirectoryInfo(folderPath);
            if (!dir.Exists)
                return results;

            results.AddRange(Visible(dir.EnumerateDirectories())
                .Take(maxFolders)
                .Select(d => new GridfinityItem { Name = d.Name, TargetPath = d.FullName, IsFolder = true }));

            results.AddRange(Visible(dir.EnumerateFiles())
                .Take(maxFiles)
                .Select(f => new GridfinityItem { Name = f.Name, TargetPath = f.FullName, IsFolder = false }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return [];
        }

        return results;
    }

    private static IEnumerable<T> Visible<T>(IEnumerable<T> entries) where T : FileSystemInfo =>
        entries
            .Where(e => (e.Attributes & FileAttributes.Hidden) == 0)
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
}
