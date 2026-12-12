using Avalonia.Input;
using DesktopGridfinity.CrossPlatform.Views;

namespace DesktopGridfinity.CrossPlatform.Tests.Views;

public class DropEffectRulesTests
{
    [Theory]
    [InlineData(DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link, DragDropEffects.Copy)]
    [InlineData(DragDropEffects.Move | DragDropEffects.Link, DragDropEffects.Link)]
    [InlineData(DragDropEffects.Move, DragDropEffects.None)]
    [InlineData(DragDropEffects.None, DragDropEffects.None)]
    public void ForSource_NeverReportsMove(DragDropEffects offered, DragDropEffects expected)
    {
        Assert.Equal(expected, DropEffectRules.ForSource(offered, canAccept: true));
    }

    [Fact]
    public void ForSource_IsNone_WhenThePanelCannotAccept()
    {
        Assert.Equal(DragDropEffects.None, DropEffectRules.ForSource(DragDropEffects.Copy, canAccept: false));
    }
}
