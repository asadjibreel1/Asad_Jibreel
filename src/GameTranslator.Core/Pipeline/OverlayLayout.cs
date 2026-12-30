namespace GameTranslator.Core.Pipeline;

public static class OverlayLayout
{
    private const double FontToLineHeight = 0.8;

    /// <summary>Converts physical pixels to WPF units for a monitor with this display scale (1.5 = 150%).</summary>
    public static PixelRect ToDip(PixelRect px, double scale) => new(
        (int)Math.Round(px.X / scale),
        (int)Math.Round(px.Y / scale),
        (int)Math.Round(px.Width / scale),
        (int)Math.Round(px.Height / scale));

    /// <summary>
    /// Finds a font size that keeps the text inside the original box. Text that is still too long
    /// at the smallest size keeps the box width and grows downwards.
    /// </summary>
    /// <param name="heightAtFont">Height of the wrapped text at a font size, for the width of the box.</param>
    public static FitResult Fit(PixelRect box, int lineHeight, double minFont, Func<double, double> heightAtFont)
    {
        var font = Math.Max(minFont, FontToLineHeight * lineHeight);
        while (font > minFont && heightAtFont(font) > box.Height) font = Math.Max(minFont, font - 1);
        return new FitResult(font, Math.Max(box.Height, heightAtFont(font)));
    }
}

public readonly record struct FitResult(double FontSize, double Height);
