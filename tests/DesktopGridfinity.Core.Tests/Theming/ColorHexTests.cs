using DesktopGridfinity.Core.Theming;

namespace DesktopGridfinity.Core.Tests.Theming;

public sealed class ColorHexTests
{
    [Theory]
    [InlineData("#0078D4", 0x00, 0x78, 0xD4, 0xFF)]
    [InlineData("0078D4", 0x00, 0x78, 0xD4, 0xFF)]
    [InlineData("#F0A", 0xFF, 0x00, 0xAA, 0xFF)]
    [InlineData("#800078D4", 0x00, 0x78, 0xD4, 0x80)]
    [InlineData("  #0078d4 ", 0x00, 0x78, 0xD4, 0xFF)]
    public void TryParse_AcceptsSupportedForms(string hex, byte r, byte g, byte b, byte a)
    {
        Assert.True(ColorHex.TryParse(hex, out var c));
        Assert.Equal(new Rgba(r, g, b, a), c);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("blue")]
    [InlineData("#GG0000")]
    [InlineData("#12345")]
    public void TryParse_RejectsInvalid(string? hex)
    {
        Assert.False(ColorHex.TryParse(hex, out _));
    }

    [Fact]
    public void ParseOrDefault_ReturnsFallbackForInvalid()
    {
        var fallback = new Rgba(1, 2, 3);
        Assert.Equal(fallback, ColorHex.ParseOrDefault("nope", fallback));
    }

    [Fact]
    public void ToHex_OpaqueColour_IsSixDigits()
    {
        Assert.Equal("#0078D4", ColorHex.ToHex(new Rgba(0, 0x78, 0xD4)));
    }

    [Fact]
    public void ToHex_TranslucentColour_IsEightDigits()
    {
        Assert.Equal("#800078D4", ColorHex.ToHex(new Rgba(0, 0x78, 0xD4, 0x80)));
    }
}
