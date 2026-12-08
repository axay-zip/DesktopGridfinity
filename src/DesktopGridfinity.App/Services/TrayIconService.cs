using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using DesktopGridfinity.App.Services;
using Forms = System.Windows.Forms;

namespace DesktopGridfinity.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly GridfinityCoordinator _coordinator;
    private readonly ContextMenu _contextMenu;
    private readonly MenuItem _toggleHideItem;
    private readonly MenuItem _lockLayoutItem;
    private readonly MenuItem _togglePillItem;

    public TrayIconService(GridfinityCoordinator coordinator)
    {
        _coordinator = coordinator;

        _toggleHideItem = new MenuItem { Header = "Hide All Gridfinities" };
        _toggleHideItem.Click += (_, _) => _coordinator.ToggleQuickHide();

        _togglePillItem = new MenuItem { Header = "Show Persistent Quick-Hide Button", IsCheckable = true };
        _togglePillItem.Click += (_, _) =>
        {
            _coordinator.Config.QuickHideButton.IsVisible = _togglePillItem.IsChecked;
            _coordinator.SaveAndRefreshQuickHideButton();
        };

        _lockLayoutItem = new MenuItem { Header = "Lock All Gridfinities", IsCheckable = true };
        _lockLayoutItem.Click += (_, _) =>
        {
            _coordinator.Config.LockAllGridfinities = _lockLayoutItem.IsChecked;
            _coordinator.SaveAndApplyTheme();
        };

        var newGridfinityItem = new MenuItem { Header = "New Gridfinity" };
        newGridfinityItem.Click += (_, _) => _coordinator.CreateNewGridfinity();

        var openItemsFolder = new MenuItem { Header = "Open Stored Items Folder..." };
        openItemsFolder.Click += (_, _) =>
        {
            var itemsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DesktopGridfinity",
                "Items");
            Directory.CreateDirectory(itemsDir);
            Process.Start(new ProcessStartInfo { FileName = itemsDir, UseShellExecute = true });
        };

        var settingsItem = new MenuItem { Header = "Settings..." };
        settingsItem.Click += (_, _) => _coordinator.ShowSettings();

        var exitItem = new MenuItem { Header = "Exit DesktopGridfinity" };
        exitItem.Click += (_, _) => _coordinator.ExitApplication();

        _contextMenu = new ContextMenu { HasDropShadow = true };
        _contextMenu.Items.Add(_toggleHideItem);
        _contextMenu.Items.Add(_togglePillItem);
        _contextMenu.Items.Add(_lockLayoutItem);
        _contextMenu.Items.Add(new Separator());
        _contextMenu.Items.Add(newGridfinityItem);
        _contextMenu.Items.Add(openItemsFolder);
        _contextMenu.Items.Add(settingsItem);
        _contextMenu.Items.Add(new Separator());
        _contextMenu.Items.Add(exitItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = $"DesktopGridfinity v{App.AppVersion} — Desktop Organization",
            Icon = CreateMetroTrayIcon(),
            Visible = true
        };

        _notifyIcon.MouseUp += OnTrayMouseUp;
        _notifyIcon.DoubleClick += (_, _) => _coordinator.ShowSettings();
    }

    private void OnTrayMouseUp(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button != Forms.MouseButtons.Right)
            return;

        UpdateMenuState();
        _contextMenu.IsOpen = true;
    }

    public void UpdateMenuState()
    {
        var cfg = _coordinator.Config;
        var hotkey = cfg.QuickHideHotkey.Enabled ? $" ({cfg.QuickHideHotkey.DisplayText})" : string.Empty;
        _toggleHideItem.Header = (cfg.AreGridfinitiesHidden ? "Show All Gridfinities" : "Hide All Gridfinities") + hotkey;
        _lockLayoutItem.IsChecked = cfg.LockAllGridfinities;
        _togglePillItem.IsChecked = cfg.QuickHideButton.IsVisible;
    }

    private static System.Drawing.Icon CreateMetroTrayIcon()
    {
        using var bmp = new System.Drawing.Bitmap(32, 32);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.Clear(System.Drawing.Color.Transparent);

        using var accentBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 0, 120, 212));
        using var tileBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(245, 240, 246, 255));
        using var borderPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(220, 15, 23, 42), 1f);

        g.FillRectangle(accentBrush, 2, 2, 13, 13);
        g.FillRectangle(tileBrush, 17, 2, 13, 13);
        g.FillRectangle(tileBrush, 2, 17, 13, 13);
        g.FillRectangle(accentBrush, 17, 17, 13, 13);

        g.DrawRectangle(borderPen, 2, 2, 13, 13);
        g.DrawRectangle(borderPen, 17, 2, 13, 13);
        g.DrawRectangle(borderPen, 2, 17, 13, 13);
        g.DrawRectangle(borderPen, 17, 17, 13, 13);

        var hIcon = bmp.GetHicon();
        try
        {
            using var tempIcon = System.Drawing.Icon.FromHandle(hIcon);
            return (System.Drawing.Icon)tempIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.MouseUp -= OnTrayMouseUp;
        _notifyIcon.Dispose();
    }
}
