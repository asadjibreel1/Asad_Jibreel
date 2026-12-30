using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GameTranslator.Core;
using GameTranslator.Core.Pipeline;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GameTranslator.App.Overlay;

/// <summary>Sits above the game, never takes focus, and lets every click through.</summary>
public partial class OverlayWindow : Window
{
    private const double SmallestFont = 14;
    private const double SidePadding = 6;
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(3);
    private static readonly FontFamily ArabicFont = new("Segoe UI");

    private readonly DispatcherTimer _messageTimer = new() { Interval = MessageTime };
    private HWND _hwnd;

    public OverlayWindow()
    {
        InitializeComponent();
        _messageTimer.Tick += (_, _) => Clear();
        new WindowInteropHelper(this).EnsureHandle();
    }

    /// <summary>False when Windows refused to leave this window out of screen captures.</summary>
    public bool ExcludedFromCapture { get; private set; }

    /// <summary>How dark the boxes behind the text are, from 0 to 1.</summary>
    public double BackgroundOpacity { get; set; } = 0.8;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new HWND(new WindowInteropHelper(this).Handle);
        var style = (WINDOW_EX_STYLE)(uint)PInvoke.GetWindowLongPtr(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style |= WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
               | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_LAYERED;
        PInvoke.SetWindowLongPtr(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (nint)(uint)style);
        ExcludedFromCapture = PInvoke.SetWindowDisplayAffinity(_hwnd, WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE);
    }

    /// <summary>Covers each English block with its Arabic. The area is the captured monitor, in physical pixels.</summary>
    internal void ShowBlocks(IReadOnlyList<TranslatedBlock> blocks, RECT monitor)
    {
        Reset();
        Place(monitor);
        var scale = PInvoke.GetDpiForWindow(_hwnd) / 96.0;
        foreach (var block in blocks) Blocks.Children.Add(CreateBox(block, scale));
        ShowOn(monitor);
    }

    /// <summary>Shows a short notice at the bottom. It leaves by itself unless it is told to stay.</summary>
    internal void ShowMessage(string text, RECT monitor, bool stay = false)
    {
        Reset();
        Message.Text = text;
        MessageBox.Visibility = Visibility.Visible;
        ShowOn(monitor);
        if (!stay) _messageTimer.Start();
    }

    public void Clear()
    {
        Reset();
        Hide();
    }

    private void Reset()
    {
        _messageTimer.Stop();
        Blocks.Children.Clear();
        MessageBox.Visibility = Visibility.Collapsed;
    }

    private Border CreateBox(TranslatedBlock block, double scale)
    {
        var box = OverlayLayout.ToDip(block.Bounds, scale);
        var text = new TextBlock
        {
            Text = block.Arabic,
            FlowDirection = FlowDirection.RightToLeft,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = ArabicFont,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var fit = OverlayLayout.Fit(box, (int)Math.Round(block.LineHeight / scale), SmallestFont, font =>
        {
            text.FontSize = font;
            text.Measure(new Size(box.Width, double.PositiveInfinity));
            return text.DesiredSize.Height;
        });
        text.FontSize = fit.FontSize;

        var border = new Border
        {
            Width = box.Width + 2 * SidePadding,
            Height = fit.Height,
            Padding = new Thickness(SidePadding, 0, SidePadding, 0),
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Color.FromArgb((byte)(255 * BackgroundOpacity), 0, 0, 0)),
            Child = text,
        };
        Canvas.SetLeft(border, box.X - SidePadding);
        Canvas.SetTop(border, box.Y);
        return border;
    }

    private void ShowOn(RECT monitor)
    {
        Place(monitor);
        Show();
        // The first move can cross to a monitor with another scale, which makes WPF resize the window.
        Place(monitor);
    }

    private void Place(RECT m) => PInvoke.SetWindowPos(_hwnd, HWND.HWND_TOPMOST, m.left, m.top,
        m.right - m.left, m.bottom - m.top, SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
}
