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
}
