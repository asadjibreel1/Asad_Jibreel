using GameTranslator.Core.Pipeline;

namespace GameTranslator.Core.Tests;

public class TranslateSessionTests
{
    private const nint Game = 1, Desktop = 2;
    private static readonly IReadOnlyList<TranslatedBlock> Blocks = [new("Run!", "اهرب!", new(0, 0, 10, 10), 10)];

    private readonly List<string> _events = [];
    private readonly TranslateSession _session;
    private TaskCompletionSource<IReadOnlyList<TranslatedBlock>> _work = new();

    public TranslateSessionTests()
    {
        _session = new TranslateSession((_, ct) => _work.Task.WaitAsync(ct));
        _session.Show += _ => _events.Add("show");
        _session.Hide += () => _events.Add("hide");
        _session.Message += m => _events.Add(m);
    }

    private async Task ShowTranslation()
    {
        _work.SetResult(Blocks);
        await _session.PressAsync(Game);
    }

    [Fact]
    public async Task First_press_shows_and_second_hides()
    {
        await ShowTranslation();
        await _session.PressAsync(Game);
        Assert.Equal(["show", "hide"], _events);
    }

    [Fact]
    public async Task Third_press_translates_again()
    {
        await ShowTranslation();
        await _session.PressAsync(Game);
        await _session.PressAsync(Game);
        Assert.Equal(["show", "hide", "show"], _events);
    }

    [Fact]
    public async Task A_press_while_working_cancels_and_nothing_appears_later()
    {
        var first = _session.PressAsync(Game);
        await _session.PressAsync(Game);
        _work.SetResult(Blocks);
        await first;
        Assert.Equal(["hide"], _events);
    }

    [Fact]
    public async Task Leaving_the_game_hides_the_translation()
    {
        await ShowTranslation();
        _session.ForegroundChanged(Game);
        _session.ForegroundChanged(Desktop);
        Assert.Equal(["show", "hide"], _events);
    }

    [Fact]
    public async Task Leaving_the_game_while_working_cancels()
    {
        var press = _session.PressAsync(Game);
        _session.ForegroundChanged(Desktop);
        _work.SetResult(Blocks);
        await press;
        Assert.Equal(["hide"], _events);
    }

    [Fact]
    public async Task A_screen_without_text_says_so()
    {
        _work.SetResult([]);
        await _session.PressAsync(Game);
        Assert.Equal(["ما لقيت نص"], _events);
    }

    [Fact]
    public async Task A_failure_is_told_and_the_next_press_works()
    {
        _work.SetException(new InvalidOperationException("no graphics device"));
        await _session.PressAsync(Game);
        Assert.Contains("خطأ", Assert.Single(_events));
        _work = new();
        await ShowTranslation();
        Assert.Equal("show", _events[^1]);
    }

    [Fact]
    public async Task A_failure_while_drawing_is_reported_too()
    {
        Exception? reported = null;
        _session.Failed += e => reported = e;
        _session.Show += _ => throw new InvalidOperationException("cannot draw");
        await ShowTranslation();
        Assert.Equal("cannot draw", reported?.Message);
        Assert.Contains("خطأ", _events[^1]);
    }

    [Fact]
    public async Task An_expected_problem_shows_its_own_words()
    {
        _work.SetException(new UserMessageException("اختار Borderless"));
        await _session.PressAsync(Game);
        Assert.Equal(["اختار Borderless"], _events);
    }
}
