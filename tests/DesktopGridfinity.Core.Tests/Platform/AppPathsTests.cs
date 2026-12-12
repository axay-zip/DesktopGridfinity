using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.Core.Tests.Platform;

public sealed class AppPathsTests
{
    private static Func<string, string?> Env(params (string Key, string Value)[] vars) =>
        key => vars.FirstOrDefault(v => v.Key == key).Value;

    [Fact]
    public void GetDataRoot_Windows_IsAppDataSubfolder()
    {
        var appData = @"C:\Users\u\AppData\Roaming";
        Assert.Equal(Path.Combine(appData, "DesktopGridfinity"),
            AppPaths.GetDataRoot(HostOs.Windows, Env(("APPDATA", appData)), @"C:\Users\u"));
    }

    [Fact]
    public void GetDataRoot_MacOS_IsApplicationSupport()
    {
        Assert.Equal(Path.Combine("/Users/u", "Library", "Application Support", "DesktopGridfinity"),
            AppPaths.GetDataRoot(HostOs.MacOS, Env(), "/Users/u"));
    }

    [Fact]
    public void GetDataRoot_Linux_UsesXdgConfigHome()
    {
        Assert.Equal(Path.Combine("/x/cfg", "DesktopGridfinity"),
            AppPaths.GetDataRoot(HostOs.Linux, Env(("XDG_CONFIG_HOME", "/x/cfg")), "/home/u"));
    }

    [Fact]
    public void GetDataRoot_Linux_IgnoresRelativeXdgConfigHome()
    {
        Assert.Equal(Path.Combine("/home/u", ".config", "DesktopGridfinity"),
            AppPaths.GetDataRoot(HostOs.Linux, Env(("XDG_CONFIG_HOME", "cfg")), "/home/u"));
    }

    [Fact]
    public void GetDataRoot_Linux_EmptyXdgConfigHome_UsesDotConfig()
    {
        Assert.Equal(Path.Combine("/home/u", ".config", "DesktopGridfinity"),
            AppPaths.GetDataRoot(HostOs.Linux, Env(("XDG_CONFIG_HOME", "")), "/home/u"));
    }

    [Fact]
    public void DataRoot_OnWindows_IsTheLegacyExpression()
    {
        if (!OperatingSystem.IsWindows()) return; // checked by the Windows CI job
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopGridfinity"),
            AppPaths.DataRoot);
    }
}
