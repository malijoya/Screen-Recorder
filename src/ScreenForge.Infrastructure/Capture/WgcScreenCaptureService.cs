using System.Runtime.InteropServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using ScreenForge.Core.Configuration;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace ScreenForge.Infrastructure.Capture;

/// <summary>
/// Captures display, window, or region frames using Windows.Graphics.Capture and Direct3D 11.
/// </summary>
public sealed class WgcScreenCaptureService : IScreenCaptureService
{
    private readonly IRecordingClock _clock;
    private readonly ILogger<WgcScreenCaptureService> _logger;
    private readonly Channel<CapturedVideoFrame> _frameChannel;

    private IntPtr _d3dDevicePtr;
    private IntPtr _d3dContextPtr;
    private IDirect3DDevice? _winrtDevice;
    private GraphicsCaptureItem? _captureItem;
    private Direct3D11CaptureFramePool? _framePool;
    private GraphicsCaptureSession? _session;
    private CaptureRequest? _request;
    private SizeInt32 _lastSize;
    private long _lastFrameTicks;
    private bool _isRunning;
    private bool _disposed;

    public ChannelReader<CapturedVideoFrame> Frames => _frameChannel.Reader;
    public event EventHandler<string>? CaptureError;

    public WgcScreenCaptureService(IRecordingClock clock, ILogger<WgcScreenCaptureService> logger)
    {
        _clock = clock;
        _logger = logger;
        _frameChannel = Channel.CreateBounded<CapturedVideoFrame>(new BoundedChannelOptions(4)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = false,
            SingleWriter = true
        });
    }

    public Task InitializeAsync(CaptureRequest request, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (!GraphicsCaptureSession.IsSupported())
            throw new PlatformNotSupportedException("Windows.Graphics.Capture is not supported on this system.");

        return Task.Run(() =>
        {
            // Release any previous session/device so re-initialization (e.g. toggling preview on again) is clean.
            CleanupCaptureSession();
            CleanupD3D11();

            _request = request;
            CreateD3D11Device();

            _captureItem = request.Mode switch
            {
                CaptureMode.Display => CreateItemForDisplay(request.DisplayId),
                CaptureMode.Window => CreateItemForWindow(request.WindowHandle),
                CaptureMode.Region => CreateItemForDisplay(request.DisplayId),
                _ => throw new ArgumentOutOfRangeException(nameof(request.Mode))
            };

            _captureItem.Closed += OnCaptureItemClosed;
            _lastSize = _captureItem.Size;

            _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                _winrtDevice!,
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                2,
                _lastSize);

            _framePool.FrameArrived += OnFrameArrived;
            _session = _framePool.CreateCaptureSession(_captureItem);
            _session.IsCursorCaptureEnabled = request.ShowCursor;
        }, cancellationToken);
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (_session is null)
            throw new InvalidOperationException("Capture service must be initialized before starting.");

        _lastFrameTicks = 0;
        _isRunning = true;
        _session.StartCapture();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        _isRunning = false;
        CleanupCaptureSession();
        CleanupD3D11();
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
            return ValueTask.CompletedTask;

        _disposed = true;
        _isRunning = false;
        CleanupCaptureSession();
        CleanupD3D11();
        _frameChannel.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }

    private void OnCaptureItemClosed(GraphicsCaptureItem sender, object args)
    {
        _logger.LogWarning("Capture item closed (window closed or monitor disconnected).");
        _isRunning = false;
        CaptureError?.Invoke(this, "Capture source was closed or disconnected.");
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        if (!_isRunning || _disposed || _request is null)
            return;

        using var frame = sender.TryGetNextFrame();
        if (frame is null)
            return;

        // Throttle to target FPS
        long minIntervalTicks = TimeSpan.TicksPerSecond / Math.Max(1, _request.TargetFps);
        long nowTicks = _clock.GetElapsed().Ticks;
        if (_lastFrameTicks > 0 && (nowTicks - _lastFrameTicks) < minIntervalTicks)
            return;
        _lastFrameTicks = nowTicks;

        if (frame.ContentSize.Width != _lastSize.Width || frame.ContentSize.Height != _lastSize.Height)
        {
            _lastSize = frame.ContentSize;
            _framePool?.Recreate(_winrtDevice!, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _lastSize);
            return;
        }

        try
        {
            var captured = CopySurfaceToBgra(frame.Surface, frame.ContentSize, _request.Mode == CaptureMode.Region ? _request.Region : null, _clock.GetElapsed());
            if (captured is not null)
            {
                _frameChannel.Writer.TryWrite(captured);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to copy captured frame.");
        }
    }

    private unsafe CapturedVideoFrame? CopySurfaceToBgra(IDirect3DSurface surface, SizeInt32 size, CaptureRegion? region, TimeSpan timestamp)
    {
        if (size.Width <= 0 || size.Height <= 0 || _d3dDevicePtr == IntPtr.Zero || _d3dContextPtr == IntPtr.Zero)
            return null;

        IntPtr surfaceAbi = MarshalInspectable<IDirect3DSurface>.FromManaged(surface);
        if (surfaceAbi == IntPtr.Zero)
            return null;

        IntPtr srcTexturePtr = IntPtr.Zero;
        try
        {
            var iidDxgiAccess = new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(surfaceAbi, in iidDxgiAccess, out IntPtr accessPtr));
            try
            {
                var iidTexture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                var getInterface = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)(*(*(IntPtr***)accessPtr + 3));
                Marshal.ThrowExceptionForHR(getInterface(accessPtr, &iidTexture2D, &srcTexturePtr));
            }
            finally
            {
                Marshal.Release(accessPtr);
            }
        }
        finally
        {
            Marshal.Release(surfaceAbi);
        }

        if (srcTexturePtr == IntPtr.Zero)
            return null;

        try
        {
            // Determine crop bounds
            int srcX = 0, srcY = 0, outW = size.Width, outH = size.Height;
            if (region is not null)
            {
                srcX = Math.Clamp(region.X, 0, Math.Max(0, size.Width - 1));
                srcY = Math.Clamp(region.Y, 0, Math.Max(0, size.Height - 1));
                outW = Math.Clamp(region.Width, 1, size.Width - srcX);
                outH = Math.Clamp(region.Height, 1, size.Height - srcY);
            }

            // Create staging texture for CPU readback
            var desc = new D3D11_TEXTURE2D_DESC
            {
                Width = (uint)size.Width,
                Height = (uint)size.Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = 87, // DXGI_FORMAT_B8G8R8A8_UNORM
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                Usage = 3, // D3D11_USAGE_STAGING
                BindFlags = 0,
                CPUAccessFlags = 0x20000, // D3D11_CPU_ACCESS_READ
                MiscFlags = 0
            };

            IntPtr stagingPtr = IntPtr.Zero;
            var createTex = (delegate* unmanaged[Stdcall]<IntPtr, D3D11_TEXTURE2D_DESC*, IntPtr, IntPtr*, int>)(*(*(IntPtr***)_d3dDevicePtr + 5));
            int hr = createTex(_d3dDevicePtr, &desc, IntPtr.Zero, &stagingPtr);
            if (hr < 0 || stagingPtr == IntPtr.Zero)
                return null;

            try
            {
                var copyResource = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, void>)(*(*(IntPtr***)_d3dContextPtr + 47));
                copyResource(_d3dContextPtr, stagingPtr, srcTexturePtr);

                D3D11_MAPPED_SUBRESOURCE mapped = default;
                var map = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, D3D11_MAPPED_SUBRESOURCE*, int>)(*(*(IntPtr***)_d3dContextPtr + 14));
                hr = map(_d3dContextPtr, stagingPtr, 0, 1 /* D3D11_MAP_READ */, 0, &mapped);
                if (hr < 0 || mapped.pData == IntPtr.Zero)
                    return null;

                try
                {
                    int rowBytes = outW * 4;
                    var buffer = new byte[rowBytes * outH];
                    byte* srcBase = (byte*)mapped.pData + (srcY * (int)mapped.RowPitch) + (srcX * 4);

                    for (int y = 0; y < outH; y++)
                    {
                        Marshal.Copy((IntPtr)(srcBase + (y * (int)mapped.RowPitch)), buffer, y * rowBytes, rowBytes);
                    }

                    return new CapturedVideoFrame(outW, outH, timestamp, buffer);
                }
                finally
                {
                    var unmap = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)(*(*(IntPtr***)_d3dContextPtr + 15));
                    unmap(_d3dContextPtr, stagingPtr, 0);
                }
            }
            finally
            {
                Marshal.Release(stagingPtr);
            }
        }
        finally
        {
            Marshal.Release(srcTexturePtr);
        }
    }

    private void CreateD3D11Device()
    {
        // D3D_DRIVER_TYPE_HARDWARE = 1, D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20
        int hr = D3D11CreateDevice(
            IntPtr.Zero, 1, IntPtr.Zero, 0x20,
            IntPtr.Zero, 0, 7 /* D3D11_SDK_VERSION */,
            out _d3dDevicePtr, out _, out _d3dContextPtr);

        if (hr < 0)
        {
            // Fallback to WARP software rasterizer (D3D_DRIVER_TYPE_WARP = 5)
            hr = D3D11CreateDevice(
                IntPtr.Zero, 5, IntPtr.Zero, 0x20,
                IntPtr.Zero, 0, 7,
                out _d3dDevicePtr, out _, out _d3dContextPtr);
        }

        Marshal.ThrowExceptionForHR(hr);

        var iidDxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(_d3dDevicePtr, in iidDxgiDevice, out IntPtr dxgiDevicePtr));
        try
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevicePtr, out IntPtr graphicsDevicePtr));
            try
            {
                _winrtDevice = MarshalInspectable<IDirect3DDevice>.FromAbi(graphicsDevicePtr);
            }
            finally
            {
                Marshal.Release(graphicsDevicePtr);
            }
        }
        finally
        {
            Marshal.Release(dxgiDevicePtr);
        }
    }

    private static unsafe GraphicsCaptureItem CreateItemForDisplay(string? displayId)
    {
        IntPtr targetMonitor = IntPtr.Zero;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref Rect _, IntPtr _) =>
        {
            if (targetMonitor == IntPtr.Zero)
                targetMonitor = hMon;
            return true;
        }, IntPtr.Zero);

        if (targetMonitor == IntPtr.Zero)
            throw new InvalidOperationException("No active display monitor found.");

        var iidInterop = new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
        IntPtr hString = IntPtr.Zero;
        Marshal.ThrowExceptionForHR(WindowsCreateString("Windows.Graphics.Capture.GraphicsCaptureItem", "Windows.Graphics.Capture.GraphicsCaptureItem".Length, out hString));
        IntPtr factoryPtr = IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(hString, ref iidInterop, out factoryPtr));
        }
        finally
        {
            if (hString != IntPtr.Zero) WindowsDeleteString(hString);
        }
        try
        {
            var iidItem = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr itemPtr = IntPtr.Zero;
            var createForMonitor = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)(*(*(IntPtr***)factoryPtr + 4));
            Marshal.ThrowExceptionForHR(createForMonitor(factoryPtr, targetMonitor, &iidItem, &itemPtr));
            try
            {
                return MarshalInspectable<GraphicsCaptureItem>.FromAbi(itemPtr);
            }
            finally
            {
                if (itemPtr != IntPtr.Zero) Marshal.Release(itemPtr);
            }
        }
        finally
        {
            Marshal.Release(factoryPtr);
        }
    }

    private static unsafe GraphicsCaptureItem CreateItemForWindow(long? windowHandle)
    {
        if (windowHandle is null or 0)
            throw new InvalidOperationException("No window handle specified.");

        var iidInterop = new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
        IntPtr hString = IntPtr.Zero;
        Marshal.ThrowExceptionForHR(WindowsCreateString("Windows.Graphics.Capture.GraphicsCaptureItem", "Windows.Graphics.Capture.GraphicsCaptureItem".Length, out hString));
        IntPtr factoryPtr = IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(hString, ref iidInterop, out factoryPtr));
        }
        finally
        {
            if (hString != IntPtr.Zero) WindowsDeleteString(hString);
        }
        try
        {
            var iidItem = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr itemPtr = IntPtr.Zero;
            var createForWindow = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)(*(*(IntPtr***)factoryPtr + 3));
            Marshal.ThrowExceptionForHR(createForWindow(factoryPtr, new IntPtr(windowHandle.Value), &iidItem, &itemPtr));
            try
            {
                return MarshalInspectable<GraphicsCaptureItem>.FromAbi(itemPtr);
            }
            finally
            {
                if (itemPtr != IntPtr.Zero) Marshal.Release(itemPtr);
            }
        }
        finally
        {
            Marshal.Release(factoryPtr);
        }
    }

    private void CleanupCaptureSession()
    {
        if (_captureItem is not null)
        {
            _captureItem.Closed -= OnCaptureItemClosed;
            _captureItem = null;
        }
        if (_framePool is not null)
        {
            _framePool.FrameArrived -= OnFrameArrived;
            _framePool.Dispose();
            _framePool = null;
        }
        _session?.Dispose();
        _session = null;
    }

    private void CleanupD3D11()
    {
        _winrtDevice = null;
        if (_d3dContextPtr != IntPtr.Zero)
        {
            Marshal.Release(_d3dContextPtr);
            _d3dContextPtr = IntPtr.Zero;
        }
        if (_d3dDevicePtr != IntPtr.Zero)
        {
            Marshal.Release(_d3dDevicePtr);
            _d3dDevicePtr = IntPtr.Zero;
        }
    }

    #region Interop

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow([In] IntPtr window, [In] ref Guid iid);
        IntPtr CreateForMonitor([In] IntPtr monitor, [In] ref Guid iid);
    }

    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess
    {
        IntPtr GetInterface([In] ref Guid iid);
    }

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", PreserveSig = true)]
    private static extern int WindowsCreateString(
        [MarshalAs(UnmanagedType.LPWStr)] string sourceString,
        int length,
        out IntPtr hstring);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", PreserveSig = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("api-ms-win-core-winrt-l1-1-0.dll", PreserveSig = true)]
    private static extern int RoGetActivationFactory(
        IntPtr activatableClassId,
        ref Guid iid,
        out IntPtr factory);

    [DllImport("d3d11.dll", EntryPoint = "D3D11CreateDevice")]
    private static extern int D3D11CreateDevice(
        IntPtr pAdapter, int driverType, IntPtr software, uint flags,
        IntPtr pFeatureLevels, uint featureLevels, uint sdkVersion,
        out IntPtr ppDevice, out int pFeatureLevel, out IntPtr ppImmediateContext);

    [DllImport("d3d11.dll", EntryPoint = "CreateDirect3D11DeviceFromDXGIDevice")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DXGI_SAMPLE_DESC { public uint Count, Quality; }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3D11_TEXTURE2D_DESC
    {
        public uint Width, Height, MipLevels, ArraySize, Format;
        public DXGI_SAMPLE_DESC SampleDesc;
        public uint Usage, BindFlags, CPUAccessFlags, MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3D11_MAPPED_SUBRESOURCE
    {
        public IntPtr pData;
        public uint RowPitch;
        public uint DepthPitch;
    }

    #endregion
}
