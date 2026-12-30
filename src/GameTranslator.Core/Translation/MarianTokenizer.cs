using System.Text.Json;
using Microsoft.ML.Tokenizers;

namespace GameTranslator.Core.Translation;

/// <summary>
/// Text to model numbers and back. SentencePiece only cuts the text into pieces;
/// the numbers come from vocab.json, which this model numbers differently.
/// </summary>
public sealed class MarianTokenizer
{
    public const long EndOfSentence = 25897;
    public const long Padding = 61246;
    private const char WordStart = '▁';

    private readonly SentencePieceTokenizer _pieces;
    private readonly Dictionary<string, long> _ids;
    private readonly string[] _byId;
    private readonly long _target;
    private readonly long _unknown;

    public MarianTokenizer(string modelDir)
    {
        using var source = File.OpenRead(Path.Combine(modelDir, "source.spm"));
        _pieces = SentencePieceTokenizer.Create(source, addBeginningOfSentence: false, addEndOfSentence: false);

        using var vocabulary = File.OpenRead(Path.Combine(modelDir, "vocab.json"));
        _ids = JsonSerializer.Deserialize<Dictionary<string, long>>(vocabulary)!;
        _byId = new string[_ids.Values.Max() + 1];
        foreach (var (piece, id) in _ids) _byId[id] = piece;
        _target = _ids[">>ara<<"];
        _unknown = _ids["<unk>"];
    }

    public long[] Encode(string text) =>
        [_target, .. Pieces(text).Select(p => _ids.GetValueOrDefault(p, _unknown)), EndOfSentence];

    public string Decode(IReadOnlyList<long> ids) =>
        string.Concat(ids.Where(id => id != _unknown).Select(id => _byId[id])).Replace(WordStart, ' ').Trim();

    internal IReadOnlyList<string> Pieces(string text) =>
        [.. _pieces.EncodeToTokens(text, out _, addBeginningOfSentence: false, addEndOfSentence: false).Select(t => t.Value)];
}
