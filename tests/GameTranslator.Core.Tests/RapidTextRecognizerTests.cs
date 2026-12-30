using GameTranslator.Core.Ocr;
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
        Assert.InRange(line.Bounds.Height, 25, 60);
    }

    [Fact]
    public async Task A_screen_without_text_gives_nothing()
    {
        using var recognizer = new RapidTextRecognizer();
        Assert.Empty(await recognizer.RecognizeAsync(new Frame(new byte[640 * 360 * 4], 640, 360, 640 * 4), default));
    }
}
