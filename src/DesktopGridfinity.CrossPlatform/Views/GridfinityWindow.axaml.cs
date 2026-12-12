using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Services;
using DesktopGridfinity.CrossPlatform.ViewModels;
using DesktopGridfinity.CrossPlatform.Views.Dialogs;

namespace DesktopGridfinity.CrossPlatform.Views;

/// <summary>
/// One Gridfinity panel. Layout rules live in Core (via <see cref="AppCoordinator"/>); this class only turns pointer
/// input into moves, resizes, drops and menus, and applies the placements it gets back.
/// </summary>
public partial class GridfinityWindow : Window
{
    private const double RolledUpHeight = 36;

    private readonly AppCoordinator _coordinator;
    private readonly DispatcherTimer _commitTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private bool _applyingPlacement;
    private bool _opened;
    private bool _userMoving;

    public GridfinityWindow() : this(null!, null!) { } // designer only

    public GridfinityWindow(AppCoordinator coordinator, GridfinityViewModel viewModel)
    {
        _coordinator = coordinator;
        ViewModel = viewModel;
        AvaloniaXamlLoader.Load(this);
        if (viewModel is null) return;

        DataContext = viewModel;
        ApplyPalette();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.RepositionRequested += (_, _) => ApplyInitialPlacement();

        _commitTimer.Tick += (_, _) => { _commitTimer.Stop(); CommitBounds(); };

        PositionChanged += (_, _) => ScheduleCommit();
        Resized += (_, _) => ScheduleCommit();
        Opened += OnOpened;
        Closed += (_, _) => viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => ShowDropOverlay(false));
        AddHandler(DragDrop.DropEvent, OnDrop);

        this.FindControl<ScrollViewer>("TilesScroller")!.SizeChanged += (_, e) => viewModel.SetViewportWidth(e.NewSize.Width - 8);

