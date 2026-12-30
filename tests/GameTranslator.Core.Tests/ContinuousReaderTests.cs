using GameTranslator.Core.Pipeline;
using GameTranslator.Core.Text;
using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

public class ContinuousReaderTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(330);

    private readonly FakeTranslator _translator = new();
    private readonly Dictionary<byte, string> _texts = [];
    private readonly FakeRecognizer _recognizer;
    private readonly ContinuousReader _reader;
    private TimeSpan _now;

    public ContinuousReaderTests()
    {
        _recognizer = new FakeRecognizer(f => _texts[f.Bgra[0]]);
        _reader = new ContinuousReader(new TextPipeline(_recognizer, _translator, Glossary.LoadDefault(),
            new TranslationCache(Path.Combine(Directory.CreateTempSubdirectory().FullName, "cache.jsonl"))), _recognizer);
    }

    /// <summary>A picture filled with one shade, on which the fake recognizer reads the given text.</summary>
    private async Task<IReadOnlyList<TranslatedBlock>?> Show(byte shade, string text)
    {
        _texts[shade] = text;
        var pixels = new byte[128 * 64 * 4];
        Array.Fill(pixels, shade);
        var result = await _reader.TickAsync(new Frame(pixels, 128, 64, 128 * 4), _now, default);
        _now += Tick;
        return result;
    }

    [Fact]
    public async Task Identical_frames_run_ocr_once()
    {
        for (var i = 0; i < 10; i++) await Show(50, "Find the key.");
        Assert.Equal(1, _recognizer.Calls);
    }

    [Fact]
    public async Task Typewriter_text_translates_once_when_settled()
    {
        Assert.Null(await Show(20, "Hi"));
        Assert.Null(await Show(60, "Higher be"));
        Assert.Null(await Show(100, "Higher beings"));
        Assert.Equal("<Higher beings>", Assert.Single((await Show(100, "Higher beings"))!).Arabic);
        Assert.Equal(["Higher beings"], _translator.Asked);
    }

    [Fact]
    public async Task Long_typewriter_text_is_not_translated_half_way()
    {
        string[] steps = ["Higher", "Higher beings", "Higher beings these", "Higher beings these words", "Higher beings these words are"];
        for (var i = 0; i < steps.Length; i++) Assert.Null(await Show((byte)(20 + 40 * i), steps[i]));
        Assert.NotNull(await Show(180, steps[^1]));
        Assert.Equal([steps[^1]], _translator.Asked);
    }

    [Fact]
    public async Task Animated_background_still_translates()
    {
        IReadOnlyList<TranslatedBlock>? result = null;
        for (var i = 0; result is null && _now <= TimeSpan.FromSeconds(1.5); i++) result = await Show((byte)(i % 2 == 0 ? 20 : 200), "Find the key.");
        Assert.Equal("<Find the key.>", Assert.Single(result!).Arabic);
    }

    [Fact]
    public async Task Animated_background_with_settled_text_is_read_rarely_and_reported_once()
    {
        var reported = 0;
        for (var i = 0; i < 30; i++) if (await Show((byte)(i % 2 == 0 ? 20 : 200), "Find the key.") is not null) reported++;
        Assert.Equal(1, reported);
        Assert.InRange(_recognizer.Calls, 2, 12);
    }

    [Fact]
    public async Task Text_gone_returns_empty_once()
    {
        await Show(50, "Find the key."); await Show(50, "Find the key.");
        Assert.Null(await Show(150, ""));
        Assert.Empty((await Show(150, ""))!);
        Assert.Null(await Show(150, ""));
    }

    [Fact]
    public async Task The_same_text_on_a_new_picture_is_not_reported_again()
    {
        await Show(50, "Find the key."); Assert.NotNull(await Show(50, "Find the key."));
        await Show(150, "Find the key."); Assert.Null(await Show(150, "Find the key."));
    }
}
