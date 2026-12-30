using GameTranslator.Core.Ocr;
using GameTranslator.Core.Text;
using SkiaSharp;

namespace GameTranslator.Core.Tests;

public class RapidTextRecognizerTests
{
    internal static Frame Load(string name)
    {
        using var decoded = SKBitmap.Decode(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
        using var bitmap = decoded.Copy(SKColorType.Bgra8888);
        return new Frame(bitmap.Bytes, bitmap.Width, bitmap.Height, bitmap.RowBytes);
    }

    [Fact]
    public async Task Reads_a_line_and_its_position()
    {
        using var recognizer = new RapidTextRecognizer();
        var line = Assert.Single(await recognizer.RecognizeAsync(Load("cellar.png"), default));
        Assert.Equal("Find the old key in the cellar.", line.Text);
        Assert.True(line.Confidence > .8f);
        Assert.InRange(line.Bounds.X, 180, 210);
        Assert.InRange(line.Bounds.Y, 285, 315);
        Assert.InRange(line.Bounds.Height, 25, 70); // The reader leaves some air around the 34 pixel letters.
    }

    [Fact]
    public async Task A_screen_without_text_gives_nothing()
    {
        using var recognizer = new RapidTextRecognizer();
        Assert.Empty(await recognizer.RecognizeAsync(new Frame(new byte[640 * 360 * 4], 640, 360, 640 * 4), default));
    }

    /// <summary>Screen captures can come with a meaningless alpha of zero, which is not transparency.</summary>
    [Fact]
    public async Task Ignores_the_alpha_channel()
    {
        var frame = Load("cellar.png");
        for (var i = 3; i < frame.Bgra.Length; i += 4) frame.Bgra[i] = 0;
        using var recognizer = new RapidTextRecognizer();
        Assert.Equal("Find the old key in the cellar.", Assert.Single(await recognizer.RecognizeAsync(frame, default)).Text);
    }

    [Fact]
    public async Task Reads_small_text_on_a_full_hd_screen()
    {
        using var recognizer = new RapidTextRecognizer();
        var line = Assert.Single(await recognizer.RecognizeAsync(Load("small-text.png"), default));
        Assert.Equal("This can be caused by a problem in the program.", line.Text);
    }

    /// <summary>The reader only knows Latin letters and turns Arabic into Latin nonsense.</summary>
    [Fact]
    public async Task Arabic_already_on_screen_is_left_alone()
    {
        using var recognizer = new RapidTextRecognizer();
        Assert.Empty(LineGrouper.Group(await recognizer.RecognizeAsync(Load("arabic-window.png"), default)));
    }
}