        // Place before the first Show so the window manager does not pick its own spot.
        ApplyInitialPlacement();
    }

    public GridfinityViewModel ViewModel { get; }

    private void OnOpened(object? sender, EventArgs e)
    {
        _coordinator.Platform.ConfigureDesktopWindow(this);
        ApplyInitialPlacement();
        DispatcherTimer.RunOnce(ApplyInitialPlacement, TimeSpan.FromMilliseconds(250));
        _opened = true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(GridfinityViewModel.Palette):
                ApplyPalette();
                break;
            case nameof(GridfinityViewModel.IsRolledUp):
                if (ViewModel.IsRolledUp)
                    WithPlacementGuard(() => Height = RolledUpHeight);
                else
                    ApplyInitialPlacement();
                break;
        }
    }

    private void ApplyPalette()
    {
        PaletteBrushes.Apply(Resources, ViewModel.Palette);
        var resolved = AppearanceResolver.Resolve(_coordinator.Config, ViewModel.Model);
        TransparencyLevelHint = BackdropMapper.ToHints(resolved.Backdrop, _coordinator.Platform.Capabilities);
    }

    // ---- Placement -------------------------------------------------------------------------------------------

    private void ApplyInitialPlacement()
    {
        var placement = _coordinator.InitialPlacementFor(ViewModel);
        if (placement is not null)
            ApplyPlacement(placement);
    }

    private void ApplyPlacement(Placement placement)
    {
        var scale = placement.Monitor.DpiScale > 0 ? placement.Monitor.DpiScale : 1.0;
        var r = placement.PhysicalRect;
        WithPlacementGuard(() =>
        {
            Position = new PixelPoint((int)Math.Round(r.Left), (int)Math.Round(r.Top));
            Width = r.Width / scale;
            Height = ViewModel.IsRolledUp ? RolledUpHeight : r.Height / scale;
        });
        ViewModel.PhysicalBounds = CurrentPhysicalBounds();
    }

    private void WithPlacementGuard(Action apply)
    {
        _applyingPlacement = true;
        try { apply(); }
        finally { Dispatcher.UIThread.Post(() => _applyingPlacement = false, DispatcherPriority.Background); }
    }

    private ScreenRect CurrentPhysicalBounds()
    {
        var scale = DesktopScaling > 0 ? DesktopScaling : 1.0;
        return new ScreenRect(Position.X, Position.Y, Bounds.Width * scale, Bounds.Height * scale);
    }

    /// <summary>
    /// Moves and resizes are committed once they settle: X11 and macOS window managers run the drag themselves and
    /// report only position/size changes, so a short quiet period stands in for "mouse released".
    /// </summary>
    private void ScheduleCommit()
    {
        // Only moves and resizes the user started are snapped and saved; a window manager nudging the window
        // (initial placement, workspace changes) must not rewrite the stored layout.
        if (!_opened || _applyingPlacement || !_userMoving) return;
        _commitTimer.Stop();
        _commitTimer.Start();
    }

    private void CommitBounds()
    {
        _userMoving = false;
        var placement = _coordinator.OnWindowMoveOrResizeCompleted(ViewModel, CurrentPhysicalBounds());
        if (placement is not null)
            ApplyPlacement(placement);
    }

    private PointerPressedEventArgs? _headerPress;
    private Point _headerPressPoint;

    /// <summary>
    /// The move starts only once the pointer travels a few pixels: starting it on press hands the pointer to the
    /// window manager at once (X11), and a double-click to rename would never arrive.
    /// </summary>
    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _headerPress = null;
        if (ViewModel.IsLocked || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.ClickCount > 1)
            return;
        if (e.Source is Visual v && v.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;
        _headerPress = e;
        _headerPressPoint = e.GetPosition(this);
    }

    private void OnHeaderPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_headerPress is null) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _headerPress = null; return; }
        var delta = e.GetPosition(this) - _headerPressPoint;
        if (Math.Abs(delta.X) < 4 && Math.Abs(delta.Y) < 4) return;

        var press = _headerPress;
        _headerPress = null;
        _userMoving = true;
        BeginMoveDrag(press);
    }

    private void OnHeaderPointerReleased(object? sender, PointerReleasedEventArgs e) => _headerPress = null;

    private void OnResizePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { Tag: string tag } && Enum.TryParse<WindowEdge>(tag, out var edge) &&
            e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _userMoving = true;
            BeginResizeDrag(edge, e);
            e.Handled = true;
        }
    }

    // ---- Header, tabs and menus ------------------------------------------------------------------------------

    private async void OnHeaderDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual v && v.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
        await RenameGridfinityAsync();
    }

    private async Task RenameGridfinityAsync()
    {
        var title = await TextPromptDialog.AskAsync(this, "Rename Gridfinity", "Name:", ViewModel.Title);
        if (title is not null) ViewModel.Title = title;
    }

    private void OnMenuClick(object? sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item("Rename…", async () => await RenameGridfinityAsync()));
        menu.Items.Add(Item("New tab", () => ViewModel.AddTabCommand.Execute(null)));
        menu.Items.Add(new Separator());
        foreach (var tabItem in TabMenuItems(ViewModel.Tabs.First(t => t.IsSelected)))
            menu.Items.Add(tabItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(ViewModel.Model.IsLocked ? "Unlock position" : "Lock position", () => ViewModel.ToggleLockCommand.Execute(null),
            enabled: !_coordinator.Config.LockAllGridfinities));
        menu.Items.Add(Item("New Gridfinity", () => _coordinator.CreateNewGridfinity()));
        menu.Items.Add(Item("Settings…", () => (Application.Current as App)?.ShowSettings()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Delete Gridfinity…", async () => await DeleteAsync()));
        menu.Open((Control)sender!);
    }

    private void OnTabContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: TabViewModel tab } control) return;
        var menu = new ContextMenu();
        foreach (var item in TabMenuItems(tab)) menu.Items.Add(item);
        menu.Open(control);
        e.Handled = true;
    }

    private async void OnTabDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: TabViewModel tab }) await RenameTabAsync(tab);
    }

    private IEnumerable<Control> TabMenuItems(TabViewModel tab)
    {
        yield return Item("Rename tab…", async () => await RenameTabAsync(tab));
        yield return Item(tab.IsPortal ? "Change linked folder…" : "Link tab to folder…", async () => await LinkFolderAsync(tab));
        if (tab.IsPortal)
            yield return Item("Unlink folder", () => ViewModel.LinkTabToFolder(tab, null));
        yield return Item("Remove tab", () => ViewModel.RemoveTab(tab), enabled: ViewModel.CanRemoveTab);
    }

    private async Task RenameTabAsync(TabViewModel tab)
    {
        var title = await TextPromptDialog.AskAsync(this, "Rename tab", "Tab name:", tab.Title);
        if (title is not null) ViewModel.RenameTab(tab, title);
    }

    private async void OnLinkFolderClick(object? sender, RoutedEventArgs e) =>
        await LinkFolderAsync(ViewModel.Tabs.First(t => t.IsSelected));

    private async Task LinkFolderAsync(TabViewModel tab)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Link tab to folder",
            AllowMultiple = false
        });
        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (path is not null) ViewModel.LinkTabToFolder(tab, path);
    }

    private async Task DeleteAsync()
    {
        var moved = DesktopItemTransferService.GetMovedDesktopItems(ViewModel.Model);
        if (moved.Count > 0)
        {
            var choice = await ChoiceDialog.AskAsync(this, "Delete Gridfinity",
                $"'{ViewModel.Title}' contains {moved.Count} item(s) moved off your Desktop.\nRestore them to your Desktop before deleting this panel?",
                ["Restore and delete", "Delete, keep files", "Cancel"]);
            if (choice is 0 or 1) _coordinator.Delete(ViewModel, restoreMovedItems: choice == 0);
        }
        else if (await ChoiceDialog.AskAsync(this, "Delete Gridfinity", $"Delete Gridfinity '{ViewModel.Title}'?", ["Delete", "Cancel"]) == 0)
        {
            _coordinator.Delete(ViewModel, restoreMovedItems: false);
        }
    }

    // ---- Tiles ----------------------------------------------------------------------------------------------

    private void OnTileTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: ItemTileViewModel tile }) ViewModel.Items.Select(tile);
    }

    private void OnTileDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: ItemTileViewModel tile }) ViewModel.Launch(tile);
    }

    private void OnTileContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: ItemTileViewModel tile } control) return;
        ViewModel.Items.Select(tile);

        var menu = new ContextMenu();
        menu.Items.Add(Item("Open", () => ViewModel.Launch(tile)));
        menu.Items.Add(Item(RevealLabel(), () => ViewModel.Reveal(tile)));
        if (tile.CanRestore)
            menu.Items.Add(Item("Restore to Desktop", () => ViewModel.RestoreItemToDesktop(tile)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Change icon…", async () => await ChangeIconAsync(tile)));
        if (tile.HasCustomIcon)
            menu.Items.Add(Item("Reset icon", () => ViewModel.SetCustomIcon(tile, null)));
        if (tile.CanRemove)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Remove from Gridfinity", () => ViewModel.RemoveItem(tile)));
        }

        menu.Open(control);
        e.Handled = true;
    }

    private static string RevealLabel() => HostOsInfo.Current switch
    {
        HostOs.MacOS => "Show in Finder",
        HostOs.Linux => "Show in Files",
        _ => "Show in folder"
    };

    private async Task ChangeIconAsync(ItemTileViewModel tile)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose an icon",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Images") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.svg", "*.ico", "*.icns"] }]
        });
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is not null) ViewModel.SetCustomIcon(tile, path);
    }

    // ---- Drag & drop ----------------------------------------------------------------------------------------

