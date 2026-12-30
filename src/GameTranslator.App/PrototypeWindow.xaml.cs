using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameTranslator.App.Input;
using GameTranslator.Core;
using GameTranslator.Core.Settings;
using GameTranslator.Core.Translation;

namespace GameTranslator.App;

/// <summary>Test build screen. Replaced by the tray app in Task 7.</summary>
public partial class PrototypeWindow : Window
{
    private readonly HotkeyService _hotkeys = new();
    private readonly TranslateController _controller = new();
    private readonly HttpClient _http = new();
    private readonly CancellationTokenSource _closing = new();
    private readonly ModelStore _model;

    public PrototypeWindow()
    {
        InitializeComponent();
        _model = new ModelStore(AppFolder.Model, _http);
        _controller.Report += text => LastRun.Text = text;
        _controller.Captured += SavePicture;
        _hotkeys.Pressed += async _ => await _controller.PressAsync();
        Loaded += async (_, _) => await StartAsync();
    }

    private async Task StartAsync()
    {
        if (!_model.IsReady)
        {
            Status.Text = "أول مرة لازم ننزّل ملفات الترجمة. بعدها التطبيق بيشتغل بدون إنترنت.";
            Download.Visibility = Visibility.Visible;
            return;
        }

        Status.Text = "عم بجهّز الترجمة...";
        try { await _controller.WarmUpAsync(); }
        catch (Exception error)
        {
            AppFolder.LogError(error);
            Status.Text = $"ما قدرت أشغّل الترجمة: {error.Message}";
            return;
        }
        Status.Text = _hotkeys.Register(HotkeyId.Translate, new Hotkey(Ctrl: true, Alt: true, Shift: false, "T"))
            ? "جاهز. خلي هالشاشة مفتوحة، وافتح اللعبة، واكبس Ctrl + Alt + T. كبسة ثانية بتخفي الترجمة."
            : "الزر Ctrl + Alt + T مستخدم من برنامج ثاني. سكّره وشغّل النسخة من جديد.";
    }

    private async void DownloadModel(object sender, RoutedEventArgs e)
    {
        Download.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Visible;
        try
        {
            var progress = new Progress<double>(done =>
            {
                Progress.Value = done;
                Status.Text = $"عم بنزّل ملفات الترجمة... {done:P0}";
            });
            await Task.Run(() => _model.DownloadAsync(progress, _closing.Token));
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested) { return; }
        catch (Exception error)
        {
            AppFolder.LogError(error);
            Status.Text = $"ما زبط التنزيل: {error.Message}\nتأكد من الإنترنت وجرّب مرة ثانية.";
            Download.Visibility = Visibility.Visible;
            return;
        }
        finally { Progress.Visibility = Visibility.Collapsed; }
        await StartAsync();
    }

    private async void SavePicture(Frame frame)
    {
        if (KeepPictures.IsChecked != true) return;
        try
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(AppFolder.Samples);
                var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr32, null, frame.Bgra, frame.Stride);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(AppFolder.Samples, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png"));
                encoder.Save(file);
            });
        }
        catch (Exception error) { AppFolder.LogError(error); }
    }

    private void OpenSamples(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppFolder.Samples);
        Process.Start(new ProcessStartInfo(AppFolder.Samples) { UseShellExecute = true });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing.Cancel();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _hotkeys.Dispose();
        _controller.Dispose();
        _http.Dispose();
        base.OnClosed(e);
    }
}
