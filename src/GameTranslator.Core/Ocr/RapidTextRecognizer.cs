using System.Runtime.InteropServices;
using GameTranslator.Core.Text;
using RapidOcrNet;
using SkiaSharp;

namespace GameTranslator.Core.Ocr;

/// <summary>Reads text with the PaddleOCR models that ship inside RapidOcrNet. Runs on the CPU.</summary>
public sealed class RapidTextRecognizer : ITextRecognizer, IDisposable
{
    private readonly RapidOcr _ocr = new();

    public RapidTextRecognizer()
    {
        // Full paths: the library's defaults are relative to the folder the app happened to be started from.
        var folder = Path.Combine(AppContext.BaseDirectory, "ocr");
        _ocr.InitModels(
            Path.Combine(folder, "ch_PP-OCRv5_mobile_det.onnx"),
            Path.Combine(folder, "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
            Path.Combine(folder, "latin_PP-OCRv5_rec_mobile_infer.onnx"),
            Path.Combine(folder, "ppocrv5_latin_dict.txt"),
            CpuSession.Options());
    }

    public async Task<IReadOnlyList<OcrLine>> RecognizeAsync(Frame frame, CancellationToken ct)
    {
        var pixels = GCHandle.Alloc(frame.Bgra, GCHandleType.Pinned);
        try
        {
            using var bitmap = new SKBitmap();
            var info = new SKImageInfo(frame.Width, frame.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            bitmap.InstallPixels(info, pixels.AddrOfPinnedObject(), frame.Stride);
            var result = await _ocr.DetectAsync(bitmap, RapidOcrOptions.Default, null, ct);
            return Array.ConvertAll(result.TextBlocks.ToArray(), ToLine);
        }
        finally { pixels.Free(); }
    }

    private static OcrLine ToLine(RapidOcrNet.TextBlock block)
    {
        var left = block.BoxPoints.Min(p => p.X);
        var top = block.BoxPoints.Min(p => p.Y);
        var bounds = new PixelRect(left, top, block.BoxPoints.Max(p => p.X) - left, block.BoxPoints.Max(p => p.Y) - top);
        var confidence = block.CharScores is { Length: > 0 } scores ? scores.Average() : 0f;
        return new OcrLine(block.Text ?? "", bounds, confidence);
    }

    public void Dispose() => _ocr.Dispose();
}
