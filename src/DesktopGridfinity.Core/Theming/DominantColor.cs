namespace DesktopGridfinity.Core.Theming;

/// <summary>
/// Finds the most common colour of an image, ignoring near-black and near-white pixels.
/// </summary>
public static class DominantColor
{
    private const int TargetSamples = 65_536;
    private const double MinLuminance = 0.08;
    private const double MaxLuminance = 0.92;

    /// <param name="pixels">Bgra32 pixel data, tightly packed (stride = width * 4).</param>
    public static Rgba FromBgra32(ReadOnlySpan<byte> pixels, int width, int height)
    {
        var total = width * height;
        if (width <= 0 || height <= 0 || pixels.Length < total * 4)
            return new Rgba(0, 0, 0);

        var step = total <= TargetSamples ? 1 : (int)Math.Ceiling(total / (double)TargetSamples);

        var counts = new int[4096];
        var sumR = new long[4096];
        var sumG = new long[4096];
        var sumB = new long[4096];
        var allCounts = new int[4096];
        var allR = new long[4096];
        var allG = new long[4096];
        var allB = new long[4096];
        var kept = 0;

        for (var i = 0; i < total; i += step)
        {
            var o = i * 4;
            byte b = pixels[o], g = pixels[o + 1], r = pixels[o + 2];
            var bucket = (r >> 4) << 8 | (g >> 4) << 4 | (b >> 4);

            allCounts[bucket]++;
            allR[bucket] += r;
            allG[bucket] += g;
            allB[bucket] += b;

            var lum = Rgba.RelativeLuminance(new Rgba(r, g, b));
            if (lum < MinLuminance || lum > MaxLuminance) continue;

            counts[bucket]++;
            sumR[bucket] += r;
            sumG[bucket] += g;
            sumB[bucket] += b;
            kept++;
        }

        // Every sampled pixel was too dark or too light: fall back to all pixels.
        if (kept == 0)
        {
            counts = allCounts;
            sumR = allR;
            sumG = allG;
            sumB = allB;
        }

        var best = 0;
        for (var k = 1; k < counts.Length; k++)
            if (counts[k] > counts[best]) best = k;

        var n = counts[best];
        if (n == 0) return new Rgba(0, 0, 0);
        return new Rgba(
            (byte)Math.Round(sumR[best] / (double)n),
            (byte)Math.Round(sumG[best] / (double)n),
            (byte)Math.Round(sumB[best] / (double)n));
    }
}
