using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.Core.Services;

/// <summary>Well-known folders used to build the first-run config.</summary>
public sealed record SystemFolders(string Home, string Desktop, string Downloads, string? WindowsDir, string? SystemDir)
{
    public static SystemFolders Current()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var isWindows = HostOsInfo.Current == HostOs.Windows;
        return new SystemFolders(
            home,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(home, "Downloads"),
            isWindows ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : null,
            isWindows ? Environment.SystemDirectory : null);
    }
}

public static class DefaultConfigFactory
{
    /// <param name="exists">Whether a file or directory exists (File.Exists || Directory.Exists).</param>
    public static AppConfig Create(HostOs os, SystemFolders folders, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(exists);

        var workspaceTabId = Guid.NewGuid().ToString("N");
        var toolsTabId = Guid.NewGuid().ToString("N");

        return new AppConfig
        {
            Gridfinities =
            [
                new GridfinityConfig
                {
                    Title = "Workspace & Quick Launch",
                    NormalizedBounds = new NormalizedRect(0.02, 0.04, 0.25, 0.44),
                    ActiveTabId = workspaceTabId,
                    ActiveResizeEdge = ResizeEdge.Right,
                    Tabs =
                    [
                        new GridfinityTab
                        {
                            Id = workspaceTabId,
                            Title = "Shortcuts",
                            Items = [new GridfinityItem { Name = "Desktop Folder", TargetPath = folders.Desktop, IsFolder = true }]
                        },
                        new GridfinityTab
                        {
                            Id = toolsTabId,
                            Title = "Utilities",
                            Items = UtilityItems(os, folders, exists)
                        }
                    ]
                },
                new GridfinityConfig
                {
                    Title = "Downloads Portal",
                    NormalizedBounds = new NormalizedRect(0.02, 0.52, 0.25, 0.40),
                    ActiveResizeEdge = ResizeEdge.Right,
                    Tabs =
                    [
                        new GridfinityTab
                        {
                            Title = "Downloads",
                            FolderPortalPath = exists(folders.Downloads) ? folders.Downloads : null
                        }
                    ]
                }
            ]
        };
    }

    private static List<GridfinityItem> UtilityItems(HostOs os, SystemFolders folders, Func<string, bool> exists)
    {
        switch (os)
        {
            case HostOs.Windows:
                var notepad = Path.Combine(folders.SystemDir ?? "", "notepad.exe");
                var explorer = Path.Combine(folders.WindowsDir ?? "", "explorer.exe");
                return
                [
                    new GridfinityItem { Name = "Notepad", TargetPath = exists(notepad) ? notepad : "notepad.exe" },
                    new GridfinityItem { Name = "Explorer", TargetPath = exists(explorer) ? explorer : "explorer.exe" }
                ];

            case HostOs.MacOS:
                return
                [
                    new GridfinityItem { Name = "Finder", TargetPath = "/System/Library/CoreServices/Finder.app" },
                    new GridfinityItem { Name = "Terminal", TargetPath = "/System/Applications/Utilities/Terminal.app" }
                ];

            default:
                return [new GridfinityItem { Name = "Home Folder", TargetPath = folders.Home, IsFolder = true }];
        }
    }
}
