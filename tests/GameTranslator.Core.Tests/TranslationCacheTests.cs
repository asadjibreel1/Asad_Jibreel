using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

public class TranslationCacheTests
{
    private readonly string _path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "sub", "cache.jsonl");

    [Fact]
    public void Survives_reopen_and_a_broken_last_line()
    {
        new TranslationCache(_path).Add("Run!", "اهرب!");
        File.AppendAllText(_path, "{\"en\":\"cut o");

        var reopened = new TranslationCache(_path);
        Assert.True(reopened.TryGet("Run!", out var a));
        Assert.Equal("اهرب!", a);

        reopened.Add("Yes", "نعم");
        Assert.True(new TranslationCache(_path).TryGet("Yes", out _));
    }

    [Fact]
    public void Unknown_text_is_not_found() => Assert.False(new TranslationCache(_path).TryGet("Run!", out _));
}
