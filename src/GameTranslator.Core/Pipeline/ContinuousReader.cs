using GameTranslator.Core.Ocr;
using GameTranslator.Core.Text;

namespace GameTranslator.Core.Pipeline;

/// <summary>
/// Follows a dialogue box. Waits until the text has finished appearing, and reads the picture as rarely as it can.
/// Call it from one place at a time.
/// </summary>
public sealed class ContinuousReader(TextPipeline pipeline, ITextRecognizer recognizer)
{
    /// <summary>After this much movement the background is taken to be animated, so we stop waiting for a still picture.</summary>
    private static readonly TimeSpan PatienceWithMovement = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan PauseBetweenRereads = TimeSpan.FromSeconds(1);

    private byte[]? _lastThumbnail;
    private TimeSpan _nextRead;
    private bool _moving;
    private bool _stillPictureRead;
    private string? _textWhileMoving;
    private string _lastReported = "";

    /// <summary>Null means nothing changed. An empty list means the text is gone.</summary>
    public async Task<IReadOnlyList<TranslatedBlock>?> TickAsync(Frame frame, TimeSpan now, CancellationToken ct)
    {
        var thumbnail = Thumbnail.Of(frame);
        var changed = _lastThumbnail is null || Thumbnail.Differ(_lastThumbnail, thumbnail);
        _lastThumbnail = thumbnail;
        return changed ? await WhileMovingAsync(frame, now, ct) : await WhileStillAsync(frame, ct);
    }

    private async Task<IReadOnlyList<TranslatedBlock>?> WhileStillAsync(Frame frame, CancellationToken ct)
    {
        _moving = false;
        if (_stillPictureRead) return null;
        var blocks = await ReadAsync(frame, ct);
        _stillPictureRead = true;
        return await ReportAsync(blocks, ct);
    }

    private async Task<IReadOnlyList<TranslatedBlock>?> WhileMovingAsync(Frame frame, TimeSpan now, CancellationToken ct)
    {
        _stillPictureRead = false;
        if (!_moving)
        {
            _moving = true;
            _nextRead = now + PatienceWithMovement;
            _textWhileMoving = null;
        }
        if (now < _nextRead) return null;

        var blocks = await ReadAsync(frame, ct);
        var text = TextOf(blocks);
        var settled = text == _textWhileMoving;
        _textWhileMoving = text;
        if (text == _lastReported) _nextRead = now + PauseBetweenRereads;
        return settled ? await ReportAsync(blocks, ct) : null;
    }

    private async Task<IReadOnlyList<TextBlock>> ReadAsync(Frame frame, CancellationToken ct) =>
        LineGrouper.Group(await recognizer.RecognizeAsync(frame, ct));

    private async Task<IReadOnlyList<TranslatedBlock>?> ReportAsync(IReadOnlyList<TextBlock> blocks, CancellationToken ct)
    {
        var text = TextOf(blocks);
        if (text == _lastReported) return null;
        var translated = await Task.Run(() => pipeline.TranslateBlocks(blocks, ct), ct);
        _lastReported = text;
        return translated;
    }

    private static string TextOf(IReadOnlyList<TextBlock> blocks) => string.Join('\n', blocks.Select(b => b.Text));
}
