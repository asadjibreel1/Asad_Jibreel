using System.Text.RegularExpressions;

namespace GameTranslator.Core.Text;

/// <summary>
/// Cuts text into sentences. The translation model sometimes skips a sentence when it gets several at once.
/// </summary>
public static partial class SentenceSplitter
{
    private static readonly HashSet<string> Abbreviations =
        new(["Mr.", "Mrs.", "Ms.", "Dr.", "St.", "Jr.", "Sr.", "Prof.", "vs.", "Lv.", "Lvl."], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Split(string text)
    {
        var pieces = new List<string>();
        var start = 0;
        foreach (Match end in SentenceEnd().Matches(text))
        {
            var piece = text[start..end.Index].Trim();
            if (Abbreviations.Contains(piece[(piece.LastIndexOf(' ') + 1)..])) continue;
            if (piece.Length > 0) pieces.Add(piece);
            start = end.Index + end.Length;
        }

        var rest = text[start..].Trim();
        if (rest.Length > 0) pieces.Add(rest);
        return pieces;
    }

    /// <summary>The space after a sentence mark or a colon, with an optional closing quote or bracket between them.</summary>
    [GeneratedRegex("""(?<=[.!?…:]["'”’)\]]?)\s+""")]
    private static partial Regex SentenceEnd();
}
