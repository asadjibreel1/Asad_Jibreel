using System.Runtime.InteropServices;
using GameTranslator.App.Windowing;
using GameTranslator.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace GameTranslator.App.Capture;

/// <summary>The old way to copy the screen. Used only when Windows.Graphics.Capture does not work on this PC.</summary>
internal static unsafe class GdiCapture
{
    public static Frame CaptureMonitor(nint hwnd)
    {
        var area = ForegroundWindow.MonitorArea(hwnd);
        int width = area.right - area.left, height = area.bottom - area.top;
        var pixels = new byte[width * height * 4];

        var screen = PInvoke.GetDC(HWND.Null);
        var memory = PInvoke.CreateCompatibleDC(screen);
        var bitmap = PInvoke.CreateCompatibleBitmap(screen, width, height);
        var previous = PInvoke.SelectObject(memory, bitmap);
        try
        {
            if (!PInvoke.BitBlt(memory, 0, 0, width, height, screen, area.left, area.top, ROP_CODE.SRCCOPY))
                throw new InvalidOperationException("BitBlt failed.");
            PInvoke.SelectObject(memory, previous);

            var info = new BITMAPINFO();
            info.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
            info.bmiHeader.biWidth = width;
            info.bmiHeader.biHeight = -height; // Negative: rows from top to bottom.
            info.bmiHeader.biPlanes = 1;
            info.bmiHeader.biBitCount = 32;
            fixed (byte* target = pixels)
                if (PInvoke.GetDIBits(memory, bitmap, 0, (uint)height, target, &info, DIB_USAGE.DIB_RGB_COLORS) == 0)
                    throw new InvalidOperationException("GetDIBits failed.");
            return new Frame(pixels, width, height, width * 4);
        }
        finally
        {
            PInvoke.DeleteObject(bitmap);
            PInvoke.DeleteDC(memory);
            PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }
}
