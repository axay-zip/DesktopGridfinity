namespace DesktopGridfinity.CrossPlatform.Platform.Linux;

/// <summary>The keys the app needs from a freedesktop .desktop file's [Desktop Entry] group.</summary>
public sealed record DesktopEntry(string Name, string? Icon, string? Exec, bool NoDisplay)
{
    /// <summary>Reads the [Desktop Entry] group only (unlocalised keys, comments ignored); null when it is missing.</summary>
    public static DesktopEntry? Parse(string fileContents)
    {
        ArgumentNullException.ThrowIfNull(fileContents);
        var inMain = false;
        var found = false;
        string? name = null, icon = null, exec = null;
        var noDisplay = false;

        foreach (var raw in fileContents.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[')
            {
                inMain = line == "[Desktop Entry]";
                found |= inMain;
                continue;
            }

            if (!inMain) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            switch (key)
            {
                case "Name": name ??= value; break;
                case "Icon": icon ??= value; break;
                case "Exec": exec ??= value; break;
                case "NoDisplay": noDisplay = value.Equals("true", StringComparison.OrdinalIgnoreCase); break;
            }
        }

        return found ? new DesktopEntry(name ?? string.Empty, icon, exec, noDisplay) : null;
    }

    public static DesktopEntry? TryLoad(string path)
    {
        try { return Parse(File.ReadAllText(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
