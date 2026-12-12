using System.Windows;
using System.Windows.Controls;
using DesktopGridfinity.App.Views;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.Interop;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Orientation = System.Windows.Controls.Orientation;
using TextBlock = System.Windows.Controls.TextBlock;

namespace DesktopGridfinity.App.Services;

public sealed class GridfinityCoordinator : IDisposable
{
    private readonly ConfigManager _configManager = new();
    private readonly GlobalHotkeyService _hotkeyService = new();
    private readonly DesktopDoubleClickService _desktopDoubleClickService = new();
    private readonly List<GridfinityWindow> _gridfinityWindows = [];

    private QuickHideButtonWindow? _quickHideWindow;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _trayService;
    private IReadOnlyList<MonitorDescriptor> _monitors = [];
    private bool _disposed;

    public AppConfig Config { get; private set; }
    public bool IsDarkTheme { get; private set; } = true;
    public Color EffectiveAccentColor { get; private set; } = Color.FromRgb(0x00, 0x78, 0xD4);
    public IReadOnlyList<MonitorDescriptor> Monitors => _monitors;
    public string ConfigFilePath => _configManager.ConfigFilePath;

    public event EventHandler? StateChanged;

    public GridfinityCoordinator()
    {
        Config = _configManager.Load();
        Config.StartWithWindows = StartupRegistryService.IsEnabled();
    }

    public void Initialize(bool startMinimized)
    {
        _monitors = MonitorService.GetMonitors();
        ApplyThemeAndAccent();

        foreach (var item in Config.Gridfinities)
            SpawnGridfinityWindow(item);

        _quickHideWindow = new QuickHideButtonWindow(this);
        SaveAndRefreshQuickHideButton();

        _hotkeyService.HotkeyPressed += (_, _) => Application.Current.Dispatcher.Invoke(ToggleQuickHide);
        _hotkeyService.UpdateHotkey(Config.QuickHideHotkey);

        _desktopDoubleClickService.Enabled = Config.DoubleClickDesktopToHide;
        _desktopDoubleClickService.DesktopDoubleClicked += (_, _) => Application.Current.Dispatcher.Invoke(ToggleQuickHide);
        _desktopDoubleClickService.Start();

        _trayService = new TrayIconService(this);

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        if (!startMinimized)
            ShowSettings();
    }

    public bool UpdateHotkey(GlobalHotkeyConfig newHotkey)
    {
        var ok = _hotkeyService.UpdateHotkey(newHotkey);
        if (ok)
        {
            Config.QuickHideHotkey = newHotkey;
            SaveConfig();
            _quickHideWindow?.RefreshVisualState();
            _trayService?.UpdateMenuState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _hotkeyService.UpdateHotkey(Config.QuickHideHotkey);
        }
        return ok;
    }

