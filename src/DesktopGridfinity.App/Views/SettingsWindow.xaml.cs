using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DesktopGridfinity.App.Services;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.Interop;
using Wpf.Ui.Controls;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace DesktopGridfinity.App.Views;

public partial class SettingsWindow : FluentWindow
{
    private readonly GridfinityCoordinator _coordinator;
    private bool _allowClose;
    private bool _isBinding;
    private bool _isRecordingHotkey;

    public SettingsWindow(GridfinityCoordinator coordinator)
    {
        _coordinator = coordinator;
        InitializeComponent();

        ThemeModeCombo.ItemsSource = Enum.GetValues<AppThemeMode>();
        BackdropCombo.ItemsSource = Enum.GetValues<BackdropMaterial>();
        BackgroundStyleCombo.ItemsSource = Enum.GetValues<BackgroundStyleMode>();
        IconSizeCombo.ItemsSource = Enum.GetValues<IconSizeMode>();
        ThemePresetCombo.ItemsSource = ThemePresets.All.Append(ThemePresets.FromWallpaper(new Rgba(0, 0, 0))).ToList();
        ThemePresetCombo.SelectedIndex = 0;

        ResizeEdgeCombo.ItemsSource = Enum.GetValues<ResizeEdge>();
        GridfinityBackdropCombo.ItemsSource = Enum.GetValues<BackdropMaterial>();
        GridfinityIconSizeCombo.ItemsSource = Enum.GetValues<IconSizeMode>();

        _coordinator.StateChanged += (_, _) => Dispatcher.BeginInvoke(RefreshAll);
    }

    public void AllowRealClose() => _allowClose = true;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    public void RefreshAll()
    {
        _isBinding = true;
        try
        {
            var cfg = _coordinator.Config;
            ThemeModeCombo.SelectedItem = cfg.ThemeMode;
            SyncAccentCheck.IsChecked = cfg.SyncWindowsAccent;
            CustomAccentBox.Text = cfg.CustomAccentHex;
            BackdropCombo.SelectedItem = cfg.GlobalBackdrop;
            OpacitySlider.Value = Math.Round(cfg.GlobalOpacity * 100);
            OpacityValueText.Text = $"{OpacitySlider.Value:0}%";
            BackgroundStyleCombo.SelectedItem = cfg.GlobalBackgroundStyle;
            PrimaryBgBox.Text = cfg.GlobalBackgroundColorHex;
            SecondaryBgBox.Text = cfg.GlobalGradientSecondaryHex;
            IconSizeCombo.SelectedItem = cfg.GlobalIconSize;

            PillVisibleCheck.IsChecked = cfg.QuickHideButton.IsVisible;
            PillStayOnTopCheck.IsChecked = cfg.QuickHideButton.StayOnTop;
            PillOpacitySlider.Value = Math.Round(cfg.QuickHideButton.Opacity * 100);
            PillOpacityText.Text = $"{PillOpacitySlider.Value:0}%";

            HotkeyEnabledCheck.IsChecked = cfg.QuickHideHotkey.Enabled;
            HotkeyDisplayText.Text = cfg.QuickHideHotkey.DisplayText;
            DoubleClickDesktopCheck.IsChecked = cfg.DoubleClickDesktopToHide;

            StartWithWindowsCheck.IsChecked = StartupRegistryService.IsEnabled();
            LockAllCheck.IsChecked = cfg.LockAllGridfinities;
            SnapEdgesCheck.IsChecked = cfg.SnapToEdges;
            SnapNeighborsCheck.IsChecked = cfg.SnapToNeighbors;

            VersionSummaryText.Text = $"DesktopGridfinity v{App.AppVersion} — Persistence & Runtime Info";
            AppTitleBar.Title = $"DesktopGridfinity v{App.AppVersion} — Settings & Personalization";
            ConfigPathText.Text = $"Atomic JSON Config: {_coordinator.ConfigFilePath} (.bak recovery enabled)";
            MonitorsSummaryText.Text = string.Join(
                Environment.NewLine,
                _coordinator.Monitors.Select(m =>
                    $"{(m.IsPrimary ? "[Primary] " : "")}{m.DeviceName} (ID {m.EdidHash}) · {m.WorkingArea.Width:0}x{m.WorkingArea.Height:0} px · {(m.DpiScale * 100):0}% DPI"));

            GridfinitySelectorCombo.ItemsSource = cfg.Gridfinities;
            GridfinitySelectorCombo.DisplayMemberPath = nameof(GridfinityConfig.Title);
            if (GridfinitySelectorCombo.SelectedItem is null && cfg.Gridfinities.Count > 0)
                GridfinitySelectorCombo.SelectedIndex = 0;

            LoadSelectedGridfinityFields();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void LoadSelectedGridfinityFields()
    {
        if (GridfinitySelectorCombo.SelectedItem is not GridfinityConfig g)
            return;

        ResizeEdgeCombo.SelectedItem = g.ActiveResizeEdge;
        GridfinityOverrideCheck.IsChecked = g.Appearance.OverrideGlobal;
        GridfinityBackdropCombo.SelectedItem = g.Appearance.Backdrop ?? _coordinator.Config.GlobalBackdrop;
        GridfinityOpacitySlider.Value = Math.Round((g.Appearance.Opacity ?? _coordinator.Config.GlobalOpacity) * 100);
        GridfinityOpacityValueText.Text = $"{GridfinityOpacitySlider.Value:0}%";
        GridfinityBgHexBox.Text = g.Appearance.BackgroundColorHex ?? _coordinator.Config.GlobalBackgroundColorHex;
        GridfinityIconSizeCombo.SelectedItem = g.Appearance.IconSize ?? _coordinator.Config.GlobalIconSize;
    }

    private void OnNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Wpf.Ui.Controls.Button btn || btn.Tag is not string tag)
            return;

        PaneAppearance.Visibility = tag == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        PaneGridfinities.Visibility = tag == "Gridfinities" ? Visibility.Visible : Visibility.Collapsed;
        PaneQuickHide.Visibility = tag == "QuickHide" ? Visibility.Visible : Visibility.Collapsed;
        PaneScreens.Visibility = tag == "Screens" ? Visibility.Visible : Visibility.Collapsed;

        NavAppearanceBtn.Appearance = tag == "Appearance" ? ControlAppearance.Primary : ControlAppearance.Secondary;
        NavGridfinitiesBtn.Appearance = tag == "Gridfinities" ? ControlAppearance.Primary : ControlAppearance.Secondary;
        NavQuickHideBtn.Appearance = tag == "QuickHide" ? ControlAppearance.Primary : ControlAppearance.Secondary;
        NavScreensBtn.Appearance = tag == "Screens" ? ControlAppearance.Primary : ControlAppearance.Secondary;
    }

