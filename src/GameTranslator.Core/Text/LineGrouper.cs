using System.Text.RegularExpressions;

namespace GameTranslator.Core.Text;

/// <summary>Joins wrapped lines into paragraphs and drops recognizer noise such as icons and counters.</summary>
public static partial class LineGrouper
{
    /// <summary>English lines score above 0.9. Arabic and icons misread as Latin letters stay below 0.8.</summary>
    private const float MinConfidence = 0.8f;
    private const double MaxGapToLineHeight = 0.6;
    private const double MaxHeightDifference = 0.3;
    private const double MinHorizontalOverlap = 0.5;
    private const double MinSharedHeight = 0.6;
    private const double MaxWordGapToLineHeight = 0.8;

    public static IReadOnlyList<TextBlock> Group(IReadOnlyList<OcrLine> lines)
    {
        var paragraphs = new List<List<OcrLine>>();
        foreach (var line in JoinFragments(lines.Where(l => l.Confidence >= MinConfidence)).Where(l => TwoLetters().IsMatch(l.Text)))
        {
            var paragraph = paragraphs.FirstOrDefault(p => Continues(p[^1].Bounds, line.Bounds));
            if (paragraph is null) paragraphs.Add([line]);
            else paragraph.Add(line);
        }
        return paragraphs.ConvertAll(ToBlock);
    }

    /// <summary>
    /// The reader sometimes returns a line word by word. Joins neighbours on the same line, from left to right,
    /// and returns the lines from top to bottom.
    /// </summary>
    private static IEnumerable<OcrLine> JoinFragments(IEnumerable<OcrLine> fragments)
    {
        var lines = new List<OcrLine>();
        foreach (var fragment in fragments.OrderBy(f => f.Bounds.X))
        {
            var left = lines.FindIndex(l => IsNextWord(l.Bounds, fragment.Bounds));
            if (left < 0) lines.Add(fragment);
            else lines[left] = new OcrLine($"{lines[left].Text.Trim()} {fragment.Text.Trim()}",
                Union(lines[left].Bounds, fragment.Bounds), Math.Min(lines[left].Confidence, fragment.Confidence));
        }
        return lines.OrderBy(l => l.Bounds.Y).ThenBy(l => l.Bounds.X);
    }

    private static bool IsNextWord(PixelRect left, PixelRect right)
    {
        var height = Math.Min(left.Height, right.Height);
        var sharedHeight = Math.Min(left.Y + left.Height, right.Y + right.Height) - Math.Max(left.Y, right.Y);
        var gap = right.X - (left.X + left.Width);
        return sharedHeight > MinSharedHeight * height && gap > -height && gap < MaxWordGapToLineHeight * height;
    }

    private static PixelRect Union(PixelRect a, PixelRect b)
    {
        int left = Math.Min(a.X, b.X), top = Math.Min(a.Y, b.Y);
        return new PixelRect(left, top,
            Math.Max(a.X + a.Width, b.X + b.Width) - left, Math.Max(a.Y + a.Height, b.Y + b.Height) - top);
    }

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
        return new TextBlock(
            string.Join(' ', lines.Select(l => l.Text.Trim())),
            lines.Select(l => l.Bounds).Aggregate(Union),
            (int)Math.Round(lines.Average(l => l.Bounds.Height)));
    }

    [GeneratedRegex("[A-Za-z]{2}")]
    private static partial Regex TwoLetters();
}
