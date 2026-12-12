namespace DesktopGridfinity.Core.Platform;

public enum HostOs
{
    Windows,
    MacOS,
    Linux
}

public static class HostOsInfo
{
    /// <summary>The OS this process runs on. Anything that is not Windows or macOS is treated as Linux.</summary>
    public static HostOs Current { get; } =
        OperatingSystem.IsWindows() ? HostOs.Windows
        : OperatingSystem.IsMacOS() ? HostOs.MacOS
        : HostOs.Linux;
}