    private void OnGlobalAppearanceChanged(object sender, RoutedEventArgs e)
    {
        if (_isBinding) return;

        var cfg = _coordinator.Config;
        if (ThemeModeCombo.SelectedItem is AppThemeMode theme) cfg.ThemeMode = theme;
        cfg.SyncWindowsAccent = SyncAccentCheck.IsChecked == true;
        cfg.CustomAccentHex = CustomAccentBox.Text.Trim();
        if (BackdropCombo.SelectedItem is BackdropMaterial mat) cfg.GlobalBackdrop = mat;
        if (BackgroundStyleCombo.SelectedItem is BackgroundStyleMode style) cfg.GlobalBackgroundStyle = style;
        cfg.GlobalBackgroundColorHex = PrimaryBgBox.Text.Trim();
        cfg.GlobalGradientSecondaryHex = SecondaryBgBox.Text.Trim();
        if (IconSizeCombo.SelectedItem is IconSizeMode iconMode) cfg.GlobalIconSize = iconMode;

        cfg.DoubleClickDesktopToHide = DoubleClickDesktopCheck.IsChecked == true;
        cfg.LockAllGridfinities = LockAllCheck.IsChecked == true;
        cfg.SnapToEdges = SnapEdgesCheck.IsChecked == true;
        cfg.SnapToNeighbors = SnapNeighborsCheck.IsChecked == true;

        _coordinator.SaveAndApplyTheme();
    }

