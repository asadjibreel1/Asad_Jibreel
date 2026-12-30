using System.Text.RegularExpressions;

namespace GameTranslator.Core.Text;

/// <summary>Joins wrapped lines into paragraphs and drops recognizer noise such as icons and counters.</summary>
public static partial class LineGrouper
{
    private const float MinConfidence = 0.5f;
    private const double MaxGapToLineHeight = 0.6;
    private const double MaxHeightDifference = 0.3;
    private const double MinHorizontalOverlap = 0.5;

    public static IReadOnlyList<TextBlock> Group(IReadOnlyList<OcrLine> lines)
    {
        var paragraphs = new List<List<OcrLine>>();
        foreach (var line in lines.Where(IsText).OrderBy(l => l.Bounds.Y).ThenBy(l => l.Bounds.X))
        {
            var paragraph = paragraphs.FirstOrDefault(p => Continues(p[^1].Bounds, line.Bounds));
            if (paragraph is null) paragraphs.Add([line]);
            else paragraph.Add(line);
        }
        return paragraphs.ConvertAll(ToBlock);
    }

    private static bool IsText(OcrLine line) =>
        line.Confidence >= MinConfidence && TwoLetters().IsMatch(line.Text);

    private static bool Continues(PixelRect above, PixelRect below)
    {
        var gap = below.Y - (above.Y + above.Height);
        var taller = Math.Max(above.Height, below.Height);
        var overlap = Math.Min(above.X + above.Width, below.X + below.Width) - Math.Max(above.X, below.X);

        return below.Y > above.Y + above.Height / 2
            && gap < MaxGapToLineHeight * Math.Min(above.Height, below.Height)
            && Math.Abs(above.Height - below.Height) < MaxHeightDifference * taller
            && overlap > MinHorizontalOverlap * Math.Min(above.Width, below.Width);
    }

    private static TextBlock ToBlock(List<OcrLine> lines)
    {
        var left = lines.Min(l => l.Bounds.X);
        var top = lines.Min(l => l.Bounds.Y);
        var right = lines.Max(l => l.Bounds.X + l.Bounds.Width);
        var bottom = lines.Max(l => l.Bounds.Y + l.Bounds.Height);
        return new TextBlock(
            string.Join(' ', lines.Select(l => l.Text.Trim())),
            new PixelRect(left, top, right - left, bottom - top),
            (int)Math.Round(lines.Average(l => l.Bounds.Height)));
    }

    [GeneratedRegex("[A-Za-z]{2}")]
    private static partial Regex TwoLetters();
}