    public void ToggleQuickHide()
    {
        Config.AreGridfinitiesHidden = !Config.AreGridfinitiesHidden;
        foreach (var gw in _gridfinityWindows)
            gw.SetQuickHidden(Config.AreGridfinitiesHidden, animate: true);

        _quickHideWindow?.RefreshVisualState();
        _trayService?.UpdateMenuState();
        SaveConfig();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CreateNewGridfinity()
    {
        if (Config.AreGridfinitiesHidden)
            ToggleQuickHide();

        var primary = _monitors.FirstOrDefault(m => m.IsPrimary) ?? _monitors.FirstOrDefault();
        var offset = (Config.Gridfinities.Count % 6) * 0.035;
        var gridfinity = new GridfinityConfig
        {
            Title = $"Gridfinity {Config.Gridfinities.Count + 1}",
            MonitorDeviceName = primary?.DeviceName ?? string.Empty,
            MonitorEdidHash = primary?.EdidHash ?? string.Empty,
            ActiveResizeEdge = ResizeEdge.Right,
            NormalizedBounds = new NormalizedRect(
                Math.Min(0.65, 0.28 + offset),
                Math.Min(0.55, 0.08 + offset),
                0.24,
                0.38)
        };

        Config.Gridfinities.Add(gridfinity);
        SaveConfig();
        SpawnGridfinityWindow(gridfinity);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteGridfinityWithConfirmation(GridfinityConfig gridfinity, Window? owner = null)
    {
        var movedItems = DesktopItemTransferService.GetMovedDesktopItems(gridfinity);
        if (movedItems.Count > 0)
        {
            var action = PromptMovedItemsDeletion(
                owner,
                "Delete Gridfinity",
                $"'{gridfinity.Title}' contains {movedItems.Count} item(s) moved off your Desktop.\nRestore them back to your Desktop before deleting this panel?");
            if (action is null)
                return;

            if (action == true)
            {
                foreach (var item in movedItems)
                    DesktopItemTransferService.TryRestoreToDesktop(item);
            }
        }
        else
        {
            var res = MessageBox.Show(
                owner ?? Application.Current.MainWindow,
                $"Delete Gridfinity '{gridfinity.Title}'?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes)
                return;
        }

        DeleteGridfinity(gridfinity);
    }

    public void DeleteGridfinity(GridfinityConfig gridfinity)
    {
        var window = _gridfinityWindows.FirstOrDefault(w => w.Gridfinity.Id == gridfinity.Id);
        if (window is not null)
        {
            _gridfinityWindows.Remove(window);
            window.Close();
        }

        Config.Gridfinities.RemoveAll(g => g.Id == gridfinity.Id);
        SaveConfig();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public static bool? PromptMovedItemsDeletion(Window? owner, string title, string message)
    {
        bool? choice = null;
        var dialog = new Window
        {
            Title = title,
            Width = 440,
            Height = 195,
            Owner = owner,
            WindowStartupLocation = owner is not null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize
        };

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };

        var restoreBtn = new Button { Content = "Restore to Desktop & Delete", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        restoreBtn.Click += (_, _) => { choice = true; dialog.Close(); };

        var keepBtn = new Button { Content = "Delete Only", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
        keepBtn.Click += (_, _) => { choice = false; dialog.Close(); };

        var cancelBtn = new Button { Content = "Cancel", Padding = new Thickness(12, 6, 12, 6), IsCancel = true };
        cancelBtn.Click += (_, _) => { choice = null; dialog.Close(); };

        buttons.Children.Add(restoreBtn);
        buttons.Children.Add(keepBtn);
        buttons.Children.Add(cancelBtn);
        root.Children.Add(buttons);

        dialog.Content = root;
        dialog.ShowDialog();
        return choice;
    }

    public void SaveGridfinityBoundsAndSnap(GridfinityWindow movedWindow)
    {
        _monitors = MonitorService.GetMonitors();
        var rect = DesktopWindowPinningService.GetWindowBoundsPhysical(movedWindow);

        var centerX = rect.Left + (rect.Width / 2.0);
        var centerY = rect.Top + (rect.Height / 2.0);
        var targetMonitor = _monitors.FirstOrDefault(m =>
            centerX >= m.WorkingArea.Left && centerX <= m.WorkingArea.Right &&
            centerY >= m.WorkingArea.Top && centerY <= m.WorkingArea.Bottom)
            ?? ScreenCoordinateService.FindBestMonitor(movedWindow.Gridfinity.MonitorDeviceName, movedWindow.Gridfinity.MonitorEdidHash, _monitors);

        if (targetMonitor is null)
            return;

        var neighborRects = _gridfinityWindows
            .Where(w => w != movedWindow && w.IsVisible)
            .Select(DesktopWindowPinningService.GetWindowBoundsPhysical)
            .ToList();

        var snapThresholdPx = Config.SnapDistanceDip * targetMonitor.DpiScale;
        var minW = ScreenCoordinateService.DefaultMinGridfinityWidth * targetMonitor.DpiScale;
        var minH = ScreenCoordinateService.DefaultMinGridfinityHeight * targetMonitor.DpiScale;

        var clampedWidth = Math.Max(minW, Math.Min(rect.Width, targetMonitor.WorkingArea.Width));
        var clampedHeight = movedWindow.Gridfinity.IsRolledUp
            ? rect.Height
            : Math.Max(minH, Math.Min(rect.Height, targetMonitor.WorkingArea.Height));

        var snapped = ScreenCoordinateService.ApplyMagneticSnap(
            new ScreenRect(rect.Left, rect.Top, clampedWidth, clampedHeight),
            targetMonitor.WorkingArea,
            neighborRects,
            Config.SnapToEdges,
            Config.SnapToNeighbors,
            snapThresholdPx);

        movedWindow.ApplyPhysicalScreenRect(snapped, targetMonitor.DpiScale);
        movedWindow.Gridfinity.MonitorDeviceName = targetMonitor.DeviceName;
        movedWindow.Gridfinity.MonitorEdidHash = targetMonitor.EdidHash;

        var heightForNorm = movedWindow.Gridfinity.IsRolledUp
            ? movedWindow.Gridfinity.NormalizedBounds.Height * targetMonitor.WorkingArea.Height
            : snapped.Height;

        movedWindow.Gridfinity.NormalizedBounds = ScreenCoordinateService.ToNormalized(
            new ScreenRect(snapped.Left, snapped.Top, snapped.Width, heightForNorm),
            targetMonitor.WorkingArea);

        SaveTopologyProfile();
        SaveConfig();
    }

    public void SaveAndApplyTheme()
    {
        ApplyThemeAndAccent();
        _desktopDoubleClickService.Enabled = Config.DoubleClickDesktopToHide;

        foreach (var gw in _gridfinityWindows)
            gw.RefreshAppearance();

        _quickHideWindow?.RefreshVisualState();
        _trayService?.UpdateMenuState();
        SaveConfig();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveAndRefreshQuickHideButton()
    {
        if (_quickHideWindow is null)
            return;

        if (Config.QuickHideButton.IsVisible)
        {
            _quickHideWindow.PositionFromConfig(_monitors);
            _quickHideWindow.Show();
            _quickHideWindow.RefreshVisualState();
        }
        else
        {
            _quickHideWindow.Hide();
        }

        _trayService?.UpdateMenuState();
        SaveConfig();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveConfig() => _configManager.Save(Config);

    public void ShowSettings()
    {
        _settingsWindow ??= new SettingsWindow(this);
        _settingsWindow.RefreshAll();

        if (!_settingsWindow.IsVisible)
            _settingsWindow.Show();

        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;

        _settingsWindow.Activate();
    }

    public void ExitApplication()
    {
        SaveConfig();
        Dispose();
        Application.Current.Shutdown();
    }

    private void SpawnGridfinityWindow(GridfinityConfig gridfinity)
    {
        var window = new GridfinityWindow(this, gridfinity);
        _gridfinityWindows.Add(window);
        window.Show();
        PositionGridfinityOnBestMonitor(window);
        window.SetQuickHidden(Config.AreGridfinitiesHidden, animate: false);
    }

    private void PositionGridfinityOnBestMonitor(GridfinityWindow window)
    {
        var monitor = ScreenCoordinateService.FindBestMonitor(
            window.Gridfinity.MonitorDeviceName,
            window.Gridfinity.MonitorEdidHash,
            _monitors);

        if (monitor is null)
            return;

        var physicalRect = ScreenCoordinateService.FromNormalized(
            window.Gridfinity.NormalizedBounds,
            monitor.WorkingArea,
            ScreenCoordinateService.DefaultMinGridfinityWidth * monitor.DpiScale,
            ScreenCoordinateService.DefaultMinGridfinityHeight * monitor.DpiScale);

        window.ApplyPhysicalScreenRect(physicalRect, monitor.DpiScale);
    }

    private void ApplyThemeAndAccent()
    {
        IsDarkTheme = Config.ThemeMode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => !DwmBackdropService.IsSystemLightTheme()
        };

        var appTheme = IsDarkTheme ? ApplicationTheme.Dark : ApplicationTheme.Light;
        ApplicationThemeManager.Apply(appTheme, WindowBackdropType.Mica, updateAccent: false);

        EffectiveAccentColor = Config.SyncWindowsAccent
            ? DwmBackdropService.GetWindowsAccentColor()
            : ParseColorOrDefault(Config.CustomAccentHex, Color.FromRgb(0x00, 0x78, 0xD4));

        ApplicationAccentColorManager.Apply(EffectiveAccentColor, appTheme, false, false);

        if (_settingsWindow is not null && _settingsWindow.IsLoaded)
            DwmBackdropService.ApplyBackdrop(_settingsWindow, BackdropMaterial.Mica, IsDarkTheme, metroSmallCorners: false);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            _monitors = MonitorService.GetMonitors();
            var topologyKey = ScreenCoordinateService.ComputeTopologyKey(_monitors);

            if (Config.MonitorProfiles.TryGetValue(topologyKey, out var snapshots))
            {
                foreach (var snap in snapshots)
                {
                    var gridfinity = Config.Gridfinities.FirstOrDefault(g => g.Id == snap.GridfinityId);
                    if (gridfinity is not null)
                    {
                        gridfinity.MonitorDeviceName = snap.MonitorDeviceName;
                        gridfinity.MonitorEdidHash = snap.MonitorEdidHash;
                        gridfinity.NormalizedBounds = snap.NormalizedBounds;
                    }
                }
            }

            foreach (var gw in _gridfinityWindows)
                PositionGridfinityOnBestMonitor(gw);

            _quickHideWindow?.PositionFromConfig(_monitors);
            StateChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Application.Current.Dispatcher.BeginInvoke(SaveAndApplyTheme);
    }

    private void SaveTopologyProfile()
    {
        var key = ScreenCoordinateService.ComputeTopologyKey(_monitors);
        Config.MonitorProfiles[key] = Config.Gridfinities.Select(g => new GridfinityLayoutSnapshot
        {
            GridfinityId = g.Id,
            MonitorDeviceName = g.MonitorDeviceName,
            MonitorEdidHash = g.MonitorEdidHash,
            NormalizedBounds = g.NormalizedBounds
        }).ToList();
    }

    public static Color ParseColorOrDefault(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;
        if (ColorHex.TryParse(hex, out var parsed))
            return Color.FromArgb(parsed.A, parsed.R, parsed.G, parsed.B);
        // Legacy fallback: Settings accepts free text, so keep WPF's named-colour parsing (e.g. "Red").
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _hotkeyService.Dispose();
        _desktopDoubleClickService.Dispose();
        _trayService?.Dispose();

        foreach (var gw in _gridfinityWindows.ToList())
            gw.Close();
        _gridfinityWindows.Clear();

        _quickHideWindow?.Close();
        _settingsWindow?.AllowRealClose();
        _settingsWindow?.Close();
    }
}
