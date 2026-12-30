using GameTranslator.Core.Text;

namespace GameTranslator.Core.Tests;

public class SentenceSplitterTests
{
    [Theory]
    [InlineData("Who are you? I've never seen you.", "Who are you?|I've never seen you.")]
    [InlineData("Quest completed: The Lost Sword", "Quest completed:|The Lost Sword")]
    [InlineData("Mr. Smith paid 3.5 gold.", "Mr. Smith paid 3.5 gold.")]
    [InlineData("Wait... what?", "Wait...|what?")]
    [InlineData("No. He lied.", "No.|He lied.")]
    [InlineData("Meet me at 10:30.", "Meet me at 10:30.")]
    [InlineData("\"Run!\" he said.", "\"Run!\"|he said.")]
    [InlineData("  Continue  ", "Continue")]
    public void Splits(string input, string expected) => Assert.Equal(expected.Split('|'), SentenceSplitter.Split(input));

    [Fact]
    public void Nothing_in_nothing_out() => Assert.Empty(SentenceSplitter.Split("  "));
}
