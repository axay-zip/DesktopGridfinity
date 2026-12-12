using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using DesktopGridfinity.Core.Models;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

/// <summary>One item tile. Mirrors the WPF app's tile view model.</summary>
public sealed partial class ItemTileViewModel : ObservableObject
{
    public ItemTileViewModel(GridfinityItem item, IconSizeMode mode, double tileWidth, double iconSize, bool canRemove, bool showLabelPill)
    {
        Item = item;
        Mode = mode;
        this.tileWidth = tileWidth;
        IconSize = iconSize;
        CanRemove = canRemove;
        ShowLabelPill = showLabelPill;
    }

    public GridfinityItem Item { get; }
    public string Name => Item.Name;
    public string ToolTip => $"{Item.Name}\n{Item.TargetPath}\n(Double-click to open)";
    public IconSizeMode Mode { get; }
    public bool IsCompact => Mode == IconSizeMode.CompactList;
    public bool IsGrid => !IsCompact;
    public double IconSize { get; }
    public double FallbackGlyphSize => Math.Max(12, IconSize * 0.6);
    public bool IsFolder => Item.IsFolder;
    public bool CanRemove { get; }
    public bool CanRestore => !string.IsNullOrWhiteSpace(Item.OriginalDesktopPath);
    public bool HasCustomIcon => !string.IsNullOrWhiteSpace(Item.CustomIconPath);
    public bool ShowLabelPill { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon), nameof(ShowFolderGlyph), nameof(ShowFileGlyph))]
    private Bitmap? icon;

    public bool HasIcon => Icon is not null;

    public bool ShowFolderGlyph => Icon is null && IsFolder;

    public bool ShowFileGlyph => Icon is null && !IsFolder;

    [ObservableProperty]
    private double tileWidth;

    [ObservableProperty]
    private bool isSelected;
}
