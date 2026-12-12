namespace DesktopGridfinity.Core.Platform;

/// <summary>Where DesktopGridfinity keeps config.json and moved items on each OS.</summary>
public static class AppPaths
{
    private const string AppFolder = "DesktopGridfinity";

    public static string GetDataRoot(HostOs os, Func<string, string?> getEnv, string homeDir)
    {
        ArgumentNullException.ThrowIfNull(getEnv);

        switch (os)
        {
            case HostOs.Windows:
                var appData = getEnv("APPDATA");
                return Path.Combine(
                    string.IsNullOrWhiteSpace(appData) ? Path.Combine(homeDir, "AppData", "Roaming") : appData,
                    AppFolder);

            case HostOs.MacOS:
                return Path.Combine(homeDir, "Library", "Application Support", AppFolder);

            default:
                var xdg = getEnv("XDG_CONFIG_HOME");
                // The XDG spec says relative values must be ignored.
                var configHome = !string.IsNullOrWhiteSpace(xdg) && Path.IsPathRooted(xdg)
                    ? xdg
                    : Path.Combine(homeDir, ".config");
                return Path.Combine(configHome, AppFolder);
        }
    }

    /// <summary>The data root for this machine. On Windows this is exactly the path used by v1.x.</summary>
    public static string DataRoot { get; } = HostOsInfo.Current == HostOs.Windows
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolder)
        : GetDataRoot(HostOsInfo.Current, Environment.GetEnvironmentVariable,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
}
