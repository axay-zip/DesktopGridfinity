using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform.MacOS;

[SupportedOSPlatform("macos")]
public sealed class MacPlatformServices : IPlatformServices
{
    // NSWindowCollectionBehavior: CanJoinAllSpaces | Stationary (stays put in Mission Control) | IgnoresCycle (no Cmd-`).
    private const nuint CollectionBehavior = (1 << 0) | (1 << 4) | (1 << 6);

    private readonly MacIcons _icons = new();
    private readonly MacHotkey _hotkey = new();

    public PlatformCapabilities Capabilities { get; } = PlatformCapabilities.For(HostOs.MacOS, null);

    public IAutostart Autostart { get; } = MacAutostart.ForCurrentUser();

    public IGlobalHotkey? Hotkey => _hotkey;

    public IReadOnlyList<string> DesktopDirectories { get; } =
        [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop")];

    /// <summary>
    /// Puts the window one level above Finder's desktop icons: above the wallpaper and the icons, below every normal
    /// app window, on every Space, and out of Mission Control and the window cycle.
    /// </summary>
    public void ConfigureDesktopWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var handle = window.TryGetPlatformHandle();
        // Avalonia.Native hands out the NSView by default; the NSWindow is on the macOS-specific handle.
        var nsWindow = handle switch
        {
            Avalonia.Platform.IMacOSTopLevelPlatformHandle mac => mac.NSWindow,
            { HandleDescriptor: "NSWindow" } h => h.Handle,
            _ => IntPtr.Zero
        };
        if (nsWindow == IntPtr.Zero) return;

        try
        {
            var level = CoreGraphics.CGWindowLevelForKey(CoreGraphics.DesktopIconWindowLevelKey) + 1;
            ObjC.SendVoid(nsWindow, ObjC.Sel("setLevel:"), (nint)level);
            ObjC.SendVoid(nsWindow, ObjC.Sel("setCollectionBehavior:"), CollectionBehavior);
            ObjC.SendVoid(nsWindow, ObjC.Sel("setHidesOnDeactivate:"), false);
        }
        catch (Exception ex)
        {
            CrashLog.Write("Mac.ConfigureDesktopWindow", ex);
        }
    }

    public Task<Bitmap?> GetIconAsync(GridfinityItem item, int sizePx, CancellationToken cancellationToken = default) =>
        _icons.GetAsync(item, sizePx, cancellationToken);

    /// <summary>`open` handles apps, documents and folders alike; arguments go to apps through --args.</summary>
    public bool Launch(GridfinityItem item) => ShellLauncher.Launch(HostOs.MacOS, item, isExecutable: false);

    public void Reveal(string path) => ShellLauncher.Reveal(HostOs.MacOS, path);
}
