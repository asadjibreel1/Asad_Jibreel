using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace GameTranslator.Core.Text;

/// <summary>Fixed translations for short interface phrases, which the model has too little context to get right.</summary>
public sealed class Glossary
{
    private readonly Dictionary<string, string> _entries;

    private Glossary(Dictionary<string, string> entries) => _entries = entries;

    public static Glossary LoadDefault()
    {
        using var stream = typeof(Glossary).Assembly.GetManifestResourceStream("glossary.json")!;
        var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        return new Glossary(new Dictionary<string, string>(entries, StringComparer.OrdinalIgnoreCase));
    }

    public bool TryGet(string english, [NotNullWhen(true)] out string? arabic) =>
        _entries.TryGetValue(english.Trim(), out arabic);
}
