using System.Runtime.InteropServices;
using GameTranslator.Core;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using WinRT;

namespace GameTranslator.App.Capture;

/// <summary>Takes single pictures of a monitor. Nothing is sent anywhere.</summary>
public sealed class ScreenCapture : IDisposable
{
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(3);

    private readonly ID3D11Device _device;
    private readonly IDirect3DDevice _winrtDevice;
    private bool _borderlessRequested;

    public ScreenCapture()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, null!, out ID3D11Device? device).CheckError();
        _device = device!;
        using var dxgi = _device.QueryInterface<IDXGIDevice>();
        Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out var inspectable));
        try { _winrtDevice = MarshalInterface<IDirect3DDevice>.FromAbi(inspectable); }
        finally { Marshal.Release(inspectable); }
    }

    /// <summary>Captures the whole monitor that holds the given window.</summary>
    public async Task<Frame> CaptureMonitorAsync(nint hwnd, CancellationToken ct)
    {
        await RequestBorderlessAsync();
        var item = CreateItem(PInvoke.MonitorFromWindow(new HWND(hwnd), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

        using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
            _winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
        using var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
            session.IsBorderRequired = false;

        var arrived = new TaskCompletionSource<Direct3D11CaptureFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        pool.FrameArrived += (p, _) =>
        {
            var next = p.TryGetNextFrame();
            if (next is not null && !arrived.TrySetResult(next)) next.Dispose();
        };
        session.StartCapture();

        using var frame = await arrived.Task.WaitAsync(FrameTimeout, ct);
        return Read(frame);
    }

    private async Task RequestBorderlessAsync()
    {
        if (_borderlessRequested || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)) return;
        _borderlessRequested = true;
        await GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless);
    }

    private static GraphicsCaptureItem CreateItem(HMONITOR monitor)
    {
        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var abi = interop.CreateForMonitor(monitor, ref iid);
        try { return GraphicsCaptureItem.FromAbi(abi); }
        finally { Marshal.Release(abi); }
    }

    private Frame Read(Direct3D11CaptureFrame captured)
    {
        var access = captured.Surface.As<IDirect3DDxgiInterfaceAccess>();
        var iid = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C"); // ID3D11Texture2D
        using var texture = new ID3D11Texture2D(access.GetInterface(ref iid));

        var description = texture.Description;
        description.Usage = ResourceUsage.Staging;
        description.BindFlags = BindFlags.None;
        description.CPUAccessFlags = CpuAccessFlags.Read;
        description.MiscFlags = ResourceOptionFlags.None;
        using var staging = _device.CreateTexture2D(description);

        var context = _device.ImmediateContext;
        context.CopyResource(staging, texture);
        var map = context.Map(staging, 0, MapMode.Read);
        try
        {
            int width = (int)description.Width, height = (int)description.Height, stride = width * 4;
            var pixels = new byte[stride * height];
            for (var row = 0; row < height; row++)
                Marshal.Copy(map.DataPointer + row * (nint)map.RowPitch, pixels, row * stride, stride);
            return new Frame(pixels, width, height, stride);
        }
        finally { context.Unmap(staging, 0); }
    }

    public void Dispose()
    {
        _winrtDevice.Dispose();
        _device.Dispose();
    }

    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        nint CreateForWindow(nint window, ref Guid iid);
        nint CreateForMonitor(nint monitor, ref Guid iid);
    }

    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess
    {
        nint GetInterface(ref Guid iid);
    }
}
