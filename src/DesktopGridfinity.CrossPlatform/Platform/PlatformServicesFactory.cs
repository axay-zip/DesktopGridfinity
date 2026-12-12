using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform.Platform;

public static class PlatformServicesFactory
{
    /// <summary>The services for the running OS.</summary>
    public static IPlatformServices Create() => HostOsInfo.Current switch
    {
        HostOs.MacOS when OperatingSystem.IsMacOS() => new MacOS.MacPlatformServices(),
        HostOs.Linux when OperatingSystem.IsLinux() => new Linux.LinuxPlatformServices(LinuxSession.Current()),
        _ => new NullPlatformServices(PlatformCapabilities.For(HostOsInfo.Current,
            HostOsInfo.Current == HostOs.Linux ? LinuxSession.Current() : null))
    };
}
