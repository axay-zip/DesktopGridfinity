using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Tests.Services;
using DesktopGridfinity.CrossPlatform.ViewModels;

namespace DesktopGridfinity.CrossPlatform.Tests.ViewModels;

public sealed class GridfinityViewModelTests
{
    private static Task<bool?> Answer(bool? move) => Task.FromResult(move);

    [Fact]
    public async Task DropAsync_DesktopItems_AsksMoveOrCopy()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var a = Path.Combine(f.Desktop, "a.txt");
        var b = Path.Combine(f.Desktop, "b.txt");
        File.WriteAllText(a, "a");
        File.WriteAllText(b, "b");
        var outside = f.Dir.Combine("elsewhere.txt");
        File.WriteAllText(outside, "x");
        int? asked = null;

        var outcome = await g.DropAsync([a, b, outside], n => { asked = n; return Answer(true); });

        Assert.Equal(DropOutcome.AddedToTab, outcome);
        Assert.Equal(2, asked); // only the two Desktop items count
        Assert.False(File.Exists(a));
        var items = g.ActiveTab.Items;
        Assert.Contains(items, i => i.OriginalDesktopPath == a && File.Exists(i.TargetPath));
        Assert.Contains(items, i => i.TargetPath == outside && i.OriginalDesktopPath is null);
        Assert.Contains(f.Saved().Gridfinities[0].Tabs[0].Items, i => i.TargetPath == outside);
    }

    [Fact]
    public async Task DropAsync_NoDesktopItems_DoesNotAsk()
    {
        using var f = new CoordinatorFixture();
        var outside = f.Dir.Combine("x.txt");
        File.WriteAllText(outside, "x");
        var asked = false;

        await f.Coordinator.Gridfinities[0].DropAsync([outside], _ => { asked = true; return Answer(true); });

        Assert.False(asked);
    }

    [Fact]
    public async Task DropAsync_Cancelled_ChangesNothing()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var a = Path.Combine(f.Desktop, "a.txt");
        File.WriteAllText(a, "a");
        var before = g.ActiveTab.Items.Count;

        var outcome = await g.DropAsync([a], _ => Answer(null));

        Assert.Equal(DropOutcome.Cancelled, outcome);
        Assert.True(File.Exists(a));
        Assert.Equal(before, g.ActiveTab.Items.Count);
    }

    [Fact]
    public async Task DropAsync_SameFileTwice_AddsOnce()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var outside = f.Dir.Combine("x.txt");
        File.WriteAllText(outside, "x");

        await g.DropAsync([outside], _ => Answer(true));
        await g.DropAsync([outside], _ => Answer(true));

        Assert.Single(g.ActiveTab.Items, i => i.TargetPath == outside);
    }

    [Fact]
    public async Task DropAsync_OntoPortal_CopiesIntoFolder()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var portal = f.Dir.Combine("Portal");
        Directory.CreateDirectory(portal);
        g.LinkTabToFolder(g.Tabs[0], portal);
        var a = Path.Combine(f.Desktop, "a.txt");
        File.WriteAllText(a, "a");

        var outcome = await g.DropAsync([a], _ => Answer(false));

        Assert.Equal(DropOutcome.CopiedIntoPortal, outcome);
        Assert.True(File.Exists(a));
        Assert.Equal("a", File.ReadAllText(Path.Combine(portal, "a.txt")));
        Assert.Equal(portal, g.ActiveTab.FolderPortalPath); // never wiped
    }

    [Fact]
    public async Task DropAsync_OntoPortal_MovesWhenAsked()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var portal = f.Dir.Combine("Portal");
        Directory.CreateDirectory(portal);
        g.LinkTabToFolder(g.Tabs[0], portal);
        var a = Path.Combine(f.Desktop, "a.txt");
        File.WriteAllText(a, "a");

        var outcome = await g.DropAsync([a], _ => Answer(true));

        Assert.Equal(DropOutcome.MovedIntoPortal, outcome);
        Assert.False(File.Exists(a));
        Assert.True(File.Exists(Path.Combine(portal, "a.txt")));
    }

    [Fact]
    public void Palette_UsesGridfinityAccentOverride()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        g.Model.Appearance.OverrideGlobal = true;
        g.Model.Appearance.AccentColorHex = "#FF8800";

        g.RefreshAppearance();

        Assert.Equal(new Rgba(0xFF, 0x88, 0x00), g.Palette.Accent);
    }

    [Fact]
    public void SelectTab_UpdatesActiveTabAndSaves()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];

        g.SelectTabCommand.Execute(g.Tabs[1]);

        Assert.Equal(g.Model.Tabs[1].Id, g.Model.ActiveTabId);
        Assert.True(g.Tabs[1].IsSelected);
        Assert.False(g.Tabs[0].IsSelected);
        Assert.Equal(g.Model.Tabs[1].Id, f.Saved().Gridfinities[0].ActiveTabId);
    }

    [Fact]
    public void AddTab_AddsAndSelectsNewTab()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];

        g.AddTabCommand.Execute(null);

        Assert.Equal(3, g.Tabs.Count);
        Assert.True(g.Tabs[2].IsSelected);
    }

    [Fact]
    public void ToggleRollUp_PersistsState()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];

        g.ToggleRollUpCommand.Execute(null);

        Assert.True(g.IsRolledUp);
        Assert.True(f.Saved().Gridfinities[0].IsRolledUp);
    }

    [Fact]
    public void IsLocked_FollowsGlobalLock()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        Assert.False(g.IsLocked);
        f.Coordinator.Config.LockAllGridfinities = true;
        Assert.True(g.IsLocked);
    }

    [Fact]
    public void LinkTabToFolder_ReloadsTiles_WhenActiveTabIdIsUnset()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        g.Model.ActiveTabId = null!; // as in the default "Downloads Portal": first tab shown, no stored id
        var folder = f.Dir.Combine("linked");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "hi");

        g.LinkTabToFolder(g.Tabs[0], folder);

        Assert.True(g.IsActiveTabPortal);
        Assert.Equal("notes.txt", Assert.Single(g.Items.Tiles).Name);
    }
}
