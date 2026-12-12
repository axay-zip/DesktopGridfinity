using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class LinuxPlatformServices : IPlatformServices
{
    private readonly LinuxIcons _icons = new();

    public LinuxPlatformServices(LinuxSession session)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Capabilities = PlatformCapabilities.For(HostOs.Linux, session);
        Hotkey = Capabilities.GlobalHotkey ? new X11Hotkey() : null;
        DesktopDirectories = FindDesktopDirectories();
    }

    public LinuxSession Session { get; }

    public PlatformCapabilities Capabilities { get; }

    public IAutostart Autostart { get; } = LinuxAutostart.ForCurrentUser();

    public IGlobalHotkey? Hotkey { get; }

    public IReadOnlyList<string> DesktopDirectories { get; }

    /// <summary>EWMH below/sticky/skip-taskbar through the window's X11 id (XWayland under Wayland: best effort).</summary>
    public void ConfigureDesktopWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.TryGetPlatformHandle() is not { HandleDescriptor: "XID", Handle: var xid } || xid == IntPtr.Zero)
            return;

        try { X11WindowState.PinToDesktop(xid); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            CrashLog.Write("Linux.ConfigureDesktopWindow", ex);
        }
    }

    public Task<Bitmap?> GetIconAsync(GridfinityItem item, int sizePx, CancellationToken cancellationToken = default) =>
        _icons.GetAsync(item, sizePx, cancellationToken);

    public bool Launch(GridfinityItem item) => ShellLauncher.Launch(HostOs.Linux, item, IsExecutable(item));

    public void Reveal(string path) => ShellLauncher.Reveal(HostOs.Linux, path);

    /// <summary>
    /// A .desktop launcher is run only when the user marked it executable or it is installed in an XDG
    /// applications directory, as GNOME Files and KDE require. Anything else (say a downloaded
    /// "invoice.pdf.desktop") is opened as a document instead of running its Exec= line.
    /// </summary>
    internal static bool IsTrustedDesktopEntry(string path, UnixFileMode mode, IReadOnlyList<string> applicationDirs)
    {
        if ((mode & UnixFileMode.UserExecute) != 0)
            return true;
        var full = Path.GetFullPath(path);
        return applicationDirs.Any(dir =>
            full.StartsWith(Path.GetFullPath(dir).TrimEnd('/') + "/", StringComparison.Ordinal));
    }

    private static IReadOnlyList<string> ApplicationDirs() =>
        new[] { XdgDirs.DataHome }.Concat(XdgDirs.DataDirs())
            .Select(d => Path.Combine(d, "applications")).ToList();

    /// <summary>A regular file the user may execute that is not a document type xdg-open knows better.</summary>
    private static bool IsExecutable(GridfinityItem item)
    {
        if (item.IsFolder || !File.Exists(item.TargetPath))
            return false;
        if (item.TargetPath.EndsWith(".desktop", StringComparison.Ordinal))
        {
            try { return IsTrustedDesktopEntry(item.TargetPath, File.GetUnixFileMode(item.TargetPath), ApplicationDirs()); }
            catch (IOException) { return false; }
        }
        try
        {
            if ((File.GetUnixFileMode(item.TargetPath) & UnixFileMode.UserExecute) == 0) return false;
        }
        catch (IOException) { return false; }

        var mime = MimeGlobs.Shared.MimeFor(item.TargetPath);
        return mime is null || mime.StartsWith("application/x-", StringComparison.Ordinal) && mime.Contains("executable", StringComparison.Ordinal)
               || mime is "application/x-shellscript" or "text/x-python" or "text/x-script.python";
    }

    /// <summary>XDG_DESKTOP_DIR from user-dirs.dirs (localised names such as ~/Schreibtisch), plus ~/Desktop.</summary>
    private static IReadOnlyList<string> FindDesktopDirectories()
    {
        var home = XdgDirs.Home;
        var dirs = new List<string>();
        var userDirs = Path.Combine(XdgDirs.ConfigHome, "user-dirs.dirs");
        if (File.Exists(userDirs))
        {
            foreach (var raw in File.ReadLines(userDirs))
            {
                var line = raw.Trim();
                if (!line.StartsWith("XDG_DESKTOP_DIR=", StringComparison.Ordinal)) continue;
                var value = line["XDG_DESKTOP_DIR=".Length..].Trim('"').Replace("$HOME", home, StringComparison.Ordinal);
                if (Path.IsPathRooted(value)) dirs.Add(value);
            }
        }

        var fallback = Path.Combine(home, "Desktop");
        if (!dirs.Contains(fallback, StringComparer.Ordinal)) dirs.Add(fallback);
        return dirs;
    }
}
