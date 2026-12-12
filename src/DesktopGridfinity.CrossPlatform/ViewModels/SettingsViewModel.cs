using CommunityToolkit.Mvvm.ComponentModel;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

/// <summary>
/// The Settings window. Every setter writes the config and applies it at once, as the Windows app does; sections
/// the platform cannot honour (global hotkey on Wayland, desktop double-click) are hidden rather than greyed out.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppCoordinator _coordinator;

    private readonly HostOs _os;

    public SettingsViewModel(AppCoordinator coordinator, HostOs? os = null)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _os = os ?? HostOsInfo.Current;
    }

    private AppConfig Config => _coordinator.Config;

    public bool ShowHotkey => _coordinator.Platform.Capabilities.GlobalHotkey;

    public bool ShowBlurNote => !_coordinator.Platform.Capabilities.Blur;

    public bool ShowTrayNote => !_coordinator.Platform.Capabilities.Tray;

    public IReadOnlyList<AppThemeMode> ThemeModes { get; } = Enum.GetValues<AppThemeMode>();

    public IReadOnlyList<IconSizeMode> IconSizes { get; } = Enum.GetValues<IconSizeMode>();

    public IReadOnlyList<BackdropMaterial> Backdrops { get; } = Enum.GetValues<BackdropMaterial>();

    public IReadOnlyList<ThemePreset> Presets => ThemePresets.All;

    public string HotkeyText => HotkeyKeyMap.FormatDisplay(Config.QuickHideHotkey, _os);

    public bool HotkeyEnabled
    {
        get => Config.QuickHideHotkey.Enabled;
        set
        {
            Set(Config.QuickHideHotkey.Enabled, value, v => Config.QuickHideHotkey.Enabled = v);
            _coordinator.ApplyHotkey();
            OnPropertyChanged(nameof(HotkeyFailed));
        }
    }

    /// <summary>The shortcut is on but could not be registered, usually because another app already uses it.</summary>
    public bool HotkeyFailed => _coordinator.HotkeyRegistrationFailed;

    public AppThemeMode ThemeMode
    {
        get => Config.ThemeMode;
        set => Set(Config.ThemeMode, value, v => Config.ThemeMode = v);
    }

    public IconSizeMode IconSize
    {
        get => Config.GlobalIconSize;
        set => Set(Config.GlobalIconSize, value, v => Config.GlobalIconSize = v);
    }

    public BackdropMaterial Backdrop
    {
        get => Config.GlobalBackdrop;
        set => Set(Config.GlobalBackdrop, value, v => Config.GlobalBackdrop = v);
    }

    public double GlobalOpacityPercent
    {
        get => Math.Round(Config.GlobalOpacity * 100);
        set => Set(Config.GlobalOpacity, Math.Clamp(value, 20, 100) / 100.0, v => Config.GlobalOpacity = v);
    }

    public bool LockAll
    {
        get => Config.LockAllGridfinities;
        set => Set(Config.LockAllGridfinities, value, v => Config.LockAllGridfinities = v);
    }

    public bool SnapToEdges
    {
        get => Config.SnapToEdges;
        set => Set(Config.SnapToEdges, value, v => Config.SnapToEdges = v);
    }

    public bool SnapToNeighbors
    {
        get => Config.SnapToNeighbors;
        set => Set(Config.SnapToNeighbors, value, v => Config.SnapToNeighbors = v);
    }

    public bool QuickHidePillVisible
    {
        get => Config.QuickHideButton.IsVisible;
        set => Set(Config.QuickHideButton.IsVisible, value, v => Config.QuickHideButton.IsVisible = v);
    }

    public bool PillStayOnTop
    {
        get => Config.QuickHideButton.StayOnTop;
        set => Set(Config.QuickHideButton.StayOnTop, value, v => Config.QuickHideButton.StayOnTop = v);
    }

    public double PillOpacityPercent
    {
        get => Math.Round(Config.QuickHideButton.Opacity * 100);
        set => Set(Config.QuickHideButton.Opacity, Math.Clamp(value, 30, 100) / 100.0, v => Config.QuickHideButton.Opacity = v);
    }

    /// <summary>Stored in the existing StartWithWindows field so one config file means the same on every OS.</summary>
    public bool StartAtLogin
    {
        get => Config.StartWithWindows;
        set
        {
            if (Config.StartWithWindows == value) return;
            _coordinator.Platform.Autostart.SetEnabled(value);
            Config.StartWithWindows = _coordinator.Platform.Autostart.IsEnabled();
            OnPropertyChanged();
            _coordinator.Save();
        }
    }

    /// <summary>Applies a preset's colours, backdrop and opacity; the light/dark mode stays as the user set it.</summary>
    public void ApplyPreset(ThemePreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        ThemePresets.ApplyTo(Config, preset, _coordinator.IsDark);
        OnPropertyChanged(string.Empty);
        _coordinator.ApplySettings();
    }

    private void Set<T>(T current, T value, Action<T> write, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value)) return;
        write(value);
        OnPropertyChanged(name);
        _coordinator.ApplySettings();
    }
}