    private async void OnApplyPresetClick(object sender, RoutedEventArgs e)
    {
        if (ThemePresetCombo.SelectedItem is not ThemePreset preset) return;
        PresetInfoBar.IsOpen = false;

        if (preset.Id == "wallpaper")
        {
            var path = WallpaperService.TryGetWallpaperPath();
            if (path is null)
            {
                ShowPresetInfo(InfoBarSeverity.Warning, "No wallpaper image found",
                    "Your desktop background is a solid colour, or Windows has no copy of the picture.");
                return;
            }

            Rgba dominant;
            ApplyPresetButton.IsEnabled = false;
            try
            {
                dominant = await Task.Run(() => ReadDominantColor(path));
            }
            catch (Exception ex)
            {
                App.LogException("MatchWallpaper", ex);
                ShowPresetInfo(InfoBarSeverity.Error, "Couldn't read the wallpaper image", $"{path}: {ex.Message}");
                return;
            }
            finally
            {
                ApplyPresetButton.IsEnabled = true;
            }

            preset = ThemePresets.FromWallpaper(dominant);
            ShowPresetInfo(InfoBarSeverity.Success, "Matched your wallpaper",
                $"Dominant colour {ColorHex.ToHex(dominant)}. Re-apply after changing your wallpaper or theme.");
        }

        ThemePresets.ApplyTo(_coordinator.Config, preset, _coordinator.IsDarkTheme);
        _coordinator.SaveAndApplyTheme(); // refreshes every Gridfinity window
        RefreshAll();
    }

    private void ShowPresetInfo(InfoBarSeverity severity, string title, string message)
    {
        PresetInfoBar.Severity = severity;
        PresetInfoBar.Title = title;
        PresetInfoBar.Message = message;
        PresetInfoBar.IsOpen = true;
    }

