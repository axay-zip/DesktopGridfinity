using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

public static class PlatformServicesFactory
{
    /// <summary>The services for the running OS. Replaced by the macOS/Linux implementations in later tasks.</summary>
    public static IPlatformServices Create() => HostOsInfo.Current switch
    {
        _ => new NullPlatformServices(PlatformCapabilities.For(HostOsInfo.Current,
            HostOsInfo.Current == HostOs.Linux ? LinuxSession.Current() : null))
    };
}
