using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.Core.Services;
using DesktopGridfinity.Core.Theming;
using DesktopGridfinity.CrossPlatform.Services;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

public enum DropOutcome
{
    Cancelled,
    AddedToTab,
    CopiedIntoPortal,
    MovedIntoPortal
}

/// <summary>One Gridfinity window: its tabs, tiles, palette and the actions on them.</summary>
public sealed partial class GridfinityViewModel : ObservableObject
{
    private readonly AppCoordinator _coordinator;
    private double _viewportWidth = 300;

    public GridfinityViewModel(AppCoordinator coordinator, GridfinityConfig model)
    {
        _coordinator = coordinator;
        Model = model;
        isRolledUp = model.IsRolledUp;
        Items = new ItemsPanelViewModel(action => Dispatcher.UIThread.Post(action));
        palette = BuildPalette();
        RebuildTabs();
    }

    public GridfinityConfig Model { get; }

    public ObservableCollection<TabViewModel> Tabs { get; } = [];

    public ItemsPanelViewModel Items { get; }

    public GridfinityTab ActiveTab => Model.Tabs.FirstOrDefault(t => t.Id == Model.ActiveTabId) ?? Model.Tabs[0];

    public bool IsActiveTabPortal => !string.IsNullOrWhiteSpace(ActiveTab.FolderPortalPath);

    public bool IsLocked => _coordinator.Config.LockAllGridfinities || Model.IsLocked;

    public bool IsEmpty => Items.IsEmpty;

    public string EmptyText => IsActiveTabPortal ? "This folder is empty" : "Drag files, folders or shortcuts here";

    public string DropText => IsActiveTabPortal
        ? $"Drop into {Path.GetFileName(ActiveTab.FolderPortalPath!.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}"
        : $"Drop to add to {ActiveTab.Title}";

    /// <summary>Resize edges are shown only while the panel is unlocked and expanded.</summary>
    public bool ShowResizeHandles => !IsLocked && !IsRolledUp;

    /// <summary>The last on-screen bounds in physical pixels, reported by the window (used as a snap neighbour).</summary>
    public ScreenRect? PhysicalBounds { get; set; }

    /// <summary>Raised when the window should re-read its placement (screens changed, profile applied).</summary>
    public event EventHandler? RepositionRequested;

    /// <summary>Raised after tiles were reloaded (tab switch, drop, folder change).</summary>
    public event EventHandler? ItemsReloaded;

    public string Title
    {
        get => Model.Title;
        set
        {
            var title = string.IsNullOrWhiteSpace(value) ? Model.Title : value.Trim();
            if (title == Model.Title) return;
            Model.Title = title;
            OnPropertyChanged();
            _coordinator.Save();
        }
    }

    [ObservableProperty]
    private GridfinityPalette palette;

    [ObservableProperty]
    private bool isRolledUp;

    partial void OnIsRolledUpChanged(bool value)
    {
        if (Model.IsRolledUp == value) return;
        Model.IsRolledUp = value;
        OnPropertyChanged(nameof(ShowResizeHandles));
        _coordinator.Save();
    }

    [RelayCommand]
    private void SelectTab(TabViewModel? tab)
    {
        if (tab is null || ReferenceEquals(tab.Tab, ActiveTab)) return;
        Model.ActiveTabId = tab.Tab.Id;
        foreach (var t in Tabs) t.IsSelected = ReferenceEquals(t, tab);
        _coordinator.Save();
        ReloadItems();
    }

    [RelayCommand]
    private void AddTab()
    {
        var tab = new GridfinityTab { Title = $"Tab {Model.Tabs.Count + 1}" };
        Model.Tabs.Add(tab);
        Model.ActiveTabId = tab.Id;
        _coordinator.Save();
        RebuildTabs();
    }

    [RelayCommand]
    private void ToggleRollUp() => IsRolledUp = !IsRolledUp;

