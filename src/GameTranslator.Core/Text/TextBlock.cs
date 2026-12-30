namespace GameTranslator.Core.Text;

/// <summary>A paragraph or a single menu item, ready to translate as one piece.</summary>
public sealed record TextBlock(string Text, PixelRect Bounds, int LineHeight);
