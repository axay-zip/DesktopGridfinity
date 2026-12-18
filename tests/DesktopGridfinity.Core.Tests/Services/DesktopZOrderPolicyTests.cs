using DesktopGridfinity.Core.Services;

namespace DesktopGridfinity.Core.Tests.Services;

public class DesktopZOrderPolicyTests
{
    private const nint Self = 100;

    private static ZOrderWindow App(nint h, bool topmost = false) => new(h, "Chrome_WidgetWin_1", false, topmost);
    private static ZOrderWindow Progman(nint h, bool icons = true) => new(h, "Progman", icons, false);
    private static ZOrderWindow WorkerW(nint h, bool icons) => new(h, "WorkerW", icons, false);
    private static ZOrderWindow Panel(nint h = Self) => new(h, "HwndWrapper[DesktopGridfinity]", false, false);

    [Fact]
    public void Normal_PanelGoesJustAboveTheDesktop_BelowApps()
    {
        // top → bottom: taskbar (topmost), an app, the panel, the desktop
        var z = new[] { App(1, topmost: true), App(2), Panel(), Progman(3) };

        Assert.Equal((nint)2, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void ShowDesktop_DesktopRaisedAboveApps_PanelGoesAboveTheDesktop()
    {
        // Win+D: Explorer moves the icon view into a WorkerW and raises it over every app window.
        var z = new[] { App(1, topmost: true), WorkerW(4, icons: true), App(2), Panel(), Progman(3, icons: false) };

        Assert.Equal(DesktopZOrderPolicy.InsertAtTop, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void ShowDesktop_WithANormalWindowAboveTheRaisedDesktop_GoesJustBelowIt()
    {
        var z = new[] { App(1, topmost: true), App(5), WorkerW(4, icons: true), App(2), Panel(), Progman(3, icons: false) };

        Assert.Equal((nint)5, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void NeverInsertsAfterATopmostWindow()
    {
        // Placing a normal window after a topmost one could make it topmost too.
        var z = new[] { App(1, topmost: true), App(6, topmost: true), Progman(3), Panel() };

        Assert.Equal(DesktopZOrderPolicy.InsertAtTop, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void SkipsItself_WhenAlreadyJustAboveTheDesktop()
    {
        var z = new[] { App(2), Panel(), Progman(3) };

        Assert.Equal((nint)2, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void WallpaperWorkerW_WithoutIcons_IsNotTreatedAsTheDesktop()
    {
        // Wallpaper apps add a WorkerW behind the icons; the icons' host is the desktop.
        var z = new[] { App(2), WorkerW(4, icons: true), Panel(), WorkerW(7, icons: false), Progman(3, icons: false) };

        Assert.Equal((nint)2, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void NoIconHost_FallsBackToProgman()
    {
        var z = new[] { App(2), Panel(), Progman(3, icons: false) };

        Assert.Equal((nint)2, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Fact]
    public void NoDesktopAtAll_GoesToTheBottom()
    {
        var z = new[] { App(2), Panel() };

        Assert.Equal(DesktopZOrderPolicy.InsertAtBottom, DesktopZOrderPolicy.InsertAfterFor(z, Self));
    }

    [Theory]
    [InlineData("WorkerW", true, true)]
    [InlineData("Progman", true, true)]
    [InlineData("Progman", false, false)]
    [InlineData("WorkerW", false, false)]
    [InlineData("CabinetWClass", true, false)]
    public void IsDesktopShell_NeedsADesktopClassThatHostsTheIcons(string cls, bool icons, bool expected) =>
        Assert.Equal(expected, DesktopZOrderPolicy.IsDesktopShell(new ZOrderWindow(1, cls, icons, false)));
}
