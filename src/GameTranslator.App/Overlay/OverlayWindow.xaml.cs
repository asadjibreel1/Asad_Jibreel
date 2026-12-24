using System.Windows;
using System.Windows.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GameTranslator.App.Overlay;

/// <summary>Sits above the game, never takes focus, and lets every click through.</summary>
public partial class OverlayWindow : Window
{
    private HWND _hwnd;

    public OverlayWindow()
    {
        InitializeComponent();
        new WindowInteropHelper(this).EnsureHandle();
    }

    /// <summary>False when Windows refused to leave this window out of screen captures.</summary>
    public bool ExcludedFromCapture { get; private set; }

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

    public void SetMessage(string text) => Message.Text = text;

    /// <summary>Covers the given monitor area (physical pixels) without activating.</summary>
    internal void ShowOver(RECT monitor)
    {
        Place(monitor);
        Show();
        // The first move can cross to a monitor with another scale, which makes WPF resize the window.
        Place(monitor);
    }

    private void Place(RECT m) => PInvoke.SetWindowPos(_hwnd, HWND.HWND_TOPMOST, m.left, m.top,
        m.right - m.left, m.bottom - m.top, SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
}
