using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopGridfinity.App.ViewModels;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.App.Tests;

public sealed class ItemsPanelViewModelTests
{
    private static GridfinityItem Item(string name) => new() { Name = name, TargetPath = $@"C:\x\{name}" };

    private static BitmapSource OnePixel(byte shade)
    {
        var bmp = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { shade, shade, shade, 255 }, 4);
        bmp.Freeze();
        return bmp;
    }

    private static Task<ImageSource?> NoIcon(GridfinityItem _, bool __) => Task.FromResult<ImageSource?>(null);

    [Fact]
    public void Load_CreatesOneTilePerItemWithSharedTileWidth()
    {
        var vm = new ItemsPanelViewModel();

        vm.Load([Item("a"), Item("b"), Item("c")], IconSizeMode.Medium, 300, canRemove: true, NoIcon);

        Assert.Equal(new[] { "a", "b", "c" }, vm.Tiles.Select(t => t.Name));
        var expected = ScreenCoordinateService.CalculateTileWidth(300, IconSizeMode.Medium);
        Assert.All(vm.Tiles, t => Assert.Equal(expected, t.TileWidth));
        Assert.All(vm.Tiles, t => Assert.True(t.CanRemove));
        Assert.False(vm.IsEmpty);
    }

    [Theory]
    [InlineData(IconSizeMode.Small, 24)]
    [InlineData(IconSizeMode.Medium, 36)]
    [InlineData(IconSizeMode.Large, 48)]
    [InlineData(IconSizeMode.CompactList, 20)]
    public void Load_UsesIconSizeForMode(IconSizeMode mode, double expected)
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a")], mode, 300, canRemove: true, NoIcon);
        Assert.Equal(expected, vm.Tiles[0].IconSize);
    }

    [Fact]
    public void Load_RequestsJumboIconsOnlyForMediumAndLarge()
    {
        var requests = new List<bool>();
        Task<ImageSource?> Loader(GridfinityItem _, bool jumbo) { requests.Add(jumbo); return Task.FromResult<ImageSource?>(null); }
        var vm = new ItemsPanelViewModel();

        vm.Load([Item("a")], IconSizeMode.Small, 300, true, Loader);
        vm.Load([Item("a")], IconSizeMode.Large, 300, true, Loader);

        Assert.Equal(new[] { false, true }, requests);
    }

    [Fact]
    public void Select_IsExclusive()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a"), Item("b")], IconSizeMode.Medium, 300, true, NoIcon);

        vm.Select(vm.Tiles[0]);
        vm.Select(vm.Tiles[1]);

        Assert.False(vm.Tiles[0].IsSelected);
        Assert.True(vm.Tiles[1].IsSelected);
    }

    [Fact]
    public void ClearSelection_DeselectsAll()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, NoIcon);
        vm.Select(vm.Tiles[0]);

        vm.ClearSelection();

        Assert.False(vm.Tiles[0].IsSelected);
    }

    [Fact]
    public void Load_ClearsSelection()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, NoIcon);
        var old = vm.Tiles[0];
        vm.Select(old);

        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, NoIcon);

        Assert.DoesNotContain(vm.Tiles, t => t.IsSelected);
        Assert.DoesNotContain(old, vm.Tiles);
    }

    [Fact]
    public void Relayout_UpdatesTileWidthWithoutReplacingTiles()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, NoIcon);
        var tile = vm.Tiles[0];

        vm.Relayout(500);

        Assert.Same(tile, vm.Tiles[0]);
        Assert.Equal(ScreenCoordinateService.CalculateTileWidth(500, IconSizeMode.Medium), tile.TileWidth);
    }

    [Fact]
    public async Task Load_AssignsIconsWhenLoaderCompletes()
    {
        var icon = OnePixel(10);
        var vm = new ItemsPanelViewModel();

        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, (_, _) => Task.FromResult<ImageSource?>(icon));
        await Task.Yield();

        Assert.Same(icon, vm.Tiles[0].Icon);
    }

    [Fact]
    public async Task Load_DiscardsIconsFromSupersededLoad()
    {
        var slow = new TaskCompletionSource<ImageSource?>();
        var oldIcon = OnePixel(1);
        var newIcon = OnePixel(2);
        var vm = new ItemsPanelViewModel();

        vm.Load([Item("old")], IconSizeMode.Medium, 300, true, (_, _) => slow.Task);
        var oldTile = vm.Tiles[0];
        vm.Load([Item("new")], IconSizeMode.Medium, 300, true, (_, _) => Task.FromResult<ImageSource?>(newIcon));
        slow.SetResult(oldIcon);
        await Task.Delay(50);

        Assert.Single(vm.Tiles);
        Assert.Same(newIcon, vm.Tiles[0].Icon);
        Assert.Null(oldTile.Icon);
    }

    [Fact]
    public async Task Load_IgnoresLoaderFailures()
    {
        var vm = new ItemsPanelViewModel();

        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, (_, _) => Task.FromException<ImageSource?>(new InvalidOperationException()));
        await Task.Yield();

        Assert.Null(vm.Tiles[0].Icon);
    }

    [Fact]
    public void Load_UsesDispatcherForIconAssignment()
    {
        var queued = new List<Action>();
        var icon = OnePixel(3);
        var vm = new ItemsPanelViewModel(queued.Add);

        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, (_, _) => Task.FromResult<ImageSource?>(icon));

        Assert.Null(vm.Tiles[0].Icon);
        Assert.Single(queued);
        queued[0]();
        Assert.Same(icon, vm.Tiles[0].Icon);
    }

    [Fact]
    public void Load_CancelsIconWorkOfSupersededLoad()
    {
        var vm = new ItemsPanelViewModel();
        var tokens = new List<CancellationToken>();

        vm.Load([Item("old1"), Item("old2")], IconSizeMode.Medium, 300, true, (_, _, ct) =>
        {
            tokens.Add(ct);
            return new TaskCompletionSource<ImageSource?>().Task; // never completes
        });
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, t => Assert.False(t.IsCancellationRequested));

        vm.Load([Item("new")], IconSizeMode.Medium, 300, true, (_, _, _) => Task.FromResult<ImageSource?>(null));

        Assert.All(tokens, t => Assert.True(t.IsCancellationRequested));
    }
}
