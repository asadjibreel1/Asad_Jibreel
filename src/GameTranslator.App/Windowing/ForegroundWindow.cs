using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace GameTranslator.App.Windowing;

public static class ForegroundWindow
{
    public static nint Get() => PInvoke.GetForegroundWindow();

    /// <summary>The full area of the monitor that holds the window, in physical pixels.</summary>
    internal static RECT MonitorArea(nint hwnd)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(PInvoke.MonitorFromWindow(new HWND(hwnd), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST), ref info);
        return info.rcMonitor;
    }
}
