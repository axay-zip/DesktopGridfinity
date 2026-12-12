using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DesktopGridfinity.App.Services;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Interop;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace DesktopGridfinity.App.Views;

public partial class QuickHideButtonWindow : Window
{
    private readonly GridfinityCoordinator _coordinator;
    private bool _isMouseDown;
    private bool _isDragging;
    private Point _dragStartScreen;
    private Point _windowStartPosPhysical;

    public QuickHideButtonWindow(GridfinityCoordinator coordinator)
    {
        _coordinator = coordinator;
        InitializeComponent();

        SourceInitialized += (_, _) =>
        {
            DesktopWindowPinningService.ConfigureDesktopWindow(
                this,
                getAllowedResizeEdge: () => null,
                shouldPinToBottom: () => !_coordinator.Config.QuickHideButton.StayOnTop);
            RefreshVisualState();
        };
    }

    public void PositionFromConfig(IReadOnlyList<MonitorDescriptor> monitors)
    {
        var cfg = _coordinator.Config.QuickHideButton;
        var monitor = ScreenCoordinateService.FindBestMonitor(cfg.MonitorDeviceName, null, monitors);
        if (monitor is null)
            return;

        var x = monitor.WorkingArea.Left + (Math.Clamp(cfg.NormalizedX, 0.0, 0.95) * monitor.WorkingArea.Width);
        var y = monitor.WorkingArea.Top + (Math.Clamp(cfg.NormalizedY, 0.0, 0.95) * monitor.WorkingArea.Height);
        x = Math.Clamp(x, monitor.WorkingArea.Left, monitor.WorkingArea.Right - (150 * monitor.DpiScale));
        y = Math.Clamp(y, monitor.WorkingArea.Top, monitor.WorkingArea.Bottom - (40 * monitor.DpiScale));
        DesktopWindowPinningService.SetWindowPositionPhysical(this, x, y);
    }

    public void RefreshVisualState()
    {
        var cfg = _coordinator.Config;
        var pillCfg = cfg.QuickHideButton;
        DesktopWindowPinningService.ApplyTopmostState(this, pillCfg.StayOnTop);
        PillBorder.Opacity = Math.Clamp(pillCfg.Opacity, 0.25, 1.0);

        var isDark = _coordinator.IsDarkTheme;
        var accent = _coordinator.EffectiveAccentColor;

        DwmBackdropService.ApplyBackdrop(this, cfg.GlobalBackdrop, isDark, metroSmallCorners: false);

        var isDwmBackdrop = cfg.GlobalBackdrop is BackdropMaterial.Mica or BackdropMaterial.Acrylic or BackdropMaterial.Tabbed;
        var bgAlpha = isDwmBackdrop ? (byte)130 : (byte)228;

        var bgColor = isDark
            ? Color.FromArgb(bgAlpha, 24, 29, 38)
            : Color.FromArgb(bgAlpha, 246, 249, 253);
        var fgColor = isDark ? Colors.White : Color.FromRgb(20, 24, 31);
        var borderColor = isDark
            ? Color.FromArgb(64, 255, 255, 255)
            : Color.FromArgb(48, 15, 23, 42);

        PillBorder.Background = new SolidColorBrush(bgColor);
        PillBorder.BorderBrush = new SolidColorBrush(borderColor);
        AccentStrip.Background = new SolidColorBrush(accent);
        EyeIcon.Foreground = new SolidColorBrush(cfg.AreGridfinitiesHidden ? accent : fgColor);
        EyeIcon.Symbol = cfg.AreGridfinitiesHidden ? SymbolRegular.EyeOff24 : SymbolRegular.Eye24;
        LabelText.Foreground = new SolidColorBrush(fgColor);
        LabelText.Text = cfg.AreGridfinitiesHidden ? "Show Gridfinity" : "Hide Gridfinity";

        var shortcutHint = cfg.QuickHideHotkey.Enabled
            ? $" ({cfg.QuickHideHotkey.DisplayText})"
            : string.Empty;
        PillBorder.ToolTip = $"Click to {(cfg.AreGridfinitiesHidden ? "restore" : "hide")} all desktop Gridfinity panels{shortcutHint}. Drag to reposition.";
    }

    private void OnPillMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isMouseDown = true;
        _isDragging = false;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        var rect = DesktopWindowPinningService.GetWindowBoundsPhysical(this);
        _windowStartPosPhysical = new Point(rect.Left, rect.Top);
        PillBorder.CaptureMouse();
    }

    private void OnPillMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isMouseDown || e.LeftButton != MouseButtonState.Pressed)
            return;

        var current = PointToScreen(e.GetPosition(this));
        var dx = current.X - _dragStartScreen.X;
        var dy = current.Y - _dragStartScreen.Y;

        if (!_isDragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
            _isDragging = true;

        if (_isDragging)
        {
            DesktopWindowPinningService.SetWindowPositionPhysical(
                this,
                _windowStartPosPhysical.X + dx,
                _windowStartPosPhysical.Y + dy);
        }
    }

    private void OnPillMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isMouseDown)
            return;

        _isMouseDown = false;
        PillBorder.ReleaseMouseCapture();

        if (_isDragging)
            SavePillPosition();
        else
            _coordinator.ToggleQuickHide();
    }

    private void OnPillRightClick(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();

        var stayOnTopItem = new MenuItem
        {
            Header = "Always on Top",
            IsCheckable = true,
            IsChecked = _coordinator.Config.QuickHideButton.StayOnTop
        };
        stayOnTopItem.Click += (_, _) =>
        {
            _coordinator.Config.QuickHideButton.StayOnTop = stayOnTopItem.IsChecked;
            _coordinator.SaveAndRefreshQuickHideButton();
        };

        var settingsItem = new MenuItem { Header = "Open Settings..." };
        settingsItem.Click += (_, _) => _coordinator.ShowSettings();

        var hidePillItem = new MenuItem { Header = "Hide This Button (Re-enable in Tray/Settings)" };
        hidePillItem.Click += (_, _) =>
        {
            _coordinator.Config.QuickHideButton.IsVisible = false;
            _coordinator.SaveAndRefreshQuickHideButton();
        };

        menu.Items.Add(stayOnTopItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(hidePillItem);
        menu.IsOpen = true;
    }

    private void SavePillPosition()
    {
        var monitors = MonitorService.GetMonitors();
        var rect = DesktopWindowPinningService.GetWindowBoundsPhysical(this);
        var center = new Point(rect.Left + (rect.Width / 2.0), rect.Top + (rect.Height / 2.0));
        var monitor = monitors.FirstOrDefault(m =>
            center.X >= m.WorkingArea.Left && center.X <= m.WorkingArea.Right &&
            center.Y >= m.WorkingArea.Top && center.Y <= m.WorkingArea.Bottom)
            ?? monitors.FirstOrDefault();

        if (monitor is null)
            return;

        _coordinator.Config.QuickHideButton.MonitorDeviceName = monitor.DeviceName;
        _coordinator.Config.QuickHideButton.NormalizedX = Math.Clamp((rect.Left - monitor.WorkingArea.Left) / monitor.WorkingArea.Width, 0.0, 0.95);
        _coordinator.Config.QuickHideButton.NormalizedY = Math.Clamp((rect.Top - monitor.WorkingArea.Top) / monitor.WorkingArea.Height, 0.0, 0.95);
        _coordinator.SaveConfig();
    }
}
