using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using DesktopGridfinity.Core.Models;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace DesktopGridfinity.App.ViewModels;

/// <summary>
/// One item tile in a Gridfinity body.
/// </summary>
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
    public double IconSize { get; }
    public double FallbackGlyphSize => Math.Max(12, IconSize * 0.6);
    public SymbolRegular FallbackSymbol => Item.IsFolder ? SymbolRegular.Folder24 : SymbolRegular.Document24;
    public bool CanRemove { get; }
    public bool ShowLabelPill { get; }

    [ObservableProperty]
    private double tileWidth;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private ImageSource? icon;
}
