namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// Platform-neutral 8-bit-per-channel colour with straight (non-premultiplied) alpha.
/// </summary>
public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    public Rgba WithAlpha(byte a) => this with { A = a };

    /// <summary>
    /// Blends this colour over an opaque background and returns the resulting opaque colour.
    /// </summary>
    public Rgba CompositeOver(Rgba opaqueBackground)
    {
        var t = A / 255.0;
        return new Rgba(
            Blend(R, opaqueBackground.R, t),
            Blend(G, opaqueBackground.G, t),
            Blend(B, opaqueBackground.B, t));

        static byte Blend(byte fg, byte bg, double alpha) => (byte)Math.Round(fg * alpha + bg * (1.0 - alpha));
    }

    /// <summary>
    /// WCAG 2.x contrast ratio between two colours, both treated as opaque.
    /// </summary>
    public static double ContrastRatio(Rgba a, Rgba b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>
    /// Linear interpolation per channel (t=0 → a, t=1 → b), rounded to the nearest integer; alpha is taken from <paramref name="a"/>.
    /// </summary>
    public static Rgba Mix(Rgba a, Rgba b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return new Rgba(Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t), a.A);

        static byte Lerp(byte x, byte y, double f) => (byte)Math.Round(x + (y - x) * f);
    }

    /// <summary>
    /// Returns <paramref name="color"/> mixed toward <paramref name="toward"/> just enough to reach
    /// <paramref name="minRatio"/> contrast with <paramref name="text"/> (unchanged if it already does).
    /// </summary>
    public static Rgba EnsureContrast(Rgba color, Rgba text, double minRatio, Rgba toward)
    {
        if (ContrastRatio(color, text) >= minRatio)
            return color;
        if (ContrastRatio(toward, text) < minRatio)
            return toward;

        double lo = 0.0, hi = 1.0;
        for (var i = 0; i < 24; i++)
        {
            var mid = (lo + hi) / 2;
            if (ContrastRatio(Mix(color, toward, mid), text) >= minRatio) hi = mid;
            else lo = mid;
        }
        return Mix(color, toward, hi);
    }

    internal static double RelativeLuminance(Rgba c) =>
        0.2126 * Linearize(c.R) + 0.7152 * Linearize(c.G) + 0.0722 * Linearize(c.B);

    private static double Linearize(byte channel)
    {
        var s = channel / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
