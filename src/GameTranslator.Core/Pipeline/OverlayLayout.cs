namespace GameTranslator.Core.Pipeline;

public static class OverlayLayout
{
    /// <summary>Converts physical pixels to WPF units for a monitor with this display scale (1.5 = 150%).</summary>
    public static PixelRect ToDip(PixelRect px, double scale) => new(
        (int)Math.Round(px.X / scale),
        (int)Math.Round(px.Y / scale),
        (int)Math.Round(px.Width / scale),
        (int)Math.Round(px.Height / scale));
}
