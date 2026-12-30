using Microsoft.ML.OnnxRuntime;

namespace GameTranslator.Core.Translation;

/// <summary>Runs the OPUS-MT English to Arabic model on the CPU with beam search. Safe to call from several threads.</summary>
public sealed class MarianTranslator : ITranslator, IDisposable
{
    private const int Heads = 16;
    private const int HeadSize = 64;
    private const int MaxOutput = 256;

    private readonly MarianTokenizer _tokenizer;
    private readonly InferenceSession _encoder;
    private readonly InferenceSession _decoder;
    private readonly RunOptions _run = new();
    private readonly string[] _pastNames;
    private readonly string[] _outputNames;
    private readonly int _beams;

    public MarianTranslator(string modelDir, int beams = 4)
    {
        _beams = beams;
        _tokenizer = new MarianTokenizer(modelDir);
        using var options = CpuSession.Options();
        _encoder = new InferenceSession(Path.Combine(modelDir, "encoder_model_quantized.onnx"), options);
        _decoder = new InferenceSession(Path.Combine(modelDir, "decoder_model_merged_quantized.onnx"), options);
        _pastNames = [.. _decoder.InputNames.Where(n => n.StartsWith("past_key_values.", StringComparison.Ordinal))];
        _outputNames = ["logits", .. _pastNames.Select(PresentName)];
    }

    public string Translate(string sentence, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var input = _tokenizer.Encode(sentence);
        var limit = Math.Min(MaxOutput, 3 * input.Length + 20);

        using var mask = Tensor(Filled(_beams * input.Length, 1L), _beams, input.Length);
        using var encoded = Encode(input);
        using var past = new Past(this);
        var search = new BeamSearch(_beams);

        for (var step = 0; step < limit; step++)
        {
            ct.ThrowIfCancellationRequested();
            using var last = Tensor(search.LastTokens(), _beams, 1);
            using var useCache = Tensor(new[] { step > 0 }, 1);
            var inputs = new Dictionary<string, OrtValue>
            {
                ["input_ids"] = last,
                ["encoder_attention_mask"] = mask,
                ["encoder_hidden_states"] = encoded,
                ["use_cache_branch"] = useCache,
            };
            past.AddTo(inputs);

            using var outputs = _decoder.Run(_run, inputs, _outputNames);
            if (search.Advance(outputs[0].GetTensorDataAsSpan<float>())) break;
            past.Update(outputs, search.Parents);
        }
        return _tokenizer.Decode(search.Best());
    }

    /// <summary>Encodes once and repeats the result for every beam.</summary>
    private OrtValue Encode(long[] input)
    {
        using var ids = Tensor(input, 1, input.Length);
        using var mask = Tensor(Filled(input.Length, 1L), 1, input.Length);
        using var outputs = _encoder.Run(_run,
            new Dictionary<string, OrtValue> { ["input_ids"] = ids, ["attention_mask"] = mask }, ["last_hidden_state"]);

        var single = outputs[0].GetTensorDataAsSpan<float>();
        var repeated = new float[single.Length * _beams];
        for (var beam = 0; beam < _beams; beam++) single.CopyTo(repeated.AsSpan(beam * single.Length));
        return Tensor(repeated, _beams, input.Length, single.Length / input.Length);
    }

    private static string PresentName(string pastName) => pastName.Replace("past_key_values", "present");

    private static OrtValue Tensor<T>(T[] data, params long[] shape) where T : unmanaged =>
        OrtValue.CreateTensorValueFromMemory(data, shape);

    private static T[] Filled<T>(int length, T value)
    {
        var array = new T[length];
        Array.Fill(array, value);
        return array;
    }

    public void Dispose()
    {
        _encoder.Dispose();
        _decoder.Dispose();
        _run.Dispose();
    }

    /// <summary>The decoder's memory of earlier steps, so each step only computes one new token.</summary>
    private sealed class Past : IDisposable
    {
        private readonly MarianTranslator _owner;
        private readonly OrtValue[] _values;
        private bool _hasEncoderPart;

        public Past(MarianTranslator owner)
        {
            _owner = owner;
            _values = Array.ConvertAll(owner._pastNames, _ => Tensor(Array.Empty<float>(), owner._beams, Heads, 0, HeadSize));
        }

        public void AddTo(Dictionary<string, OrtValue> inputs)
        {
            for (var i = 0; i < _values.Length; i++) inputs[_owner._pastNames[i]] = _values[i];
        }

        /// <summary>Keeps the memory of the beams that survived. The encoder part is the same for all beams and never changes.</summary>
        public void Update(IReadOnlyList<OrtValue> outputs, int[] parents)
        {
            for (var i = 0; i < _values.Length; i++)
            {
                var isEncoderPart = _owner._pastNames[i].Contains(".encoder.");
                if (isEncoderPart && _hasEncoderPart) continue;

                var present = outputs[i + 1];
                var data = present.GetTensorDataAsSpan<float>();
                var size = data.Length / parents.Length;
                var kept = new float[data.Length];
                for (var beam = 0; beam < parents.Length; beam++)
                    data.Slice(parents[beam] * size, size).CopyTo(kept.AsSpan(beam * size));

                _values[i].Dispose();
                _values[i] = Tensor(kept, present.GetTensorTypeAndShape().Shape);
            }
            _hasEncoderPart = true;
        }

        public void Dispose()
        {
            foreach (var value in _values) value.Dispose();
        }
    }
}
