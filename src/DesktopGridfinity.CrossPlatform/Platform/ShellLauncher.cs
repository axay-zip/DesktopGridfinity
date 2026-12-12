using System.Diagnostics;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

/// <summary>Opens and reveals items with the commands from <see cref="ProcessCommands"/> (macOS and Linux).</summary>
internal static class ShellLauncher
{
    public static bool Launch(HostOs os, GridfinityItem item, bool isExecutable)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrWhiteSpace(item.TargetPath) || (!File.Exists(item.TargetPath) && !Directory.Exists(item.TargetPath)))
            return false;

        try
        {
            using var p = Process.Start(ProcessCommands.BuildOpen(os, item.TargetPath, item.Arguments, isExecutable));
            return p is not null;
        }
        catch (Exception ex)
        {
            CrashLog.Write("Launch", ex);
            return false;
        }
    }

    /// <summary>Shows the item selected in the file manager; when that is not possible, opens its folder.</summary>
    public static void Reveal(HostOs os, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            using var p = Process.Start(ProcessCommands.BuildReveal(os, path));
            if (p is not null && p.WaitForExit(3000) && p.ExitCode == 0)
                return;
        }
        catch (Exception ex)
        {
            CrashLog.Write("Reveal", ex);
        }

        var parent = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(parent)) return;
        try
        {
            using var _ = Process.Start(ProcessCommands.BuildOpen(os, parent, null, isExecutable: false));
        }
        catch (Exception ex)
        {
            CrashLog.Write("Reveal.Fallback", ex);
        }
    }
}
