using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.CrossPlatform.ViewModels;

/// <summary>
/// The tiles shown in a Gridfinity body. Icons load asynchronously; work for a superseded <see cref="Load"/> is cancelled
/// and its results discarded, so a slow folder portal never paints icons onto another tab's tiles.
/// </summary>
public sealed class ItemsPanelViewModel
{
    private readonly Action<Action>? _uiDispatcher;
    private int _generation;
    private CancellationTokenSource? _loadCts;
    private IconSizeMode _mode = IconSizeMode.Medium;

    /// <param name="uiDispatcher">Marshals icon assignment to the UI thread; null assigns on the completing thread.</param>
    public ItemsPanelViewModel(Action<Action>? uiDispatcher = null) => _uiDispatcher = uiDispatcher;

    public ObservableCollection<ItemTileViewModel> Tiles { get; } = [];

    public bool IsEmpty => Tiles.Count == 0;

    /// <summary>When true, new tiles draw their label on a pill (Clear Glass legibility).</summary>
    public bool ShowLabelPills { get; set; }

    public void Load(
        IReadOnlyList<GridfinityItem> items,
        IconSizeMode mode,
        double viewportWidth,
        bool canRemove,
        Func<GridfinityItem, int, CancellationToken, Task<Bitmap?>> iconLoader)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(iconLoader);

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;

        var generation = ++_generation;
        _mode = mode;
        Tiles.Clear();

        var tileWidth = ScreenCoordinateService.CalculateTileWidth(viewportWidth, mode);
        var iconSize = IconSizeFor(mode);
        // Ask for twice the display size so icons stay sharp on HiDPI/Retina screens.
        var pixelSize = (int)Math.Ceiling(iconSize * 2);

        foreach (var item in items)
        {
            var tile = new ItemTileViewModel(item, mode, tileWidth, iconSize, canRemove, ShowLabelPills);
            Tiles.Add(tile);
            _ = LoadIconAsync(tile, generation, iconLoader, pixelSize, token);
        }
    }

    /// <summary>Recomputes tile widths for a new viewport width without reloading tiles or icons.</summary>
    public void Relayout(double viewportWidth)
    {
        var tileWidth = ScreenCoordinateService.CalculateTileWidth(viewportWidth, _mode);
        foreach (var tile in Tiles)
            tile.TileWidth = tileWidth;
    }

    public void Select(ItemTileViewModel? tile)
    {
        foreach (var t in Tiles)
            t.IsSelected = ReferenceEquals(t, tile);
    }

    public void ClearSelection() => Select(null);

    public static double IconSizeFor(IconSizeMode mode) => mode switch
    {
        IconSizeMode.Small => 24.0,
        IconSizeMode.Medium => 36.0,
        IconSizeMode.Large => 48.0,
        IconSizeMode.CompactList => 20.0,
        _ => 36.0
    };

    private async Task LoadIconAsync(
        ItemTileViewModel tile,
        int generation,
        Func<GridfinityItem, int, CancellationToken, Task<Bitmap?>> iconLoader,
        int pixelSize,
        CancellationToken token)
    {
        Bitmap? icon;
        try
        {
            icon = await iconLoader(tile.Item, pixelSize, token).ConfigureAwait(false);
        }
        catch
        {
            return; // Cancelled or failed: the fallback glyph stays visible.
        }

        if (icon is null)
            return;

        void Assign()
        {
            if (generation == _generation)
                tile.Icon = icon;
        }

        if (_uiDispatcher is null)
            Assign();
        else
            _uiDispatcher(Assign);
    }
}
