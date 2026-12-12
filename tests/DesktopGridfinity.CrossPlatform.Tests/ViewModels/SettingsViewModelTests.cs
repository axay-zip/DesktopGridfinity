using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Tests.Services;
using DesktopGridfinity.CrossPlatform.ViewModels;

namespace DesktopGridfinity.CrossPlatform.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void HotkeySection_HiddenWhenPlatformHasNoGlobalHotkey()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "GNOME")));
        Assert.False(new SettingsViewModel(f.Coordinator).ShowHotkey);
    }

    [Fact]
    public void HotkeySection_ShownOnMac()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null));
        Assert.True(new SettingsViewModel(f.Coordinator).ShowHotkey);
    }

    [Fact]
    public void ApplyPreset_KeepsThemeMode_AndSaves()
    {
        using var f = new CoordinatorFixture();
        f.Coordinator.Config.ThemeMode = AppThemeMode.Light;
        var vm = new SettingsViewModel(f.Coordinator);

        vm.ApplyPreset(ThemePresets.All[0]);

        Assert.Equal(AppThemeMode.Light, f.Saved().ThemeMode);
    }

    [Fact]
    public void GlobalOpacityPercent_WritesConfigAndSaves()
    {
        using var f = new CoordinatorFixture();
        var vm = new SettingsViewModel(f.Coordinator);

        vm.GlobalOpacityPercent = 50;

        Assert.Equal(0.5, f.Saved().GlobalOpacity, 3);
    }

    [Fact]
    public void StartAtLogin_GoesThroughPlatformAutostart()
    {
        using var f = new CoordinatorFixture();
        var vm = new SettingsViewModel(f.Coordinator);

        vm.StartAtLogin = true;

        Assert.True(f.Platform.Autostart.IsEnabled());
        Assert.True(f.Saved().StartWithWindows);
    }

    [Fact]
    public void LockAll_UpdatesEveryGridfinity()
    {
        using var f = new CoordinatorFixture();
        var vm = new SettingsViewModel(f.Coordinator);

        vm.LockAll = true;

        Assert.All(f.Coordinator.Gridfinities, g => Assert.True(g.IsLocked));
    }
}
