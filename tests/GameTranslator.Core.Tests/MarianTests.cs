using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

[Collection("model")]
public class MarianTests(ModelFixture model)
{
    [Fact]
    public void Pieces_match_sentencepiece() =>
        Assert.Equal(["▁Press", "▁E", "▁to", "▁open", "▁the", "▁door", "."], model.Tokenizer.Pieces("Press E to open the door."));

    [Fact]
    public void Encoding_starts_with_the_language_and_ends_the_sentence()
    {
        var ids = model.Tokenizer.Encode("Press E to open the door.");
        Assert.Equal(9, ids.Length);
        Assert.Equal(25897, ids[^1]);
        Assert.Equal(ids[0], model.Tokenizer.Encode("Run!")[0]);
    }

    [Theory]
    [InlineData("Who are you?", "من انت؟")]
    [InlineData("Quest completed", "اكتملت المهمة")]
    [InlineData("He killed my brother.", "لقد قتل أخي")]
    [InlineData("You don't have enough gold.", "ليس لديك ما يكفي من الذهب.")]
    public void Translates(string en, string ar) => Assert.Equal(ar, model.Translator.Translate(en, default));

    [Fact]
    public void Stops_on_garbage() => Assert.True(model.Translator.Translate(new string('x', 400), default).Length < 2000);

    [Fact]
    public void Survives_characters_the_model_has_never_seen() =>
        Assert.NotNull(model.Translator.Translate("★ 漢字 Save ▓", default));

    [Fact]
    public void Can_be_cancelled() =>
        Assert.Throws<OperationCanceledException>(() => model.Translator.Translate("Who are you?", new CancellationToken(true)));
}
