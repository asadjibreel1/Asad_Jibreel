using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameTranslator.App.Capture;
using GameTranslator.App.Input;
using GameTranslator.App.Overlay;
using GameTranslator.App.Windowing;
using GameTranslator.Core;
using GameTranslator.Core.Settings;

namespace GameTranslator.App;

/// <summary>Throwaway screen that proves capture and overlay work on a real game. Replaced by the tray app in Task 7.</summary>
public partial class PrototypeWindow : Window
{
    private static readonly string Samples = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameTranslator", "samples");

    private readonly HotkeyService _hotkeys = new();
    private readonly FullscreenConverter _converter = new();
    private readonly OverlayWindow _overlay = new();
    private ScreenCapture? _capture;
    private bool _busy;

    public PrototypeWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(Samples);
        _hotkeys.Pressed += async _ => await OnPressedAsync();
        Status.Text = _hotkeys.Register(HotkeyId.Translate, new Hotkey(Ctrl: true, Alt: true, Shift: false, "T"))
            ? "جاهز."
            : "الزر Ctrl + Alt + T مستخدم من برنامج ثاني. سكّره وشغّل النسخة من جديد.";
    }

    private async Task OnPressedAsync()
    {
        if (_busy) return;
        if (_overlay.IsVisible) { _overlay.Hide(); return; }

        _busy = true;
        try
        {
            var game = ForegroundWindow.Get();
            var name = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var conversion = await _converter.EnsureBorderlessAsync(game);

            // Capture and overlay are checked apart, so one failing still shows whether the other works.
            var clock = Stopwatch.StartNew();
            var captured = await TryCaptureAsync(game, $"{name}.png");
            var capture = captured ? $"{clock.ElapsedMilliseconds} ms" : "فشل، التفاصيل بملف errors.txt";

            var report = $"الالتقاط: {capture}\nملء الشاشة: {conversion}\nمخفي عن الالتقاط: {(_overlay.ExcludedFromCapture ? "نعم" : "لا")}";
            _overlay.SetMessage($"الترجمة رح تظهر هون\n{report}");
            _overlay.ShowOver(ForegroundWindow.MonitorArea(game));
            Status.Text = report;

            // A second picture with the box on screen: the box must not appear in it.
            await Task.Delay(300);
            if (captured) await TryCaptureAsync(game, $"{name}-with-box.png");
        }
        catch (Exception error)
        {
            Log(error);
            Status.Text = $"صار خطأ: {error.Message}\nالتفاصيل بملف errors.txt بمجلد الصور.";
        }
        finally { _busy = false; }
    }

    private async Task<bool> TryCaptureAsync(nint game, string fileName)
    {
        try
        {
            _capture ??= new ScreenCapture();
            await SaveAsync(await _capture.CaptureMonitorAsync(game, CancellationToken.None), fileName);
            return true;
        }
        catch (Exception error)
        {
            Log(error);
            return false;
        }
    }

    private static void Log(Exception error) =>
        File.AppendAllText(Path.Combine(Samples, "errors.txt"), $"{DateTime.Now:u} {error}\n\n");

    private static Task SaveAsync(Frame frame, string name) => Task.Run(() =>
    {
        var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr32, null, frame.Bgra, frame.Stride);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(Samples, name));
        encoder.Save(file);
    });

    private void OpenSamples(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(Samples) { UseShellExecute = true });

    protected override void OnClosed(EventArgs e)
    {
        _overlay.Close();
        _converter.RestoreAll();
        _hotkeys.Dispose();
        _capture?.Dispose();
        base.OnClosed(e);
    }
}
