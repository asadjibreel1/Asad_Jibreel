using GameTranslator.Core.Text;

namespace GameTranslator.Core.Ocr;

public interface ITextRecognizer
{
    Task<IReadOnlyList<OcrLine>> RecognizeAsync(Frame frame, CancellationToken ct);
}
