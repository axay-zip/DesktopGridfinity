using System.Diagnostics;
using System.Text;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

/// <summary>
/// Builds the commands that open and reveal items. Every path and argument goes into
/// <see cref="ProcessStartInfo.ArgumentList"/> as one element: nothing is ever interpreted by a shell.
/// </summary>
public static class ProcessCommands
{
    public static ProcessStartInfo BuildOpen(HostOs os, string targetPath, string? arguments, bool isExecutable)
    {
        ArgumentException.ThrowIfNullOrEmpty(targetPath);
        var extra = SplitArguments(arguments);

        if (os == HostOs.MacOS)
        {
            var psi = Start("open", targetPath);
            if (extra.Count > 0)
            {
                psi.ArgumentList.Add("--args");
                foreach (var a in extra) psi.ArgumentList.Add(a);
            }
            return psi;
        }

        // For a .desktop file, isExecutable means "trusted launcher" (see LinuxPlatformServices.IsTrustedDesktopEntry);
        // an untrusted one falls through to xdg-open, which opens it as a document.
        if (targetPath.EndsWith(".desktop", StringComparison.Ordinal))
            return isExecutable ? Start("gio", "launch", targetPath) : Start("xdg-open", targetPath);

        if (isExecutable)
        {
            var psi = new ProcessStartInfo(targetPath) { UseShellExecute = false };
            foreach (var a in extra) psi.ArgumentList.Add(a);
            return psi;
        }

        return Start("xdg-open", targetPath);
    }

    /// <summary>Shows the item selected in the file manager. Callers fall back to opening the parent folder on failure.</summary>
    public static ProcessStartInfo BuildReveal(HostOs os, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (os == HostOs.MacOS)
            return Start("open", "-R", path);

        // --print-reply makes dbus-send wait and exit non-zero when no file manager offers the service, so the
        // caller's fallback runs. Commas are escaped because dbus-send's array syntax splits on them.
        return Start("dbus-send",
            "--session",
            "--print-reply",
            "--dest=org.freedesktop.FileManager1",
            "--type=method_call",
            "/org/freedesktop/FileManager1",
            "org.freedesktop.FileManager1.ShowItems",
            "array:string:" + new Uri(path).AbsoluteUri.Replace(",", "%2C", StringComparison.Ordinal),
            "string:");
    }

    /// <summary>Splits a command-line string into arguments, honouring single and double quotes (no escapes, no expansion).</summary>
    public static IReadOnlyList<string> SplitArguments(string? arguments)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(arguments))
            return result;

        var current = new StringBuilder();
        var inToken = false;
        char? quote = null;

        foreach (var c in arguments)
        {
            if (quote is not null)
            {
                if (c == quote) quote = null;
                else current.Append(c);
                continue;
            }

            if (c is '"' or '\'')
            {
                quote = c;
                inToken = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (inToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    inToken = false;
                }
            }
            else
            {
                current.Append(c);
                inToken = true;
            }
        }

        if (inToken)
            result.Add(current.ToString());
        return result;
    }

    private static ProcessStartInfo Start(string program, params string[] args)
    {
        var psi = new ProcessStartInfo(program) { UseShellExecute = false };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }
}
