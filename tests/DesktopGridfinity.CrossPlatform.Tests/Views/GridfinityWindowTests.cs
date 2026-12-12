using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;
using DesktopGridfinity.CrossPlatform.Tests.Services;
using DesktopGridfinity.CrossPlatform.Views;

namespace DesktopGridfinity.CrossPlatform.Tests.Views;

public sealed class GridfinityWindowTests
{
    private static (GridfinityWindow Window, CoordinatorFixture Fixture) Open(Action<CoordinatorFixture>? arrange = null, PlatformCapabilities? caps = null)
    {
        var f = new CoordinatorFixture(caps);
        arrange?.Invoke(f);
        var w = new GridfinityWindow(f.Coordinator, f.Coordinator.Gridfinities[0]);
        w.Show();
        Dispatcher.UIThread.RunJobs();
        return (w, f);
    }

    private static T Find<T>(Window w, string name) where T : Control =>
        w.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name}");

    [AvaloniaFact]
    public void RolledUp_HidesBody()
    {
        var (w, f) = Open();
        using var _ = f;
        Assert.True(Find<Control>(w, "Body").IsVisible);

        f.Coordinator.Gridfinities[0].ToggleRollUpCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(Find<Control>(w, "Body").IsVisible);
        w.Close();
    }

    [AvaloniaFact]
    public void Locked_HidesResizeBorders()
    {
        var (w, f) = Open(fx => fx.Coordinator.Config.LockAllGridfinities = true);
        using var _ = f;

        Assert.False(Find<Control>(w, "ResizeRight").IsVisible);
        Assert.False(Find<Control>(w, "ResizeBottom").IsVisible);
        w.Close();
    }

    [AvaloniaFact]
    public void Unlocked_ShowsResizeBorders()
    {
        var (w, f) = Open();
        using var _ = f;

        Assert.True(Find<Control>(w, "ResizeRight").IsVisible);
        w.Close();
    }

    [AvaloniaFact]
    public void EmptyTab_ShowsEmptyState()
    {
        var (w, f) = Open(fx =>
        {
            foreach (var t in fx.Coordinator.Gridfinities[0].Model.Tabs) t.Items.Clear();
            fx.Coordinator.Gridfinities[0].ReloadItems();
        });
        using var _ = f;

        Assert.True(Find<Control>(w, "EmptyState").IsVisible);
        w.Close();
    }

    [AvaloniaFact]
    public void SettingsHidesHotkeyWhenUnsupported()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "GNOME")));
        var w = new SettingsWindow(f.Coordinator);
        w.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(Find<Control>(w, "HotkeySection").IsVisible);
        w.Close();
    }

    [AvaloniaFact]
    public void SettingsShowsHotkeyOnMac()
    {
        using var f = new CoordinatorFixture(PlatformCapabilities.For(HostOs.MacOS, null));
        var w = new SettingsWindow(f.Coordinator);
        w.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(Find<Control>(w, "HotkeySection").IsVisible);
        w.Close();
    }
}
