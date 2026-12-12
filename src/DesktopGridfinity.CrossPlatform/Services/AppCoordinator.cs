using System.Collections.ObjectModel;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.ViewModels;

namespace DesktopGridfinity.CrossPlatform.Services;

/// <summary>
/// Owns the loaded configuration and every Gridfinity's view model: the macOS/Linux counterpart of the WPF
/// GridfinityCoordinator, with the window-independent rules (snapping, profiles, transfers) taken from Core.
/// </summary>
public sealed class AppCoordinator
{
    private static readonly Rgba DefaultAccent = new(0x00, 0x78, 0xD4);

    private readonly ConfigManager _configManager;
    private readonly Func<IReadOnlyList<ScreenInfo>> _getScreens;

    public AppCoordinator(ConfigManager configManager, IPlatformServices platform, Func<IReadOnlyList<ScreenInfo>> getScreens)
    {
        _configManager = configManager ?? throw new ArgumentNullException(nameof(configManager));
        Platform = platform ?? throw new ArgumentNullException(nameof(platform));
        _getScreens = getScreens ?? throw new ArgumentNullException(nameof(getScreens));

        Config = _configManager.Load();
        Monitors = MonitorMapper.ToDescriptors(_getScreens());
        foreach (var g in Config.Gridfinities)
            Gridfinities.Add(new GridfinityViewModel(this, g));
        QuickHide = new QuickHideViewModel(this);
    }

    public AppConfig Config { get; }

    public IPlatformServices Platform { get; }

    public ObservableCollection<GridfinityViewModel> Gridfinities { get; } = [];

    public QuickHideViewModel QuickHide { get; }

    public IReadOnlyList<MonitorDescriptor> Monitors { get; private set; }

    /// <summary>Where moved Desktop items are stored (next to config.json).</summary>
    public string DataRoot => _configManager.ConfigDirectory;

    public Rgba SystemAccent { get; set; } = DefaultAccent;

    /// <summary>
    /// The OS light/dark setting, kept current by App (from Application.ActualThemeVariant on the UI thread) so the
    /// coordinator never touches Avalonia objects and can be used from any thread.
    /// </summary>
    public bool SystemPrefersDark { get; set; }

    public bool IsDark => Config.ThemeMode switch
    {
        AppThemeMode.Dark => true,
        AppThemeMode.Light => false,
        _ => SystemPrefersDark
    };

    /// <summary>Raised after anything the tray menu or the pill shows has changed.</summary>
    public event EventHandler? StateChanged;

    public void Save() => _configManager.Save(Config);

    /// <summary>True when the shortcut is switched on but the OS refused it (another app may already own it).</summary>
    public bool HotkeyRegistrationFailed { get; private set; }

    /// <summary>Registers the quick-hide shortcut from config, or unregisters it when it is switched off.</summary>
    public void ApplyHotkey()
    {
        var hotkey = Platform.Hotkey;
        if (hotkey is null) return;
        hotkey.Unregister();
        HotkeyRegistrationFailed = Config.QuickHideHotkey.Enabled && !hotkey.Register(Config.QuickHideHotkey);
    }

    public void ToggleQuickHide()
    {
        Config.AreGridfinitiesHidden = !Config.AreGridfinitiesHidden;
        QuickHide.Refresh();
        Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public GridfinityViewModel CreateNewGridfinity()
    {
        if (Config.AreGridfinitiesHidden)
            ToggleQuickHide();

        RefreshMonitors();
        var model = LayoutEngine.CreateNewGridfinity(Config, Monitors);
        Save();
        var vm = new GridfinityViewModel(this, model);
        Gridfinities.Add(vm);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return vm;
    }

    /// <summary>Removes a Gridfinity; with <paramref name="restoreMovedItems"/>, items moved off the Desktop go back first.</summary>
    public void Delete(GridfinityViewModel gridfinity, bool restoreMovedItems)
    {
        ArgumentNullException.ThrowIfNull(gridfinity);
        if (restoreMovedItems)
        {
            foreach (var item in DesktopItemTransferService.GetMovedDesktopItems(gridfinity.Model))
                DesktopItemTransferService.TryRestoreToDesktop(item);
        }

        Gridfinities.Remove(gridfinity);
        Config.Gridfinities.RemoveAll(g => g.Id == gridfinity.Model.Id);
        Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Where a window should open: its saved bounds, moved onto a monitor that still exists.</summary>
    public Placement? InitialPlacementFor(GridfinityViewModel gridfinity)
    {
        RefreshMonitors();
        return LayoutEngine.ComputeInitialPlacement(gridfinity.Model, Monitors);
    }

    /// <summary>
    /// Snaps a window that finished moving or resizing, stores the result and saves. The caller applies the returned
    /// physical rectangle to the window. Returns null when there is no screen.
    /// </summary>
    public Placement? OnWindowMoveOrResizeCompleted(GridfinityViewModel gridfinity, ScreenRect physical)
    {
        ArgumentNullException.ThrowIfNull(gridfinity);
        RefreshMonitors();

        var neighbours = Gridfinities
            .Where(g => !ReferenceEquals(g, gridfinity) && g.PhysicalBounds is not null)
            .Select(g => g.PhysicalBounds!.Value)
            .ToList();

        var placement = LayoutEngine.SnapAndCommit(Config, gridfinity.Model, physical, neighbours, Monitors);
        if (placement is null)
            return null;

        gridfinity.PhysicalBounds = placement.PhysicalRect;
        LayoutEngine.CaptureTopologyProfile(Config, Monitors);
        Save();
        return placement;
    }

    /// <summary>Screens were added, removed or changed: restore the layout saved for this arrangement, if any.</summary>
    public void OnScreensChanged()
    {
        RefreshMonitors();
        if (Monitors.Count == 0)
            return;

        LayoutEngine.ApplyTopologyProfile(Config, Monitors);
        foreach (var g in Gridfinities)
            g.RequestReposition();
        Save();
    }

    /// <summary>After Settings changed appearance or behaviour: repaint everything and save.</summary>
    public void ApplySettings()
    {
        foreach (var g in Gridfinities)
            g.RefreshAppearance();
        QuickHide.Refresh();
        Save();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshMonitors()
    {
        var monitors = MonitorMapper.ToDescriptors(_getScreens());
        if (monitors.Count > 0)
            Monitors = monitors;
    }
}
