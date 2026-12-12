using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Tests.Services;

public sealed class AppCoordinatorTests
{
    [Fact]
    public void Constructor_CreatesOneViewModelPerGridfinity()
    {
        using var f = new CoordinatorFixture();
        Assert.Equal(2, f.Coordinator.Gridfinities.Count);
        Assert.Equal(f.Coordinator.Config.Gridfinities[0].Id, f.Coordinator.Gridfinities[0].Model.Id);
    }

    [Fact]
    public void CreateNewGridfinity_AddsViewModelAndSaves()
    {
        using var f = new CoordinatorFixture();

        var vm = f.Coordinator.CreateNewGridfinity();

        Assert.Equal(3, f.Coordinator.Gridfinities.Count);
        Assert.Same(vm, f.Coordinator.Gridfinities[^1]);
        Assert.Equal("Gridfinity 3", vm.Title);
        Assert.Equal(3, f.Saved().Gridfinities.Count);
    }

    [Fact]
    public void CreateNewGridfinity_WhileHidden_ShowsGridfinitiesAgain()
    {
        using var f = new CoordinatorFixture();
        f.Coordinator.ToggleQuickHide();

        f.Coordinator.CreateNewGridfinity();

        Assert.False(f.Coordinator.Config.AreGridfinitiesHidden);
    }

    [Fact]
    public void ToggleQuickHide_PersistsFlag()
    {
        using var f = new CoordinatorFixture();
        var raised = 0;
        f.Coordinator.StateChanged += (_, _) => raised++;

        f.Coordinator.ToggleQuickHide();

        Assert.True(f.Coordinator.Config.AreGridfinitiesHidden);
        Assert.True(f.Saved().AreGridfinitiesHidden);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Delete_WithRestore_MovesItemsBackToDesktop()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var onDesktop = Path.Combine(f.Desktop, "notes.txt");
        File.WriteAllText(onDesktop, "hi");
        g.DropAsync([onDesktop], _ => Task.FromResult<bool?>(true)).GetAwaiter().GetResult();
        Assert.False(File.Exists(onDesktop));

        f.Coordinator.Delete(g, restoreMovedItems: true);

        Assert.True(File.Exists(onDesktop));
        Assert.Single(f.Coordinator.Gridfinities);
        Assert.Single(f.Saved().Gridfinities);
    }

    [Fact]
    public void Delete_WithoutRestore_LeavesMovedItemsInStorage()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];
        var onDesktop = Path.Combine(f.Desktop, "notes.txt");
        File.WriteAllText(onDesktop, "hi");
        g.DropAsync([onDesktop], _ => Task.FromResult<bool?>(true)).GetAwaiter().GetResult();
        var stored = g.Model.Tabs.SelectMany(t => t.Items).Single(i => i.OriginalDesktopPath == onDesktop).TargetPath;

        f.Coordinator.Delete(g, restoreMovedItems: false);

        Assert.False(File.Exists(onDesktop));
        Assert.True(File.Exists(stored));
    }

    [Fact]
    public void OnWindowMoveOrResizeCompleted_SnapsCommitsAndSaves()
    {
        using var f = new CoordinatorFixture();
        var g = f.Coordinator.Gridfinities[0];

        var placement = f.Coordinator.OnWindowMoveOrResizeCompleted(g, new Core.Models.ScreenRect(5, 300, 400, 300));

        Assert.Equal(0, placement!.PhysicalRect.Left); // snapped to the left edge
        Assert.Equal("Screen", f.Saved().Gridfinities[0].MonitorDeviceName);
        Assert.NotEmpty(f.Saved().MonitorProfiles);
    }

    [Fact]
    public void QuickHidePillForcedVisibleWithoutTray()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "GNOME")));
        f.Coordinator.Config.QuickHideButton.IsVisible = false;

        var pill = f.Coordinator.QuickHide;
        pill.Refresh();

        Assert.True(pill.IsVisible);
        Assert.False(f.Coordinator.Config.QuickHideButton.IsVisible); // config untouched
    }

    [Fact]
    public void QuickHidePill_FollowsConfigWhenTrayExists()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null));
        f.Coordinator.Config.QuickHideButton.IsVisible = false;

        f.Coordinator.QuickHide.Refresh();

        Assert.False(f.Coordinator.QuickHide.IsVisible);
    }

    [Fact]
    public void IsDark_SystemMode_FollowsSystemPreference_WithoutTouchingAvalonia()
    {
        using var f = new CoordinatorFixture();
        f.Coordinator.Config.ThemeMode = Core.Models.AppThemeMode.System;

        f.Coordinator.SystemPrefersDark = true;
        Assert.True(f.Coordinator.IsDark);

        f.Coordinator.SystemPrefersDark = false;
        Assert.False(f.Coordinator.IsDark);
    }

    [Fact]
    public void Coordinator_CanBeBuiltOffTheUiThread()
    {
        var t = Task.Run(() => { using var f = new CoordinatorFixture(); return f.Coordinator.Gridfinities.Count; });
        Assert.Equal(2, t.GetAwaiter().GetResult());
    }
}
