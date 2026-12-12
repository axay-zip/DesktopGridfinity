using System.Text.Json;
using System.Text.Json.Nodes;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests.Platform;

public sealed class DefaultConfigFactoryTests
{
    private static readonly SystemFolders WinFolders = new(
        Home: @"C:\Users\u",
        Desktop: @"C:\Users\u\Desktop",
        Downloads: Path.Combine(@"C:\Users\u", "Downloads"),
        WindowsDir: @"C:\Windows",
        SystemDir: @"C:\Windows\system32");

    /// <summary>
    /// A verbatim copy of ConfigManager.CreateDefaultConfig() as it was before this change (v1.2.0), with the
    /// Environment lookups replaced by the injected folders. Create(Windows, …) must produce exactly this.
    /// </summary>
    private static AppConfig LegacyCreate(SystemFolders f, Func<string, bool> fileExists, Func<string, bool> dirExists)
    {
        var workspaceTabId = Guid.NewGuid().ToString("N");
        var toolsTabId = Guid.NewGuid().ToString("N");
        var downloadsPath = f.Downloads;
        var desktopPath = f.Desktop;
        var notepadPath = Path.Combine(f.SystemDir!, "notepad.exe");
        var explorerPath = Path.Combine(f.WindowsDir!, "explorer.exe");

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
                            Items = [new GridfinityItem { Name = "Desktop Folder", TargetPath = desktopPath, IsFolder = true }]
                        },
                        new GridfinityTab
                        {
                            Id = toolsTabId,
                            Title = "Utilities",
                            Items =
                            [
                                new GridfinityItem { Name = "Notepad", TargetPath = fileExists(notepadPath) ? notepadPath : "notepad.exe" },
                                new GridfinityItem { Name = "Explorer", TargetPath = fileExists(explorerPath) ? explorerPath : "explorer.exe" }
                            ]
                        }
                    ]
                },
                new GridfinityConfig
                {
                    Title = "Downloads Portal",
                    NormalizedBounds = new NormalizedRect(0.02, 0.52, 0.25, 0.40),
                    ActiveResizeEdge = ResizeEdge.Right,
                    Tabs = [new GridfinityTab { Title = "Downloads", FolderPortalPath = dirExists(downloadsPath) ? downloadsPath : null }]
                }
            ]
        };
    }

    /// <summary>Serialises a config with every generated id blanked, so two configs can be compared.</summary>
    private static string Snapshot(AppConfig cfg)
    {
        var node = JsonSerializer.SerializeToNode(cfg)!;
        Blank(node);
        return node.ToJsonString();

        static void Blank(JsonNode? n)
        {
            switch (n)
            {
                case JsonObject o:
                    foreach (var key in o.Select(kv => kv.Key).ToList())
                    {
                        if (key is "Id" or "ActiveTabId") o[key] = "";
                        else Blank(o[key]);
                    }
                    break;
                case JsonArray a:
                    foreach (var child in a) Blank(child);
                    break;
            }
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Create_Windows_MatchesLegacyDefaults(bool filesExist, bool downloadsExists)
    {
        bool Exists(string p) => p == WinFolders.Downloads ? downloadsExists : filesExist;

        var expected = LegacyCreate(WinFolders, _ => filesExist, _ => downloadsExists);
        var actual = DefaultConfigFactory.Create(HostOs.Windows, WinFolders, Exists);

        Assert.Equal(Snapshot(expected), Snapshot(actual));
        Assert.Equal(actual.Gridfinities[0].Tabs[0].Id, actual.Gridfinities[0].ActiveTabId);
    }

    [Fact]
    public void Create_MacOS_UtilitiesAreFinderAndTerminal()
    {
        var f = new SystemFolders("/Users/u", "/Users/u/Desktop", "/Users/u/Downloads", null, null);
        var cfg = DefaultConfigFactory.Create(HostOs.MacOS, f, _ => true);

        var utilities = cfg.Gridfinities[0].Tabs.Single(t => t.Title == "Utilities").Items;
        Assert.Equal(new[] { "Finder", "Terminal" }, utilities.Select(i => i.Name));
        Assert.Equal("/System/Library/CoreServices/Finder.app", utilities[0].TargetPath);
        Assert.Equal("/System/Applications/Utilities/Terminal.app", utilities[1].TargetPath);
        Assert.All(utilities, i => Assert.False(i.IsFolder));
        Assert.Equal("/Users/u/Desktop", cfg.Gridfinities[0].Tabs[0].Items[0].TargetPath);
        Assert.Equal("/Users/u/Downloads", cfg.Gridfinities[1].Tabs[0].FolderPortalPath);
    }

    [Fact]
    public void Create_Linux_UtilitiesIsHomeFolder()
    {
        var f = new SystemFolders("/home/u", "/home/u/Desktop", "/home/u/Downloads", null, null);
        var cfg = DefaultConfigFactory.Create(HostOs.Linux, f, _ => false);

        var utilities = cfg.Gridfinities[0].Tabs.Single(t => t.Title == "Utilities").Items;
        var home = Assert.Single(utilities);
        Assert.Equal("Home Folder", home.Name);
        Assert.Equal("/home/u", home.TargetPath);
        Assert.True(home.IsFolder);
        Assert.Null(cfg.Gridfinities[1].Tabs[0].FolderPortalPath); // Downloads missing
    }
}
