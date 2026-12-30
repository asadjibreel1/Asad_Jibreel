using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

/// <summary>Loads the real model once for all tests. Run scripts/fetch-model.sh first.</summary>
public sealed class ModelFixture : IDisposable
{
    public static string Dir { get; } = Environment.GetEnvironmentVariable("GT_MODEL_DIR") ?? FindModels();

    public MarianTokenizer Tokenizer { get; } = new(Dir);
    public MarianTranslator Translator { get; } = new(Dir);

    private static string FindModels()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "models", "vocab.json")))
                return Path.Combine(dir.FullName, "models");
        throw new DirectoryNotFoundException("Translation model not found. Run scripts/fetch-model.sh or set GT_MODEL_DIR.");
    }

    public void Dispose() => Translator.Dispose();
}

[CollectionDefinition("model")]
public class ModelCollection : ICollectionFixture<ModelFixture>;
