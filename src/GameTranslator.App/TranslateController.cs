using System.Diagnostics;
using System.Windows.Threading;
using GameTranslator.App.Capture;
using GameTranslator.App.Overlay;
using GameTranslator.App.Windowing;
using GameTranslator.Core;
using GameTranslator.Core.Ocr;
using GameTranslator.Core.Pipeline;
using GameTranslator.Core.Text;
using GameTranslator.Core.Translation;
using Windows.Win32.Foundation;

namespace GameTranslator.App;

/// <summary>Connects the hotkey, the game window, the translation and the overlay. Use it on the UI thread.</summary>
public sealed class TranslateController : IDisposable
{
    private readonly FullscreenConverter _converter = new();
    private readonly OverlayWindow _overlay = new();
    private readonly TranslateSession _session;
    private readonly DispatcherTimer _foregroundTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private Task<Engine>? _engine;
    private ScreenCapture? _capture;
    private bool _useGdi;
    private RECT _monitor;

    public TranslateController()
    {
        _session = new TranslateSession(TranslateScreenAsync);
        _session.Show += blocks => _overlay.ShowBlocks(blocks, _monitor);
        _session.Hide += _overlay.Clear;
        _session.Failed += AppFolder.LogError;
        _session.Message += text => _overlay.ShowMessage(text, _monitor);
        _foregroundTimer.Tick += (_, _) => _session.ForegroundChanged(ForegroundWindow.Get());
        _foregroundTimer.Start();
    }

    /// <summary>Called with every captured picture and a line about how it went. Used by the test build.</summary>
    public event Action<Frame>? Captured;
    public event Action<string>? Report;

    public Task PressAsync()
    {
        var game = ForegroundWindow.Get();
        _monitor = ForegroundWindow.MonitorArea(game);
        return _session.PressAsync(game);
    }

    /// <summary>Loads the models ahead of the first use, which takes a second or two.</summary>
    public Task WarmUpAsync() => EngineAsync();

    private async Task<IReadOnlyList<TranslatedBlock>> TranslateScreenAsync(nint game, CancellationToken ct)
    {
        var report = "";
        try
        {
            var conversion = await _converter.EnsureBorderlessAsync(game);
            report = $"ملء الشاشة: {conversion}، مخفي عن الالتقاط: {(_overlay.ExcludedFromCapture ? "نعم" : "لا")}";
            if (conversion == ConvertResult.Refused)
                throw new UserMessageException("اللعبة ما قبلت التحويل. اختار Borderless من إعدادات اللعبة.");
            if (conversion == ConvertResult.NeedsAdmin)
                throw new UserMessageException("اللعبة شغالة كمسؤول. شغّل التطبيق كمسؤول كمان.");
            _monitor = ForegroundWindow.MonitorArea(game);

            var clock = Stopwatch.StartNew();
            var frame = await CaptureAsync(game, ct);
            report += $"\nالالتقاط: {clock.ElapsedMilliseconds} ms{(_useGdi ? " (الطريقة الاحتياطية)" : "")}";
            Captured?.Invoke(frame);

            ct.ThrowIfCancellationRequested();
            _overlay.ShowMessage("عم بترجم...", _monitor, stay: true);
            var engine = await EngineAsync();
            clock.Restart();
            var blocks = await engine.Pipeline.RunAsync(frame, ct);
            report += $"\nالقراءة والترجمة: {clock.ElapsedMilliseconds} ms، عدد النصوص: {blocks.Count}";
            return blocks;
        }
        catch (Exception error) when (error is not (OperationCanceledException or UserMessageException))
        {
            report += $"\nخطأ: {error.Message}";
            throw;
        }
        finally { Report?.Invoke(report.Trim()); }
    }

    private async Task<Frame> CaptureAsync(nint game, CancellationToken ct)
    {
        if (!_useGdi)
        {
            try
            {
                _capture ??= new ScreenCapture();
                return await _capture.CaptureMonitorAsync(game, ct);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                AppFolder.LogError(error);
                _useGdi = true;
            }
        }
        return await Task.Run(() => GdiCapture.CaptureMonitor(game), ct);
    }

    private async Task<Engine> EngineAsync()
    {
        _engine ??= Task.Run(() => new Engine());
        try { return await _engine; }
        catch
        {
            _engine = null; // Let the next press try again.
            throw;
        }
    }

    public void Dispose()
    {
        _foregroundTimer.Stop();
        _overlay.Close();
        _converter.RestoreAll();
        _capture?.Dispose();
        if (_engine is { IsCompletedSuccessfully: true }) _engine.Result.Dispose();
    }

    private sealed class Engine : IDisposable
    {
        private readonly RapidTextRecognizer _recognizer = new();
        private readonly MarianTranslator _translator = new(AppFolder.Model);

        public Engine() => Pipeline = new TextPipeline(
            _recognizer, _translator, Glossary.LoadDefault(), new TranslationCache(AppFolder.Cache));

        public TextPipeline Pipeline { get; }

        public void Dispose()
        {
            _translator.Dispose();
            _recognizer.Dispose();
        }
    }
}
