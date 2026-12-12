using Avalonia.Controls;
using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform;

public sealed class BackdropMapperTests
{
    private static readonly PlatformCapabilities WithBlur = PlatformCapabilities.For(HostOs.MacOS, null);
    private static readonly PlatformCapabilities NoBlur = PlatformCapabilities.For(HostOs.Linux, new LinuxSession(true, "GNOME"));

    [Fact]
    public void ToHints_ClearGlass_IsTransparentOnly() =>
        Assert.Equal(new[] { WindowTransparencyLevel.Transparent }, BackdropMapper.ToHints(BackdropMaterial.ClearGlass, WithBlur));

    [Theory]
    [InlineData(BackdropMaterial.Acrylic)]
    [InlineData(BackdropMaterial.Mica)]
    [InlineData(BackdropMaterial.Tabbed)]
    public void ToHints_Materials_WithBlur_PreferAcrylic(BackdropMaterial m) =>
        Assert.Equal(new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent },
            BackdropMapper.ToHints(m, WithBlur));

    [Fact]
    public void ToHints_NoBlur_IsTransparentOnly() =>
        Assert.Equal(new[] { WindowTransparencyLevel.Transparent }, BackdropMapper.ToHints(BackdropMaterial.Acrylic, NoBlur));
}
