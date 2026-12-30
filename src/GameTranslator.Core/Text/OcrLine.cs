namespace GameTranslator.Core.Text;

/// <summary>One line of text as the recognizer saw it. Confidence is 0 to 1.</summary>
public sealed record OcrLine(string Text, PixelRect Bounds, float Confidence);
