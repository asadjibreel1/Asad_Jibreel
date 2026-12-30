namespace GameTranslator.Core.Pipeline;

/// <summary>A problem the user can do something about. The message is shown to them as it is.</summary>
public sealed class UserMessageException(string message) : Exception(message);

/// <summary>
/// What one hotkey does: show, hide, or cancel. Call it from the UI thread; events come back on the same thread.
/// </summary>
/// <param name="run">Captures the given window's screen and translates it.</param>
public sealed class TranslateSession(Func<nint, CancellationToken, Task<IReadOnlyList<TranslatedBlock>>> run)
{
    private CancellationTokenSource? _running;
    private bool _shown;
    private nint _window;

    public event Action<IReadOnlyList<TranslatedBlock>>? Show;
    public event Action? Hide;
    public event Action<string>? Message;
    /// <summary>Unexpected errors, for the log.</summary>
    public event Action<Exception>? Failed;

    public async Task PressAsync(nint window)
    {
        if (_shown || _running is not null) { Stop(); return; }

        _window = window;
        using var running = new CancellationTokenSource();
        _running = running;
        try
        {
            var blocks = await run(window, running.Token);
            if (running.IsCancellationRequested) return;
            _shown = blocks.Count > 0;
            if (_shown) Show?.Invoke(blocks);
            else Message?.Invoke("ما لقيت نص");
        }
        catch (Exception) when (running.IsCancellationRequested) { }
        catch (UserMessageException problem) { Message?.Invoke(problem.Message); }
        catch (Exception error)
        {
            _shown = false;
            Failed?.Invoke(error);
            Message?.Invoke("صار خطأ بالترجمة. التفاصيل بملف errors.txt");
        }
        finally
        {
            // After a cancel a newer run may already be going; leave that one alone.
            if (_running == running) _running = null;
        }
    }

    /// <summary>A translation belongs to one window. Once the user leaves it, it is only in the way.</summary>
    public void ForegroundChanged(nint window)
    {
        if (window != _window && (_shown || _running is not null)) Stop();
    }

    private void Stop()
    {
        _running?.Cancel();
        _running = null;
        _shown = false;
        Hide?.Invoke();
    }
}
