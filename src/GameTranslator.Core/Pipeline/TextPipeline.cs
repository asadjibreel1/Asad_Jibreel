using GameTranslator.Core.Ocr;
using GameTranslator.Core.Text;
using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Pipeline;

/// <summary>Arabic text and the place of the English it replaces.</summary>
public sealed record TranslatedBlock(string Original, string Arabic, PixelRect Bounds, int LineHeight);

/// <summary>From a picture of the screen to placed Arabic text.</summary>
public sealed class TextPipeline(ITextRecognizer recognizer, ITranslator translator, Glossary glossary, TranslationCache cache)
{
    public async Task<IReadOnlyList<TranslatedBlock>> RunAsync(Frame frame, CancellationToken ct)
    {
        var lines = await recognizer.RecognizeAsync(frame, ct);
        return await Task.Run(() => TranslateBlocks(LineGrouper.Group(lines), ct), ct);
    }

    /// <summary>Blocks that cannot be translated are left out, so the original stays readable on screen.</summary>
    public IReadOnlyList<TranslatedBlock> TranslateBlocks(IReadOnlyList<TextBlock> blocks, CancellationToken ct)
    {
        var translated = new List<TranslatedBlock>(blocks.Count);
        foreach (var block in blocks)
        {
            try
            {
                var arabic = string.Join(' ', SentenceSplitter.Split(block.Text).Select(s => Translate(s, ct)));
                if (!string.IsNullOrWhiteSpace(arabic))
                    translated.Add(new TranslatedBlock(block.Text, arabic, block.Bounds, block.LineHeight));
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // One bad block must not hide the rest of the screen.
            }
        }
        return translated;
    }

    private string Translate(string sentence, CancellationToken ct)
    {
        if (sentence.EndsWith(':')) return Translate(sentence[..^1], ct) + ":";
        if (glossary.TryGet(sentence, out var known)) return known;

        var normal = WithoutAllCapitals(sentence);
        if (cache.TryGet(normal, out var remembered)) return remembered;

        var arabic = WithEndMark(translator.Translate(normal, ct), sentence);
        cache.Add(normal, arabic);
        return arabic;
    }

    /// <summary>The model sometimes drops the last mark, which would run two sentences together.</summary>
    private static string WithEndMark(string arabic, string english) =>
        arabic.Length == 0 || !char.IsLetterOrDigit(arabic[^1]) ? arabic : english[^1] switch
        {
            '?' => arabic + "؟",
            '.' or '!' or '…' => arabic + english[^1],
            _ => arabic,
        };

    /// <summary>Menus are often written in capitals, which the model reads as names or codes.</summary>
    private static string WithoutAllCapitals(string text) =>
        text.Length > 3 && !text.Any(char.IsLower) ? text[0] + text[1..].ToLowerInvariant() : text;
}
