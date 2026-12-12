using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.Views;

/// <summary>The floating Show/Hide pill. Its position is stored as a fraction of the primary screen's working area.</summary>
public partial class QuickHideWindow : Window
{
    private readonly AppCoordinator _coordinator;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private bool _userMoving;

    public QuickHideWindow() : this(null!) { } // designer only

    public QuickHideWindow(AppCoordinator coordinator)
    {
        _coordinator = coordinator;
        AvaloniaXamlLoader.Load(this);
        if (coordinator is null) return;

        DataContext = coordinator.QuickHide;
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _userMoving = false; SavePosition(); };
        PlaceFromConfig(); // before Show, so the window manager keeps this spot
        Opened += (_, _) =>
        {
            PlaceFromConfig();
            // Some window managers place a new window themselves just after it maps; put the pill back once more.
            DispatcherTimer.RunOnce(PlaceFromConfig, TimeSpan.FromMilliseconds(250));
        };
        // Only a move the user started is saved, never one the window manager made.
        PositionChanged += (_, _) => { if (_userMoving) { _saveTimer.Stop(); _saveTimer.Start(); } };
    }

    private void OnGripPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _userMoving = true;
        BeginMoveDrag(e);
    }

    private PixelRect? WorkingArea() => (Screens.Primary ?? Screens.All.FirstOrDefault())?.WorkingArea;

    private void PlaceFromConfig()
    {
        if (WorkingArea() is not { } wa) return;
        var cfg = _coordinator.Config.QuickHideButton;
        var x = wa.X + (int)Math.Round(Math.Clamp(cfg.NormalizedX, 0, 1) * wa.Width);
        var y = wa.Y + (int)Math.Round(Math.Clamp(cfg.NormalizedY, 0, 1) * wa.Height);
        // Before the first layout the size is unknown: assume the pill's usual size.
        var w = (int)Math.Ceiling((Bounds.Width > 0 ? Bounds.Width : 90) * DesktopScaling);
        var h = (int)Math.Ceiling((Bounds.Height > 0 ? Bounds.Height : 40) * DesktopScaling);
        Position = new PixelPoint(Math.Clamp(x, wa.X, Math.Max(wa.X, wa.Right - w)), Math.Clamp(y, wa.Y, Math.Max(wa.Y, wa.Bottom - h)));
    }

    private void SavePosition()
    {
        if (WorkingArea() is not { } wa || wa.Width <= 0 || wa.Height <= 0) return;
        var cfg = _coordinator.Config.QuickHideButton;
        cfg.NormalizedX = Math.Clamp((Position.X - wa.X) / (double)wa.Width, 0, 1);
        cfg.NormalizedY = Math.Clamp((Position.Y - wa.Y) / (double)wa.Height, 0, 1);
        _coordinator.Save();
    }
}