    /// <summary>Decodes the wallpaper scaled to 256 px wide and returns its dominant colour. Throws if the file cannot be decoded.</summary>
    private static Rgba ReadDominantColor(string path)
    {
        // A stream, not a Uri: Windows' cached copy has no file extension and paths may contain '#'.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(
            stream,
            System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        var scale = Math.Min(1.0, 256.0 / frame.PixelWidth);
        var scaled = new System.Windows.Media.Imaging.TransformedBitmap(frame, new System.Windows.Media.ScaleTransform(scale, scale));
        var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(scaled, System.Windows.Media.PixelFormats.Bgra32, null, 0);

        var width = bgra.PixelWidth;
        var height = bgra.PixelHeight;
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);
        return DominantColor.FromBgra32(pixels, width, height);
    }

    private void OnOpacitySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isBinding || OpacityValueText is null) return;
        OpacityValueText.Text = $"{e.NewValue:0}%";
        _coordinator.Config.GlobalOpacity = e.NewValue / 100.0;
        _coordinator.SaveAndApplyTheme();
    }

    private void OnAccentPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            _coordinator.Config.SyncWindowsAccent = false;
            _coordinator.Config.CustomAccentHex = hex;
            _coordinator.SaveAndApplyTheme();
            RefreshAll();
        }
    }

    private void OnSelectedGridfinityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isBinding) return;
        _isBinding = true;
        LoadSelectedGridfinityFields();
        _isBinding = false;
    }

    private void OnGridfinityOverrideChanged(object sender, RoutedEventArgs e)
    {
        if (_isBinding || GridfinitySelectorCombo.SelectedItem is not GridfinityConfig g)
            return;

        if (ResizeEdgeCombo.SelectedItem is ResizeEdge edge)
            g.ActiveResizeEdge = edge;

        g.Appearance.OverrideGlobal = GridfinityOverrideCheck.IsChecked == true;
        if (GridfinityBackdropCombo.SelectedItem is BackdropMaterial mat) g.Appearance.Backdrop = mat;
        g.Appearance.BackgroundColorHex = GridfinityBgHexBox.Text.Trim();
        if (GridfinityIconSizeCombo.SelectedItem is IconSizeMode iconSize) g.Appearance.IconSize = iconSize;

        _coordinator.SaveAndApplyTheme();
    }

    private void OnGridfinityOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isBinding || GridfinityOpacityValueText is null || GridfinitySelectorCombo.SelectedItem is not GridfinityConfig g)
            return;

        GridfinityOpacityValueText.Text = $"{e.NewValue:0}%";
        g.Appearance.OverrideGlobal = true;
        GridfinityOverrideCheck.IsChecked = true;
        g.Appearance.Opacity = e.NewValue / 100.0;
        _coordinator.SaveAndApplyTheme();
    }

    private void OnQuickHideSettingChanged(object sender, RoutedEventArgs e)
    {
        if (_isBinding) return;
        _coordinator.Config.QuickHideButton.IsVisible = PillVisibleCheck.IsChecked == true;
        _coordinator.Config.QuickHideButton.StayOnTop = PillStayOnTopCheck.IsChecked == true;
        _coordinator.SaveAndRefreshQuickHideButton();
    }

    private void OnPillOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isBinding || PillOpacityText is null) return;
        PillOpacityText.Text = $"{e.NewValue:0}%";
        _coordinator.Config.QuickHideButton.Opacity = e.NewValue / 100.0;
        _coordinator.SaveAndRefreshQuickHideButton();
    }

    private void OnResetPillPosClick(object sender, RoutedEventArgs e)
    {
        _coordinator.Config.QuickHideButton.NormalizedX = 0.91;
        _coordinator.Config.QuickHideButton.NormalizedY = 0.03;
        _coordinator.Config.QuickHideButton.IsVisible = true;
        _coordinator.SaveAndRefreshQuickHideButton();
    }

    private void OnHotkeyEnabledChanged(object sender, RoutedEventArgs e)
    {
        if (_isBinding) return;
        var updated = new GlobalHotkeyConfig
        {
            Enabled = HotkeyEnabledCheck.IsChecked == true,
            Modifiers = _coordinator.Config.QuickHideHotkey.Modifiers,
            VirtualKey = _coordinator.Config.QuickHideHotkey.VirtualKey,
            DisplayText = _coordinator.Config.QuickHideHotkey.DisplayText
        };
        _coordinator.UpdateHotkey(updated);
    }

    private void OnRecordHotkeyClick(object sender, RoutedEventArgs e)
    {
        _isRecordingHotkey = true;
        RecordHotkeyBtn.Content = "Press Key Combo...";
        HotkeyStatusText.Text = "Listening... Press any key with optional Ctrl / Alt / Shift / Win (Esc to cancel).";
        RecordHotkeyBtn.Focus();
    }

    private void OnRecordHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecordingHotkey)
            return;

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            _isRecordingHotkey = false;
            RecordHotkeyBtn.Content = "Record New Shortcut";
            HotkeyStatusText.Text = "Shortcut recording cancelled.";
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;

        var mods = HotkeyModifiers.None;
        var labels = new List<string>();
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { mods |= HotkeyModifiers.Control; labels.Add("Ctrl"); }
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) { mods |= HotkeyModifiers.Alt; labels.Add("Alt"); }
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) { mods |= HotkeyModifiers.Shift; labels.Add("Shift"); }
        if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) { mods |= HotkeyModifiers.Win; labels.Add("Win"); }

        if (mods == HotkeyModifiers.None && key is not (>= Key.F1 and <= Key.F24))
        {
            HotkeyStatusText.Text = "Please include at least one modifier (Ctrl, Alt, Shift, or Win), or use F1–F24.";
            return;
        }

        var vk = KeyInterop.VirtualKeyFromKey(key);
        labels.Add(key.ToString());
        var display = string.Join(" + ", labels);

        var candidate = new GlobalHotkeyConfig
        {
            Enabled = true,
            Modifiers = mods,
            VirtualKey = vk,
            DisplayText = display
        };

        _isRecordingHotkey = false;
        RecordHotkeyBtn.Content = "Record New Shortcut";

        if (_coordinator.UpdateHotkey(candidate))
        {
            HotkeyDisplayText.Text = display;
            HotkeyEnabledCheck.IsChecked = true;
            HotkeyStatusText.Text = $"Registered global shortcut: {display}";
        }
        else
        {
            HotkeyStatusText.Text = $"Windows rejected '{display}' (already reserved by another app). Try another combo.";
        }
    }

    private void OnStartupToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_isBinding) return;
        var enabled = StartWithWindowsCheck.IsChecked == true;
        StartupRegistryService.SetEnabled(enabled);
        _coordinator.Config.StartWithWindows = enabled;
        _coordinator.SaveConfig();
    }

    private void OnNewGridfinityClick(object sender, RoutedEventArgs e) => _coordinator.CreateNewGridfinity();
    private void OnToggleQuickHideNowClick(object sender, RoutedEventArgs e) => _coordinator.ToggleQuickHide();
    private void OnExitAppClick(object sender, RoutedEventArgs e) => _coordinator.ExitApplication();

    private void OnOpenConfigFolderClick(object sender, RoutedEventArgs e)
    {
        var dir = Path.GetDirectoryName(_coordinator.ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
    }

    private void OnOpenItemsFolderClick(object sender, RoutedEventArgs e)
    {
        var itemsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DesktopGridfinity",
            "Items");
        Directory.CreateDirectory(itemsDir);
        Process.Start(new ProcessStartInfo { FileName = itemsDir, UseShellExecute = true });
    }
}
