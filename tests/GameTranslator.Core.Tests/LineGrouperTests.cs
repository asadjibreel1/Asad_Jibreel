using GameTranslator.Core.Text;

namespace GameTranslator.Core.Tests;

public class LineGrouperTests
{
    private static OcrLine L(string t, int x, int y, int w = 400, int h = 30, float c = .95f) => new(t, new(x, y, w, h), c);

    [Fact]
    public void Joins_wrapped_lines_of_one_paragraph()
    {
        var b = Assert.Single(LineGrouper.Group([L("The bridge is out. We'll", 100, 100), L("have to go around.", 100, 136)]));
        Assert.Equal("The bridge is out. We'll have to go around.", b.Text);
        Assert.Equal(new PixelRect(100, 100, 400, 66), b.Bounds);
        Assert.Equal(30, b.LineHeight);
    }

    [Fact]
    public void Joins_a_paragraph_whose_lines_arrive_out_of_order()
    {
        var b = Assert.Single(LineGrouper.Group([L("have to go around.", 100, 136), L("The bridge is out. We'll", 100, 100)]));
        Assert.Equal("The bridge is out. We'll have to go around.", b.Text);
    }

    [Fact]
    public void Joins_a_line_that_was_read_word_by_word()
    {
        var b = Assert.Single(LineGrouper.Group([
            L("cold.", 310, 138, 80), L("Rest", 100, 102, 70), L("here", 184, 100, 72), L("a while.", 270, 101, 110),
            L("It is", 100, 136, 80), L("dark and", 190, 137, 110)]));
        Assert.Equal("Rest here a while. It is dark and cold.", b.Text);
    }

    [Fact]
    public void Keeps_menu_items_apart() =>
        Assert.Equal(3, LineGrouper.Group([L("Continue", 100, 100, 120), L("Options", 100, 170, 110), L("Quit", 100, 240, 60)]).Count);

    [Fact]
    public void Keeps_side_by_side_columns_apart() =>
        Assert.Equal(2, LineGrouper.Group([L("Map", 100, 100, 80), L("Inventory", 700, 100, 150)]).Count);

    [Fact]
    public void Keeps_a_large_title_apart_from_the_text_below_it() =>
        Assert.Equal(2, LineGrouper.Group([L("Mothwing Cloak", 100, 100, 400, 60), L("Allows the wearer to dash.", 100, 170)]).Count);

    [Theory]
    [InlineData("|||", .95f)]
    [InlineData("12/40", .95f)]
    [InlineData("Qx~", .30f)]
    [InlineData("E", .95f)]
    public void Drops_noise(string text, float conf) => Assert.Empty(LineGrouper.Group([L(text, 0, 0, 40, 30, conf)]));
}