#pragma warning disable CS0618 // IDataObject-based DragEventArgs.Data is still the portable route in 11.3
    private static IReadOnlyList<string> LocalPaths(DragEventArgs e) =>
        e.Data.GetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList() ?? [];

    private bool CanAccept(DragEventArgs e) => e.Data.Contains(DataFormats.Files) && !ViewModel.IsRolledUp;

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        e.DragEffects = DropEffectRules.ForSource(e.DragEffects, CanAccept(e));
        ShowDropOverlay(e.DragEffects != DragDropEffects.None);
    }

    private void OnDragOver(object? sender, DragEventArgs e) =>
        e.DragEffects = DropEffectRules.ForSource(e.DragEffects, CanAccept(e));
#pragma warning restore CS0618

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.DragEffects = DropEffectRules.ForSource(e.DragEffects, canAccept: true);
        ShowDropOverlay(false);
        var paths = LocalPaths(e);
        if (paths.Count == 0) return;
        await ViewModel.DropAsync(paths, count => ChoiceDialog.AskMoveOrCopyAsync(this, count));
    }

    private void ShowDropOverlay(bool show) => this.FindControl<Panel>("DropOverlay")!.Opacity = show ? 1 : 0;

    private static MenuItem Item(string header, Action onClick, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += (_, _) => onClick();
        return item;
    }
}
