using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Controls;
using SkiaSharp;
using Windows.Foundation.Collections;
using WinRT;

namespace FluentWinUI.Hosting;

/// <summary>Owns a WinUI swap chain and a Skia context bound to one physical adapter.</summary>
internal sealed partial class AngleGpuSurface : IDisposable
{
    private const uint GlRgba8 = 0x8058;
    private static readonly int[] End = [Egl.None];
    private static readonly Dictionary<nint, int> DisplayOwners = [];
    private nint _display;
    private nint _context;
    private nint _windowSurface;
    private GRGlInterface? _gl;
    private GRContext? _skia;
    private GRBackendRenderTarget? _target;
    private SKSurface? _surface;
    private int _width;
    private int _height;
    private float _scaleX;
    private float _scaleY;

    internal DxgiGpuAdapter Adapter { get; }
    internal GRContext Context => _skia!;

    internal AngleGpuSurface(DxgiGpuAdapter adapter)
    {
        Adapter = adapter;
        try
        {
            string? extensions = Marshal.PtrToStringAnsi(Egl.QueryString(0, Egl.Extensions));
            if (extensions is null || !extensions.Split(' ').Contains("EGL_ANGLE_platform_angle_d3d_luid"))
                throw new InvalidOperationException("ANGLE no admite seleccionar el adaptador por LUID.");

            var getDisplay = Egl.Resolve<Egl.GetPlatformDisplay>("eglGetPlatformDisplayEXT") ??
                throw new InvalidOperationException("ANGLE no expone eglGetPlatformDisplayEXT.");
            nint display = getDisplay(Egl.PlatformAngle, 0,
                [Egl.PlatformType, Egl.D3D11, Egl.LuidHigh, adapter.LuidHigh, Egl.LuidLow, unchecked((int)adapter.LuidLow), Egl.None]);
            if (display == 0)
                throw Failure("elegir el adaptador");

            lock (DisplayOwners)
            {
                int count = DisplayOwners.GetValueOrDefault(display);
                if (count == 0 && Egl.Initialize(display, out _, out _) == 0)
                    throw Failure("iniciar la GPU");
                DisplayOwners[display] = count + 1;
                _display = display;
            }

            VerifyAdapter();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void VerifyAdapter()
    {
        var queryDisplay = Egl.Resolve<Egl.QueryAttribute>("eglQueryDisplayAttribEXT");
        var queryDevice = Egl.Resolve<Egl.QueryAttribute>("eglQueryDeviceAttribEXT");
        if (queryDisplay is null || queryDevice is null ||
            queryDisplay(_display, Egl.Device, out nint device) == 0 || device == 0 ||
            queryDevice(device, Egl.DeviceD3D11, out nint d3d) == 0 || d3d == 0 ||
            !DxgiGpuAdapters.TryGetDeviceAdapterLuid(d3d, out int high, out uint low) ||
            high != Adapter.LuidHigh || low != Adapter.LuidLow)
        {
            throw new InvalidOperationException("ANGLE no confirmó el LUID del adaptador solicitado.");
        }
    }

    internal SKCanvas BeginFrame(SwapChainPanel panel, float logicalWidth, float logicalHeight,
        out float paintScaleX, out float paintScaleY)
    {
        float scaleX = panel.CompositionScaleX;
        float scaleY = panel.CompositionScaleY;
        int width = Math.Max(1, (int)Math.Ceiling(logicalWidth * scaleX));
        int height = Math.Max(1, (int)Math.Ceiling(logicalHeight * scaleY));
        if (_windowSurface == 0 || width != _width || height != _height || _scaleX != scaleX || _scaleY != scaleY)
            RecreateSurface(panel, width, height, scaleX, scaleY);

        MakeCurrent();
        if (_skia!.IsAbandoned)
            throw new InvalidOperationException("El contexto Skia de ANGLE dejó de estar disponible.");
        paintScaleX = _target!.Width / logicalWidth;
        paintScaleY = _target.Height / logicalHeight;
        return _surface!.Canvas;
    }

    internal void Present()
    {
        // One submission for the target before ANGLE presents it. Do not wait for GPU completion.
        _surface!.Flush(submit: true, synchronous: false);
        if (Egl.SwapBuffers(_display, _windowSurface) == 0)
            throw Failure("presentar el cuadro");
    }

    internal void EndFrame() => Egl.MakeCurrent(_display, 0, 0, 0);

    private void RecreateSurface(SwapChainPanel panel, int width, int height, float scaleX, float scaleY)
    {
        DestroyWindowSurface();
        int[] attributes =
        [
            Egl.SurfaceType, Egl.WindowBit, Egl.RenderableType, Egl.OpenGles2Bit,
            Egl.RedSize, 8, Egl.GreenSize, 8, Egl.BlueSize, 8, Egl.AlphaSize, 8, Egl.StencilSize, 8, Egl.None
        ];
        if (Egl.BindApi(Egl.OpenGlesApi) == 0 ||
            Egl.ChooseConfig(_display, attributes, out nint config, 1, out int count) == 0 || count == 0)
            throw Failure("elegir el formato de la superficie");

        if (_context == 0)
        {
            _context = Egl.CreateContext(_display, config, 0, [Egl.ClientVersion, 2, Egl.None]);
            if (_context == 0)
                throw Failure("crear el contexto EGL");
        }

        var window = new PropertySet { ["EGLNativeWindowTypeProperty"] = panel };
        nint inspectable = MarshalInspectable<object>.FromManaged(window);
        try
        {
            SetNativeSurfaceSize(inspectable, width, height);
            _windowSurface = Egl.CreateWindowSurface(_display, config, inspectable, End);
        }
        finally
        {
            MarshalInspectable<object>.DisposeAbi(inspectable);
        }
        if (_windowSurface == 0)
            throw Failure("crear la superficie WinUI");
        MakeCurrent();

        if (_skia is null)
        {
            _gl = GRGlInterface.CreateGles(Egl.GetProcAddress) ??
                throw new InvalidOperationException("Skia no pudo cargar OpenGL ES de ANGLE.");
            _skia = GRContext.CreateGl(_gl, new GRContextOptions { GlyphCacheTextureMaximumBytes = 2 * 1024 * 1024 }) ??
                throw new InvalidOperationException("Skia no pudo crear el contexto GPU.");
        }
        else
        {
            _skia.ResetContext();
        }

        if (Egl.QuerySurface(_display, _windowSurface, Egl.Width, out int actualWidth) == 0 ||
            Egl.QuerySurface(_display, _windowSurface, Egl.Height, out int actualHeight) == 0)
            throw Failure("medir la superficie");

        _target = new GRBackendRenderTarget(actualWidth, actualHeight, 0, 8, new GRGlFramebufferInfo(0, GlRgba8));
        _surface = SKSurface.Create(_skia, _target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888) ??
            throw new InvalidOperationException("Skia no pudo asociar la superficie a ANGLE.");
        (_width, _height, _scaleX, _scaleY) = (width, height, scaleX, scaleY);
    }

    private void MakeCurrent()
    {
        if (Egl.MakeCurrent(_display, _windowSurface, _windowSurface, _context) == 0)
            throw Failure("activar el contexto EGL");
    }

    private void DestroyWindowSurface(bool releaseContext = false)
    {
        if (_windowSurface == 0)
            return;
        bool current = Egl.MakeCurrent(_display, _windowSurface, _windowSurface, _context) != 0;
        if (!current)
            _skia?.AbandonContext();
        _surface?.Dispose();
        _surface = null;
        _target?.Dispose();
        _target = null;
        if (releaseContext)
        {
            _skia?.Dispose();
            _skia = null;
        }
        if (current)
            EndFrame();
        Egl.DestroySurface(_display, _windowSurface);
        _windowSurface = 0;
    }

    public void Dispose()
    {
        if (_display == 0)
            return;

        DestroyWindowSurface(releaseContext: true);
        // A resize can fail after the previous window surface has already been released.
        _skia?.AbandonContext();
        _skia?.Dispose();
        _skia = null;
        _gl?.Dispose();
        _gl = null;
        if (_context != 0)
            Egl.DestroyContext(_display, _context);

        lock (DisplayOwners)
        {
            int remaining = DisplayOwners[_display] - 1;
            if (remaining == 0)
            {
                DisplayOwners.Remove(_display);
                Egl.Terminate(_display);
            }
            else
            {
                DisplayOwners[_display] = remaining;
            }
        }
        _display = 0;
    }

    private static InvalidOperationException Failure(string action) =>
        new($"ANGLE no pudo {action} (EGL 0x{Egl.GetError():X}).");
}
