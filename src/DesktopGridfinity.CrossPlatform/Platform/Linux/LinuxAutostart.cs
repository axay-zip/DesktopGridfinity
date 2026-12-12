using System.Text;

namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>Start at login through an XDG autostart entry (~/.config/autostart), honoured by GNOME, KDE, XFCE and others.</summary>
public sealed class LinuxAutostart : IAutostart
{
    public const string FileName = "desktopgridfinity.desktop";

    private readonly string _path;
    private readonly string _execPath;

    public LinuxAutostart(string autostartDir, string execPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(autostartDir);
        ArgumentException.ThrowIfNullOrEmpty(execPath);
        _path = Path.Combine(autostartDir, FileName);
        _execPath = execPath;
    }

    public static LinuxAutostart ForCurrentUser() => new(
        Path.Combine(XdgDirs.ConfigHome, "autostart"),
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DesktopGridfinity"));

    public bool IsEnabled() => File.Exists(_path);

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            if (File.Exists(_path)) File.Delete(_path);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var text = new StringBuilder()
            .Append("[Desktop Entry]\n")
            .Append("Type=Application\n")
            .Append("Name=DesktopGridfinity\n")
            .Append("Comment=Desktop organiser panels\n")
            .Append("Exec=").Append(QuoteExec(_execPath)).Append(" --minimized\n")
            .Append("Icon=desktopgridfinity\n")
            .Append("Terminal=false\n")
            .Append("X-GNOME-Autostart-enabled=true\n")
            .ToString();
        var temp = _path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, _path, overwrite: true);
    }

    /// <summary>
    /// Desktop Entry spec: a quoted Exec argument escapes " ` $ \ with a backslash, and the value as a whole is a
    /// string whose backslashes are escaped again; a literal % is written %%.
    /// </summary>
    internal static string QuoteExec(string path)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in path)
        {
            switch (c)
            {
                case '"' or '`' or '$' or '\\':
                    sb.Append(@"\\").Append(c == '\\' ? @"\\" : c.ToString());
                    break;
                case '%':
                    sb.Append("%%");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.Append('"').ToString();
    }
}
