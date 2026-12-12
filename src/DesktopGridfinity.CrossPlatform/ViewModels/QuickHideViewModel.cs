using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

/// <summary>The floating Quick-Hide pill.</summary>
public sealed partial class QuickHideViewModel : ObservableObject
{
    private readonly AppCoordinator _coordinator;

    public QuickHideViewModel(AppCoordinator coordinator)
    {
        _coordinator = coordinator;
        Refresh();
    }

    /// <summary>
    /// Shown when the config says so, and always when there is no tray icon: without a tray (GNOME without the
    /// AppIndicator extension) the pill is the only way to bring hidden Gridfinities back. The config is not changed.
    /// </summary>
    [ObservableProperty]
    private bool isVisible;

    [ObservableProperty]
    private bool areGridfinitiesHidden;

    public bool StayOnTop => _coordinator.Config.QuickHideButton.StayOnTop;

    public double PillOpacity => _coordinator.Config.QuickHideButton.Opacity;

    public string Label => AreGridfinitiesHidden ? "Show" : "Hide";

    public bool IsForcedByMissingTray => !_coordinator.Platform.Capabilities.Tray;

    [RelayCommand]
    private void Toggle() => _coordinator.ToggleQuickHide();

    public void Refresh()
    {
        IsVisible = _coordinator.Config.QuickHideButton.IsVisible || IsForcedByMissingTray;
        AreGridfinitiesHidden = _coordinator.Config.AreGridfinitiesHidden;
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(StayOnTop));
        OnPropertyChanged(nameof(PillOpacity));
    }
}
