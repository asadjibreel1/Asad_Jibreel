namespace GameTranslator.Core.Translation;

/// <summary>Keeps the few most likely translations while they grow token by token.</summary>
internal sealed class BeamSearch
{
    private readonly int _beams;
    private readonly List<(double Score, List<long> Tokens)> _finished = [];
    private List<long>[] _sequences;
    private double[] _scores;

    public BeamSearch(int beams)
    {
        _beams = beams;
        _sequences = [.. Enumerable.Range(0, beams).Select(_ => new List<long>())];
        // All beams start equal, so only the first may be extended, or they would all stay the same.
        _scores = [0, .. Enumerable.Repeat(double.NegativeInfinity, beams - 1)];
        Parents = new int[beams];
    }

    /// <summary>For each current beam, which beam of the previous step it grew from.</summary>
    public int[] Parents { get; private set; }

    public long[] LastTokens() => Array.ConvertAll(_sequences, s => s.Count == 0 ? MarianTokenizer.Padding : s[^1]);

    /// <summary>Takes the scores for the next token of every beam. Returns true when the search is over.</summary>
    public bool Advance(ReadOnlySpan<float> logits)
    {
        var sequences = new List<List<long>>(_beams);
        var scores = new List<double>(_beams);
        var parents = new List<int>(_beams);

        // Every beam can finish at most once per step, so twice the beams always leaves enough to go on with.
        foreach (var (score, beam, token) in BestCandidates(logits, 2 * _beams))
        {
            if (token == MarianTokenizer.EndOfSentence)
                _finished.Add((score / (_sequences[beam].Count + 1), _sequences[beam]));
            else if (sequences.Count < _beams)
            {
                sequences.Add([.. _sequences[beam], token]);
                scores.Add(score);
                parents.Add(beam);
            }
        }

        if (_finished.Count >= _beams) return true;
        _sequences = [.. sequences];
        _scores = [.. scores];
        Parents = [.. parents];
        return false;
    }

    public IReadOnlyList<long> Best() =>
        _finished.Count > 0 ? _finished.MaxBy(f => f.Score).Tokens : _sequences[0];

    private List<(double Score, int Beam, int Token)> BestCandidates(ReadOnlySpan<float> logits, int count)
    {
        var best = new List<(double Score, int Beam, int Token)>(count + 1);
        var vocabulary = logits.Length / _beams;
        for (var beam = 0; beam < _beams; beam++)
        {
            if (double.IsNegativeInfinity(_scores[beam])) continue;
            var row = logits.Slice(beam * vocabulary, vocabulary);
            var offset = _scores[beam] - LogSumExp(row);
            for (var token = 0; token < vocabulary; token++)
            {
                if (token == MarianTokenizer.Padding) continue;
                var score = offset + row[token];
                if (best.Count == count && score <= best[^1].Score) continue;

                var at = best.Count;
                while (at > 0 && best[at - 1].Score < score) at--;
                best.Insert(at, (score, beam, token));
                if (best.Count > count) best.RemoveAt(count);
            }
        }
        return best;
    }

    private static double LogSumExp(ReadOnlySpan<float> row)
    {
        var max = float.NegativeInfinity;
        foreach (var value in row) max = Math.Max(max, value);
        double sum = 0;
        foreach (var value in row) sum += Math.Exp(value - max);
        return max + Math.Log(sum);
    }
}
