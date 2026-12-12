using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Services;
using DesktopGridfinity.CrossPlatform.ViewModels;
using DesktopGridfinity.CrossPlatform.Views;

namespace DesktopGridfinity.CrossPlatform;

public partial class App : Application
{
    private readonly Dictionary<GridfinityViewModel, GridfinityWindow> _windows = [];
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private QuickHideWindow? _pill;
    private SettingsWindow? _settings;

    /// <summary>The running coordinator; null in headless tests, which have no desktop lifetime.</summary>
    public AppCoordinator? Coordinator { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var coordinator = new AppCoordinator(new ConfigManager(), PlatformServicesFactory.Create(), CurrentScreens);
            Coordinator = coordinator;
            coordinator.SystemPrefersDark = ActualThemeVariant == ThemeVariant.Dark;
            if (coordinator.SystemPrefersDark)
                foreach (var g in coordinator.Gridfinities) g.RefreshAppearance(); // palettes were built assuming light
            ApplyThemeVariant();

            // Created first so every later window can be placed before it is shown: window managers (openbox,
            // Mutter, KWin) choose their own spot for a window that appears without a position.
            _pill = new QuickHideWindow(coordinator);

            foreach (var g in coordinator.Gridfinities)
                OpenWindow(g);
            coordinator.Gridfinities.CollectionChanged += OnGridfinitiesChanged;
            coordinator.StateChanged += (_, _) => SyncVisibility();
            ActualThemeVariantChanged += (_, _) =>
            {
                coordinator.SystemPrefersDark = ActualThemeVariant == ThemeVariant.Dark;
                foreach (var g in coordinator.Gridfinities) g.RefreshAppearance();
            };

            SyncVisibility();
            HookScreenChanges();
            RegisterHotkey();
            desktop.Exit += (_, _) => coordinator.Platform.Hotkey?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    public void ShowSettings()
    {
        if (Coordinator is null) return;
        if (_settings is null)
        {
            _settings = new SettingsWindow(Coordinator);
            _settings.Closed += (_, _) => _settings = null;
        }

        _settings.Show();
        _settings.Activate();
    }

    private IReadOnlyList<ScreenInfo> CurrentScreens()
    {
        // Any window, shown or not, can report the screens; the pill always exists once start-up has begun.
        Window? window = _desktop?.Windows.FirstOrDefault() ?? _pill;
        return window?.Screens.All.Select(ScreenInfo.From).ToList() ?? [];
    }

    private void OpenWindow(GridfinityViewModel g)
    {
        var window = new GridfinityWindow(Coordinator!, g);
        _windows[g] = window;
        if (!Coordinator!.Config.AreGridfinitiesHidden && !Program.StartMinimized)
            window.Show();
    }

    private void OnGridfinitiesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var removed in e.OldItems?.OfType<GridfinityViewModel>() ?? [])
            if (_windows.Remove(removed, out var w)) w.Close();
        foreach (var added in e.NewItems?.OfType<GridfinityViewModel>() ?? [])
        {
            OpenWindow(added);
            _windows[added].Show();
        }
    }

    /// <summary>Shows or hides every panel and the pill to match the config, and keeps the theme in step.</summary>
    private void SyncVisibility()
    {
        if (Coordinator is null) return;
        ApplyThemeVariant();
        var hidden = Coordinator.Config.AreGridfinitiesHidden;
        foreach (var w in _windows.Values)
        {
            if (hidden) w.Hide();
            else if (!w.IsVisible)
            {
                w.Show();
                // A hidden (unmapped) window loses its EWMH state on X11, so pin it again.
                Coordinator.Platform.ConfigureDesktopWindow(w);
            }
        }

        if (_pill is not null)
        {
            if (Coordinator.QuickHide.IsVisible) { if (!_pill.IsVisible) _pill.Show(); }
            else _pill.Hide();
        }
    }

    private void ApplyThemeVariant() =>
        RequestedThemeVariant = Coordinator?.Config.ThemeMode switch
        {
            AppThemeMode.Dark => ThemeVariant.Dark,
            AppThemeMode.Light => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };

    private void HookScreenChanges()
    {
        if (_pill is null) return;
        _pill.Screens.Changed += (_, _) => Coordinator?.OnScreensChanged();
    }

    private void RegisterHotkey()
    {
        var hotkey = Coordinator?.Platform.Hotkey;
        if (hotkey is null) return;
        hotkey.Pressed += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Coordinator?.ToggleQuickHide());
        Coordinator!.ApplyHotkey();
        if (Coordinator.HotkeyRegistrationFailed)
            CrashLog.Write("Hotkey", new InvalidOperationException(
                $"Could not register {HotkeyKeyMap.FormatDisplay(Coordinator.Config.QuickHideHotkey, HostOsInfo.Current)}"));
    }

    private void OnTrayClicked(object? sender, EventArgs e) => Coordinator?.ToggleQuickHide();

    private void OnToggleQuickHide(object? sender, EventArgs e) => Coordinator?.ToggleQuickHide();

    private void OnNewGridfinity(object? sender, EventArgs e) => Coordinator?.CreateNewGridfinity();

    private void OnSettings(object? sender, EventArgs e) => ShowSettings();

    private void OnQuit(object? sender, EventArgs e)
    {
        Coordinator?.Save();
        _desktop?.Shutdown();
    }
}