    [RelayCommand]
    private void ToggleLock()
    {
        Model.IsLocked = !Model.IsLocked;
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(ShowResizeHandles));
        _coordinator.Save();
    }

    public void RenameTab(TabViewModel tab, string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        tab.Tab.Title = title.Trim();
        tab.Refresh();
        _coordinator.Save();
    }

    public bool CanRemoveTab => Model.Tabs.Count > 1;

    public void RemoveTab(TabViewModel tab)
    {
        if (Model.Tabs.Count <= 1) return;
        var wasActive = ReferenceEquals(tab.Tab, ActiveTab);
        Model.Tabs.Remove(tab.Tab);
        if (wasActive)
            Model.ActiveTabId = Model.Tabs[0].Id;
        _coordinator.Save();
        RebuildTabs();
    }

    public void LinkTabToFolder(TabViewModel tab, string? folder)
    {
        tab.Tab.FolderPortalPath = string.IsNullOrWhiteSpace(folder) ? null : folder;
        if (tab.Tab.FolderPortalPath is not null && (tab.Tab.Title is "General" or "Shortcuts" || tab.Tab.Title.StartsWith("Tab ", StringComparison.Ordinal)))
            tab.Tab.Title = Path.GetFileName(folder!.TrimEnd('/', '\\')) is { Length: > 0 } name ? name : tab.Tab.Title;
        tab.Refresh();
        _coordinator.Save();
        if (ReferenceEquals(tab.Tab, ActiveTab))
            ReloadItems();
    }

    public void SetViewportWidth(double width)
    {
        if (width <= 0 || Math.Abs(width - _viewportWidth) < 0.5) return;
        _viewportWidth = width;
        Items.Relayout(width);
    }

    public void Launch(ItemTileViewModel tile) => _coordinator.Platform.Launch(tile.Item);

    public void Reveal(ItemTileViewModel tile) => _coordinator.Platform.Reveal(tile.Item.TargetPath);

    public void RemoveItem(ItemTileViewModel tile)
    {
        if (!tile.CanRemove) return;
        ActiveTab.Items.Remove(tile.Item);
        _coordinator.Save();
        ReloadItems();
    }

    public void RestoreItemToDesktop(ItemTileViewModel tile)
    {
        if (!DesktopItemTransferService.TryRestoreToDesktop(tile.Item)) return;
        ActiveTab.Items.Remove(tile.Item);
        _coordinator.Save();
        ReloadItems();
    }

    public void SetCustomIcon(ItemTileViewModel tile, string? iconPath)
    {
        tile.Item.CustomIconPath = string.IsNullOrWhiteSpace(iconPath) ? null : iconPath;
        _coordinator.Save();
        ReloadItems();
    }

    /// <summary>
    /// Adds dropped paths, with the same rules as the Windows app: Desktop items ask Move or Copy (null cancels);
    /// onto a linked-folder tab, items are copied or moved into that folder and the link is never replaced.
    /// </summary>
    public async Task<DropOutcome> DropAsync(IReadOnlyList<string> paths, Func<int, Task<bool?>> askMoveOrCopy)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(askMoveOrCopy);

        var os = HostOsInfo.Current;
        var entries = paths
            .Where(p => !string.IsNullOrWhiteSpace(p) && (File.Exists(p) || Directory.Exists(p)))
            .Distinct(PathComparer(os))
            .Select(p => (Path: p, IsFolder: Directory.Exists(p),
                IsFromDesktop: DesktopPaths.IsOnDesktop(p, _coordinator.Platform.DesktopDirectories, os)))
            .ToList();
        if (entries.Count == 0)
            return DropOutcome.Cancelled;

        var desktopCount = entries.Count(e => e.IsFromDesktop);
        var move = false;
        if (desktopCount > 0)
        {
            var choice = await askMoveOrCopy(desktopCount);
            if (choice is null)
                return DropOutcome.Cancelled;
            move = choice.Value;
        }

        var tab = ActiveTab;
        if (!string.IsNullOrWhiteSpace(tab.FolderPortalPath) && Directory.Exists(tab.FolderPortalPath))
        {
            foreach (var entry in entries)
            {
                var name = Path.GetFileName(entry.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var dest = DesktopItemTransferService.GetUniqueDestinationPath(tab.FolderPortalPath, name);
                if (move)
                    DesktopItemTransferService.TryMoveEntry(entry.Path, dest, entry.IsFolder);
                else if (!entry.IsFolder && File.Exists(entry.Path))
                    try { File.Copy(entry.Path, dest, overwrite: false); } catch { /* skip unreadable files */ }
            }

            ReloadItems();
            return move ? DropOutcome.MovedIntoPortal : DropOutcome.CopiedIntoPortal;
        }

        var storageDir = DesktopItemTransferService.GetItemsStorageDirectory(Model.Id, _coordinator.DataRoot);
        var comparison = PathRules.Comparison(os);
        foreach (var entry in entries)
        {
            var imported = DesktopItemTransferService.ImportEntry(entry.Path, entry.IsFolder, entry.IsFromDesktop, move, storageDir);
            if (imported is null) continue;
            if (tab.Items.Any(i => string.Equals(i.TargetPath, imported.TargetPath, comparison))) continue;
            tab.Items.Add(imported);
        }

        _coordinator.Save();
        ReloadItems();
        return DropOutcome.AddedToTab;
    }

    public void RefreshAppearance()
    {
        Palette = BuildPalette();
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(ShowResizeHandles));
        ReloadItems();
    }

    /// <summary>Reloads the active tab's tiles (call after the folder behind a portal changed).</summary>
    public void ReloadItems()
    {
        var tab = ActiveTab;
        var portal = tab.FolderPortalPath;
        IReadOnlyList<GridfinityItem> items = !string.IsNullOrWhiteSpace(portal) ? FolderPortalReader.Read(portal) : tab.Items;
        var resolved = AppearanceResolver.Resolve(_coordinator.Config, Model);

        Items.ShowLabelPills = resolved.Backdrop == BackdropMaterial.ClearGlass;
        Items.Load(items, resolved.IconSize, _viewportWidth, canRemove: string.IsNullOrWhiteSpace(portal),
            (item, size, ct) => _coordinator.Platform.GetIconAsync(item, size, ct));

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(IsActiveTabPortal));
        OnPropertyChanged(nameof(DropText));
        ItemsReloaded?.Invoke(this, EventArgs.Empty);
    }

    internal void RequestReposition() => RepositionRequested?.Invoke(this, EventArgs.Empty);

    private void RebuildTabs()
    {
        Tabs.Clear();
        foreach (var tab in Model.Tabs)
            Tabs.Add(new TabViewModel(tab) { IsSelected = tab.Id == ActiveTab.Id });
        OnPropertyChanged(nameof(CanRemoveTab));
        ReloadItems();
    }

    private GridfinityPalette BuildPalette() =>
        PaletteBuilder.Build(
            AppearanceResolver.Resolve(_coordinator.Config, Model),
            new ThemeContext(_coordinator.IsDark, _coordinator.Platform.Capabilities.Blur, _coordinator.SystemAccent));

    private static IEqualityComparer<string> PathComparer(HostOs os) =>
        PathRules.Comparison(os) == StringComparison.Ordinal ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
}
