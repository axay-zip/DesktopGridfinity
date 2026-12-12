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

    private sealed class FakeHotkey(bool succeeds) : IGlobalHotkey
    {
        public bool IsRegistered { get; private set; }
        public int Registrations { get; private set; }
        public event EventHandler? Pressed { add { } remove { } }
        public bool Register(Core.Models.GlobalHotkeyConfig cfg) { Registrations++; IsRegistered = succeeds; return succeeds; }
        public void Unregister() => IsRegistered = false;
        public void Dispose() { }
    }

    [Fact]
    public void HotkeyText_UsesMacSymbolsOnMac()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null));
        Assert.Equal("⌃⌥H", new SettingsViewModel(f.Coordinator, HostOs.MacOS).HotkeyText);
    }

    [Fact]
    public void HotkeyText_UsesSuperNamingOnLinux()
    {
        using var f = new CoordinatorFixture();
        f.Coordinator.Config.QuickHideHotkey.Modifiers |= Core.Models.HotkeyModifiers.Win;
        Assert.Equal("Ctrl + Alt + Super + H", new SettingsViewModel(f.Coordinator, HostOs.Linux).HotkeyText);
    }

    [Fact]
    public void HotkeyEnabled_Off_UnregistersAndSaves_On_RegistersAgain()
    {
        var hotkey = new FakeHotkey(succeeds: true);
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null), hotkey);
        f.Coordinator.ApplyHotkey();
        var vm = new SettingsViewModel(f.Coordinator, HostOs.MacOS);
        Assert.True(hotkey.IsRegistered);

        vm.HotkeyEnabled = false;
        Assert.False(hotkey.IsRegistered);
        Assert.False(f.Saved().QuickHideHotkey.Enabled);

        vm.HotkeyEnabled = true;
        Assert.True(hotkey.IsRegistered);
        Assert.True(f.Saved().QuickHideHotkey.Enabled);
    }

    [Fact]
    public void HotkeyFailure_IsShownInSettings()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null), new FakeHotkey(succeeds: false));
        f.Coordinator.ApplyHotkey();
        var vm = new SettingsViewModel(f.Coordinator, HostOs.MacOS);

        Assert.True(vm.HotkeyFailed);
    }

    [Fact]
    public void HotkeyFailure_NotShown_WhenRegistrationWorks()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null), new FakeHotkey(succeeds: true));
        f.Coordinator.ApplyHotkey();
        Assert.False(new SettingsViewModel(f.Coordinator, HostOs.MacOS).HotkeyFailed);
    }
}
