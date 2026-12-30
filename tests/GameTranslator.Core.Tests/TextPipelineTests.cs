using GameTranslator.Core.Ocr;
using GameTranslator.Core.Pipeline;
using GameTranslator.Core.Text;
using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

internal sealed class FakeTranslator : ITranslator
{
    public List<string> Asked { get; } = [];
    public Dictionary<string, string> Answers { get; } = [];
    public string Translate(string sentence, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Asked.Add(sentence);
        if (Answers.TryGetValue(sentence, out var answer)) return answer;
        return sentence.Contains("boom") ? throw new InvalidOperationException("model failed") : $"<{sentence}>";
    }
}

internal sealed class FakeRecognizer(Func<Frame, string> read) : ITextRecognizer
{
    public int Calls { get; private set; }
    public Task<IReadOnlyList<OcrLine>> RecognizeAsync(Frame frame, CancellationToken ct)
    {
        Calls++;
        var text = read(frame);
        return Task.FromResult<IReadOnlyList<OcrLine>>(text == "" ? [] : [new OcrLine(text, new(10, 20, 300, 30), .95f)]);
    }
}

public class TextPipelineTests
{
    private static readonly Frame Screen = new(new byte[4], 1, 1, 4);
    private readonly FakeTranslator _translator = new();

    private TextPipeline Pipeline(string onScreen = "") => new(
        new FakeRecognizer(_ => onScreen), _translator, Glossary.LoadDefault(),
        new TranslationCache(Path.Combine(Directory.CreateTempSubdirectory().FullName, "cache.jsonl")));

    private static TextBlock Block(string text) => new(text, new(0, 0, 100, 30), 30);
    private string Arabic(string english) => Assert.Single(Pipeline().TranslateBlocks([Block(english)], default)).Arabic;

    [Fact]
    public async Task Turns_a_screen_into_placed_arabic()
    {
        var block = Assert.Single(await Pipeline("Find the key.").RunAsync(Screen, default));
        Assert.Equal(new TranslatedBlock("Find the key.", "<Find the key.>", new(10, 20, 300, 30), 30), block);
    }

    [Fact]
    public void Glossary_goes_before_the_model()
    {
        Assert.Equal("حفظ", Arabic("Save"));
        Assert.Empty(_translator.Asked);
    }

    [Fact]
    public void The_same_sentence_is_translated_once()
    {
        var pipeline = Pipeline();
        pipeline.TranslateBlocks([Block("Run away!")], default);
        pipeline.TranslateBlocks([Block("Run away!")], default);
        Assert.Single(_translator.Asked);
    }

    [Fact]
    public void Sentences_are_translated_apart_and_joined() => Assert.Equal("<Who are you?> <Run!>", Arabic("Who are you? Run!"));

    [Fact]
    public void The_colon_after_a_speaker_or_label_is_kept() => Assert.Equal("اكتملت المهمة: <The Lost Sword>", Arabic("Quest completed: The Lost Sword"));

    [Theory]
    [InlineData("Run away.", "اهرب", "اهرب.")]
    [InlineData("Who is he?", "من هو", "من هو؟")]
    [InlineData("Run away!", "اهرب!", "اهرب!")]
    [InlineData("Run away", "اهرب", "اهرب")]
    public void The_end_mark_is_put_back_when_the_model_drops_it(string en, string fromModel, string ar)
    {
        _translator.Answers[en] = fromModel;
        Assert.Equal(ar, Arabic(en));
    }

    [Fact]
    public void All_capitals_are_translated_as_a_normal_sentence()
    {
        Arabic("FIND THE LOST SWORD");
        Assert.Equal(["Find the lost sword"], _translator.Asked);
    }

    [Fact]
    public void One_failing_block_does_not_lose_the_others()
    {
        var result = Pipeline().TranslateBlocks([Block("boom now"), Block("Run away!")], default);
        Assert.Equal("Run away!", Assert.Single(result).Original);
    }

    [Fact]
    public void Cancelling_stops_everything() =>
        Assert.ThrowsAny<OperationCanceledException>(() => Pipeline().TranslateBlocks([Block("Run away!")], new CancellationToken(true)));
}

[Collection("model")]
public class WholePathTests(ModelFixture model)
{
    [Fact]
    public async Task Reads_and_translates_a_real_picture()
    {
        using var recognizer = new RapidTextRecognizer();
        var pipeline = new TextPipeline(recognizer, model.Translator, Glossary.LoadDefault(),
            new TranslationCache(Path.Combine(Directory.CreateTempSubdirectory().FullName, "cache.jsonl")));
        var block = Assert.Single(await pipeline.RunAsync(RapidTextRecognizerTests.Load("cellar.png"), default));
        Assert.StartsWith("ابحث عن المفتاح القديم في القبو", block.Arabic);
    }
}
