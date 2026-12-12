using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.CrossPlatform.ViewModels;

namespace DesktopGridfinity.CrossPlatform.Tests.ViewModels;

public sealed class ItemsPanelViewModelTests
{
    private static GridfinityItem Item(string name) => new() { Name = name, TargetPath = "/x/" + name };

    private static Bitmap OnePixel() =>
        new WriteableBitmap(new PixelSize(1, 1), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    [AvaloniaFact]
    public async Task ItemsPanel_DiscardsIconsFromSupersededLoad()
    {
        var vm = new ItemsPanelViewModel();
        var slow = new TaskCompletionSource<Bitmap?>();
        var newIcon = OnePixel();

        vm.Load([Item("old")], IconSizeMode.Medium, 300, true, (_, _, _) => slow.Task);
        var oldTile = vm.Tiles[0];
        vm.Load([Item("new")], IconSizeMode.Medium, 300, true, (_, _, _) => Task.FromResult<Bitmap?>(newIcon));
        slow.SetResult(OnePixel());
        await Task.Delay(50);

        Assert.Null(oldTile.Icon);
        Assert.Same(newIcon, vm.Tiles[0].Icon);
    }

    [AvaloniaFact]
    public void Load_CancelsIconWorkOfSupersededLoad()
    {
        var vm = new ItemsPanelViewModel();
        var tokens = new List<CancellationToken>();

        vm.Load([Item("a")], IconSizeMode.Medium, 300, true, (_, _, ct) => { tokens.Add(ct); return new TaskCompletionSource<Bitmap?>().Task; });
        vm.Load([Item("b")], IconSizeMode.Medium, 300, true, (_, _, _) => Task.FromResult<Bitmap?>(null));

        Assert.True(tokens.Single().IsCancellationRequested);
    }

    [AvaloniaFact]
    public void Load_SetsSizesAndRelayoutKeepsTiles()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a"), Item("b")], IconSizeMode.Large, 300, canRemove: false, (_, _, _) => Task.FromResult<Bitmap?>(null));

        Assert.Equal(2, vm.Tiles.Count);
        Assert.All(vm.Tiles, t => Assert.Equal(48, t.IconSize));
        Assert.All(vm.Tiles, t => Assert.False(t.CanRemove));
        var tile = vm.Tiles[0];

        vm.Relayout(600);

        Assert.Same(tile, vm.Tiles[0]);
        Assert.Equal(Core.Services.ScreenCoordinateService.CalculateTileWidth(600, IconSizeMode.Large), tile.TileWidth);
    }

    [AvaloniaFact]
    public void Select_IsExclusive()
    {
        var vm = new ItemsPanelViewModel();
        vm.Load([Item("a"), Item("b")], IconSizeMode.Medium, 300, true, (_, _, _) => Task.FromResult<Bitmap?>(null));

        vm.Select(vm.Tiles[1]);

        Assert.False(vm.Tiles[0].IsSelected);
        Assert.True(vm.Tiles[1].IsSelected);
    }
}
