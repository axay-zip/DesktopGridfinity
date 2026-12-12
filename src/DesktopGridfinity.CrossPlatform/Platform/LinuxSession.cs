namespace DesktopGridfinity.CrossPlatform.Platform;

/// <param name="Desktop">"GNOME", "KDE", "XFCE" or "Other".</param>
public sealed record LinuxSession(bool IsWayland, string Desktop)
{
    private static readonly string[] KnownDesktops = ["GNOME", "KDE", "XFCE"];

    public static LinuxSession Detect(Func<string, string?> getEnv)
    {
        ArgumentNullException.ThrowIfNull(getEnv);

        var isWayland = string.Equals(getEnv("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase)
                        || !string.IsNullOrEmpty(getEnv("WAYLAND_DISPLAY"));

        var desktop = "Other";
        var tokens = (getEnv("XDG_CURRENT_DESKTOP") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            var match = KnownDesktops.FirstOrDefault(d => string.Equals(d, token, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                desktop = match;
                break;
            }
        }

        return new LinuxSession(isWayland, desktop);
    }

    public static LinuxSession Current() => Detect(Environment.GetEnvironmentVariable);
}
