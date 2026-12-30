using GameTranslator.Core;
using GameTranslator.Core.Pipeline;

namespace GameTranslator.Core.Tests;

public class OverlayLayoutTests
{
    [Theory]
    [InlineData(1.0, 300, 150, 600, 60)]
    [InlineData(1.5, 200, 100, 400, 40)]
    public void ToDip_divides_by_monitor_scale(double scale, int x, int y, int w, int h) =>
        Assert.Equal(new PixelRect(x, y, w, h), OverlayLayout.ToDip(new(300, 150, 600, 60), scale));

    [Fact]
    public void Crop_copies_only_the_requested_pixels()
    {
        var f = new Frame(Enumerable.Range(0, 64).Select(i => (byte)i).ToArray(), 4, 4, 16);
        var c = f.Crop(new(1, 1, 2, 2));
        Assert.Equal((2, 2), (c.Width, c.Height));
        Assert.Equal(20, c.Bgra[0]);
        Assert.Equal(36, c.Bgra[c.Stride]);
    }

    /// <summary>Text that needs this many pixels of height for every unit of font size.</summary>
    private static FitResult Fit(double heightPerFontUnit) =>
        OverlayLayout.Fit(new(0, 0, 400, 40), lineHeight: 40, minFont: 14, font => font * heightPerFontUnit);

    [Fact]
    public void Text_that_fits_keeps_the_size_of_the_original() => Assert.Equal(new FitResult(32, 40), Fit(1.2));

    [Fact]
    public void Longer_text_shrinks_until_it_fits()
    {
        var fit = Fit(2);
        Assert.Equal(20, fit.FontSize);
        Assert.Equal(40, fit.Height);
    }

    [Fact]
    public void Very_long_text_stops_at_the_smallest_font_and_grows_down() => Assert.Equal(new FitResult(14, 140), Fit(10));

    [Fact]
    public void Tiny_originals_are_shown_at_the_smallest_font() =>
        Assert.Equal(14, OverlayLayout.Fit(new(0, 0, 100, 10), 10, 14, f => f).FontSize);
}
