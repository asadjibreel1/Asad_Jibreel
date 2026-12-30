using GameTranslator.Core.Text;

namespace GameTranslator.Core.Tests;

public class GlossaryTests
{
    [Theory]
    [InlineData("Save", "حفظ")]
    [InlineData("LOAD", "تحميل")]
    [InlineData(" Quit ", "خروج")]
    public void Ignores_case_and_spaces(string en, string ar)
    {
        Assert.True(Glossary.LoadDefault().TryGet(en, out var a));
        Assert.Equal(ar, a);
    }

    [Fact]
    public void Matches_whole_phrases_only() => Assert.False(Glossary.LoadDefault().TryGet("Save my brother", out _));
}
