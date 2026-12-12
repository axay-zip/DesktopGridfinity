using System.Globalization;

namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// Parses and formats hex colour strings: "#RGB", "#RRGGBB" and "#AARRGGBB" (leading '#' optional).
/// </summary>
public static class ColorHex
{
    public static bool TryParse(string? hex, out Rgba color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        var s = hex.Trim();
        if (s.StartsWith('#'))
            s = s[1..];

        if (!uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v))
            return false;

        switch (s.Length)
        {
            case 3:
                color = new Rgba(Expand(v >> 8), Expand(v >> 4), Expand(v));
                return true;
            case 6:
                color = new Rgba((byte)(v >> 16), (byte)(v >> 8), (byte)v);
                return true;
            case 8:
                color = new Rgba((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)(v >> 24));
                return true;
            default:
                return false;
        }

        static byte Expand(uint nibble) => (byte)((nibble & 0xF) * 0x11);
    }

    public static Rgba ParseOrDefault(string? hex, Rgba fallback) =>
        TryParse(hex, out var c) ? c : fallback;

    public static string ToHex(Rgba c) => c.A == 255
        ? $"#{c.R:X2}{c.G:X2}{c.B:X2}"
        : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
}
