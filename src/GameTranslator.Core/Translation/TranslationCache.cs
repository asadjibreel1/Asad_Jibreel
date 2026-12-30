using System.Diagnostics.CodeAnalysis;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace GameTranslator.Core.Translation;

/// <summary>
/// Remembers finished translations between runs: one JSON object per line, only ever appended to,
/// so a crash can damage nothing but the last line.
/// </summary>
public sealed class TranslationCache
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;
    private readonly Dictionary<string, string> _entries = [];
    private readonly Lock _gate = new();

    public TranslationCache(string path)
    {
        _path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        if (!File.Exists(path)) return;

        foreach (var line in File.ReadLines(path))
            if (Parse(line) is { En: not null, Ar: not null } entry)
                _entries[entry.En] = entry.Ar;
        EndBrokenLastLine();
    }

    public bool TryGet(string english, [NotNullWhen(true)] out string? arabic)
    {
        lock (_gate) return _entries.TryGetValue(english, out arabic);
    }

    public void Add(string english, string arabic)
    {
        lock (_gate)
        {
            _entries[english] = arabic;
            File.AppendAllText(_path, JsonSerializer.Serialize(new Entry(english, arabic), Json) + "\n");
        }
    }

    private static Entry? Parse(string line)
    {
        try { return JsonSerializer.Deserialize<Entry>(line, Json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Without this, the next entry would be glued to a half-written line and lost with it.</summary>
    private void EndBrokenLastLine()
    {
        using var file = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite);
        if (file.Length == 0) return;
        file.Seek(-1, SeekOrigin.End);
        if (file.ReadByte() != '\n') file.WriteByte((byte)'\n');
    }

    private sealed record Entry(string? En, string? Ar);
}
