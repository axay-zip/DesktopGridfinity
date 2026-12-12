using DesktopGridfinity.Core.Models;
using DesktopGridfinity.Core.Platform;
using DesktopGridfinity.CrossPlatform.Platform;

namespace DesktopGridfinity.CrossPlatform.Tests.Platform;

public sealed class HotkeyKeyMapTests
{
    [Fact]
    public void ToMacKeyCode_H_Is0x04() => Assert.Equal((ushort)0x04, HotkeyKeyMap.ToMacKeyCode(0x48));

    [Theory]
    [InlineData(0x41, 0x00)] // A
    [InlineData(0x30, 0x1D)] // 0
    [InlineData(0x70, 0x7A)] // F1
    [InlineData(0x7B, 0x6F)] // F12
    public void ToMacKeyCode_Table(int vk, int expected) => Assert.Equal((ushort)expected, HotkeyKeyMap.ToMacKeyCode(vk));

    [Fact]
    public void ToMacKeyCode_Unknown_IsNull() => Assert.Null(HotkeyKeyMap.ToMacKeyCode(0x87)); // F24: no Mac key

    [Fact]
    public void ToMacModifiers_MapsCarbonMasks() =>
        Assert.Equal(0x1000u | 0x0800u | 0x0200u | 0x0100u,
            HotkeyKeyMap.ToMacModifiers(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win));

    [Fact]
    public void ToX11Keysym_F24() => Assert.Equal(0xFFD5ul, HotkeyKeyMap.ToX11Keysym(0x87));

    [Theory]
    [InlineData(0x48, 0x68ul)] // 'H' → XK_h
    [InlineData(0x35, 0x35ul)] // '5'
    public void ToX11Keysym_LettersAndDigits(int vk, ulong expected) => Assert.Equal(expected, HotkeyKeyMap.ToX11Keysym(vk));

    [Fact]
    public void ToX11Modifiers_MapsMasks() =>
        Assert.Equal(1u | 4u | 8u | 64u,
            HotkeyKeyMap.ToX11Modifiers(HotkeyModifiers.Shift | HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win));

    [Fact]
    public void FormatDisplay_MacOS_UsesSymbols()
    {
        var cfg = new GlobalHotkeyConfig { Modifiers = HotkeyModifiers.Win | HotkeyModifiers.Shift | HotkeyModifiers.Alt | HotkeyModifiers.Control, VirtualKey = 0x48 };
        Assert.Equal("⌃⌥⇧⌘H", HotkeyKeyMap.FormatDisplay(cfg, HostOs.MacOS));
    }

    [Fact]
    public void FormatDisplay_Linux_UsesSuperForWinKey()
    {
        var cfg = new GlobalHotkeyConfig { Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Win, VirtualKey = 0x71 };
        Assert.Equal("Ctrl + Super + F2", HotkeyKeyMap.FormatDisplay(cfg, HostOs.Linux));
    }

    [Fact]
    public void FormatDisplay_Default_IsCtrlAltH() =>
        Assert.Equal("Ctrl + Alt + H", HotkeyKeyMap.FormatDisplay(new GlobalHotkeyConfig(), HostOs.Linux));
}
