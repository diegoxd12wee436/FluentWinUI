using System.Diagnostics;
using System.Runtime.InteropServices;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private const uint GlRenderer = 0x1F01;
    private readonly DispatcherQueueHandler _drawQueuedFrame;
    private SkiaRenderer? _renderer;
    private SKSwapChainPanel? _gpuTarget;
    private SKXamlCanvas? _rasterTarget;
    private GRContext? _gpuContext;
    private long _activeGpuCacheLimit;
    private long _lastAnimationFrame;
    private float _layoutWidth;
    private float _layoutHeight;
    private bool _layoutDirty = true;
    private bool _frameQueued;
    private bool _listeningForFrames;
    private bool _hasVisibleBlur;
    private bool _hasVisibleCards;
    private bool _gpuIsSoftware;
    private RenderScene? _pageBackground;
    private BackdropMaterial _pageMaterial;

    internal void SetPageBackground(FluentElement background, BackdropMaterial material)
    {
        var scene = new RenderScene { Palette = Palette, PaintMotionEnabled = _scene.PaintMotionEnabled };
        background.Apply(scene);
        _pageBackground = scene;
        _pageMaterial = material;
        _layoutDirty = true;
        RequestFrame();
    }

    internal void InvalidateSceneLayout()
    {
        _layoutDirty = true;
        RequestFrame();
    }

    internal void RequestFrame()
    {
        if (_renderer is null || _frameQueued || !_paintVisible)
            return;

        _frameQueued = DispatcherQueue.TryEnqueue(_drawQueuedFrame);
    }

    private void DrawQueuedFrame()
    {
        _frameQueued = false;
        if (_renderer is null || !_paintVisible)
            return;

        ArrangeScene();
        if (_layoutWidth <= 0 || _layoutHeight <= 0)
        {
            ListenForAnimationFrames(false);
            return;
        }

        bool useGpu = GpuInitializationError is null &&
            (_renderBackend == FluentRenderBackend.Gpu ||
             (_renderBackend == FluentRenderBackend.Auto &&
                (_renderProfile == FluentRenderProfile.Performance || _hasVisibleBlur || _hasVisibleCards)));
        if (useGpu)
        {
            if (_renderProfile == FluentRenderProfile.Performance && DrawSelectedGpuFrame())
                return;
            if (DrawGpuFrame())
                return;
        }

        if (_rasterTarget is null)
        {
            DetachTarget();
            var target = new SKXamlCanvas { IsHitTestVisible = false };
            _rasterTarget = target;
            target.PaintSurface += PaintRasterScene;
            Children.Add(target);
        }
        else
        {
            _rasterTarget.Invalidate();
        }
    }

    private bool DrawGpuFrame()
    {
        try
        {
            if (_gpuTarget is null)
            {
                DetachTarget();
                var target = new SKSwapChainPanel
                {
                    DrawInBackground = false,
                    EnableRenderLoop = false,
                    IsHitTestVisible = false
                };
                _gpuTarget = target;
                target.PaintSurface += PaintGpuScene;
                Children.Add(target);
            }
            else
            {
                _gpuTarget.Invalidate();
            }

            return true;
        }
        catch (Exception e) when (IsGpuStartupFailure(e))
        {
            GpuInitializationError = e.GetBaseException().Message;
            Trace.TraceWarning("FluentWinUI GPU surface fell back to raster: {0}", GpuInitializationError);
            DetachTarget();
            return false;
        }
    }

    private static bool IsGpuStartupFailure(Exception error)
    {
        // Driver failures thrown asynchronously by the vendor control's Loaded event cannot be intercepted here.
        return error.GetBaseException() is DllNotFoundException or EntryPointNotFoundException or
            BadImageFormatException or PlatformNotSupportedException or COMException;
    }

    private void DetachTarget()
    {
        DetachSelectedGpuTarget();
        if (_rasterTarget is { } raster)
        {
            _rasterTarget = null;
            raster.PaintSurface -= PaintRasterScene;
            Children.Remove(raster);
        }

        if (_gpuTarget is { } gpu)
        {
            _gpuTarget = null;
            gpu.PaintSurface -= PaintGpuScene;
            Children.Remove(gpu);
        }

        _gpuContext = null;
        _activeGpuCacheLimit = 0;
        _scene.SetHardwareCardsEnabled(false);
        ActualRenderBackend = null;
        GpuCacheBytes = 0;
        GpuRendererName = null;
        _gpuIsSoftware = false;
    }

    private void PaintRasterScene(object? sender, SKPaintSurfaceEventArgs e)
    {
        if (!ReferenceEquals(sender, _rasterTarget))
            return;

        float scale = (float)(XamlRoot?.RasterizationScale ?? 1);
        PaintScene(e.Surface.Canvas, FluentRenderBackend.Raster, SKColors.Transparent, scale, scale);
    }

    private void PaintGpuScene(object? sender, SKPaintGLSurfaceEventArgs e)
    {
        if (sender is not SKSwapChainPanel target || !ReferenceEquals(target, _gpuTarget))
            return;

        var context = target.GRContext;
        if (context is null || context.IsAbandoned)
        {
            _scene.SetHardwareCardsEnabled(false);
            GpuInitializationError = "El contexto gráfico de Skia dejó de estar disponible.";
            RequestFrame();
            return;
        }

        if (!ReferenceEquals(context, _gpuContext))
        {
            _activeGpuCacheLimit = 0;
            GpuRendererName = TryReadGpuRendererName();
            _gpuIsSoftware = IsSoftwareRenderer(GpuRendererName);
            _gpuContext = context;
        }

        if (_renderBackend == FluentRenderBackend.Auto && _gpuIsSoftware)
        {
            GpuInitializationError = $"El backend automático usó raster porque ANGLE eligió {GpuRendererName}.";
            RequestFrame();
            return;
        }

        _scene.SetHardwareCardsEnabled(!_gpuIsSoftware && !string.IsNullOrEmpty(GpuRendererName));
        PaintGpuCanvas(e.Surface.Canvas, context, target.CompositionScaleX, target.CompositionScaleY);
    }

    private void PaintGpuCanvas(SKCanvas canvas, GRContext context, float scaleX, float scaleY)
    {
        long cacheLimit = GpuResourceCacheLimit;
        if (_activeGpuCacheLimit != cacheLimit)
        {
            context.SetResourceCacheLimit(cacheLimit);
            _activeGpuCacheLimit = cacheLimit;
        }

        if (_selectedGpu is not null)
            _scene.SetHardwareCardsEnabled(true);
        SKColor background = Palette.IsDark ? new SKColor(32, 32, 32) : new SKColor(248, 248, 248);
        PaintScene(canvas, FluentRenderBackend.Gpu, background, scaleX, scaleY);
        context.GetResourceCacheUsage(out _, out long cacheBytes);
        GpuCacheBytes = cacheBytes;
    }

    private static string? TryReadGpuRendererName()
    {
        // PaintSurface runs while the ANGLE GL context is current.
        try
        {
            return Marshal.PtrToStringUTF8(GetGlString(GlRenderer));
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return null;
        }
    }

    private static bool IsSoftwareRenderer(string? renderer) =>
        renderer is not null && (renderer.Contains("Basic Render Driver", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("WARP", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase));

    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    [DllImport("libGLESv2.dll", EntryPoint = "glGetString", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
    private static extern nint GetGlString(uint name);

    private void PaintScene(SKCanvas canvas, FluentRenderBackend backend, SKColor clearColor, float scaleX, float scaleY)
    {
        if (Palette.IsHighContrast)
        {
            var background = Palette[ThemeColor.Surface];
            clearColor = new SKColor(background.Red, background.Green, background.Blue, background.Alpha);
        }
        if (_renderer is null || !_paintVisible)
            return;

        ArrangeScene();
        _scene.AdvanceAnimations();
        canvas.Clear(clearColor);
        int saveCount = canvas.Save();
        try
        {
            canvas.Scale(scaleX, scaleY);
            if (_pageBackground is not null)
            {
                _renderer.Draw(canvas, _pageBackground);
                _renderer.DrawPageBackdrop(canvas, _layoutWidth, _layoutHeight, _pageMaterial);
            }
            _renderer.Draw(canvas, _scene, _textBoxes.Count == 0 ? null : _paintTextBox);
        }
        finally
        {
            canvas.RestoreToCount(saveCount);
        }

        ActualRenderBackend = backend;
        RenderedFrameCount++;
        ListenForAnimationFrames(_paintVisible &&
            (_scene.HasActiveAnimations || _pageBackground?.HasActiveAnimations == true));
    }

    private void ListenForAnimationFrames(bool listen)
    {
        if (listen == _listeningForFrames)
            return;

        if (listen)
            CompositionTarget.Rendering += OnAnimationFrame;
        else
        {
            CompositionTarget.Rendering -= OnAnimationFrame;
            _lastAnimationFrame = 0;
        }

        _listeningForFrames = listen;
    }

    private void OnAnimationFrame(object? sender, object args)
    {
        if (IsBatterySaving)
        {
            long now = Stopwatch.GetTimestamp();
            if (Stopwatch.GetElapsedTime(_lastAnimationFrame, now) < TimeSpan.FromMilliseconds(32))
                return;
            _lastAnimationFrame = now;
        }

        RequestFrame();
    }

    private void ArrangeScene()
    {
        float width = (float)ActualWidth;
        float height = (float)ActualHeight;
        if (_layoutDirty || _layoutWidth != width || _layoutHeight != height)
        {
            _layoutDirty = false;
            _scene.Arrange(width, height, _renderer);
            _pageBackground?.ArrangeBackground(width, height, _renderer);
            _hasVisibleBlur = _pageMaterial.HasBlur || HasVisibleBackdrop(width, height);
            _hasVisibleCards = _scene.HasVisibleGpuCard();
            _layoutWidth = width;
            _layoutHeight = height;
            ArrangeTextBoxes(width, height);
            if (_popupFocusDirty)
            {
                _popupFocusDirty = false;
                FocusSceneTarget();
            }
        }
        else
        {
            if (_scene.RefreshEnabled())
                RefreshTextBoxEnabledStates();
            _pageBackground?.RefreshEnabled();
        }
    }

    private bool HasVisibleBackdrop(float width, float height)
    {
        foreach (ref readonly var box in _scene.Boxes)
        {
            if (box.IsHidden || box.EffectiveOpacity == 0 || !box.Node.Style.Backdrop.HasBlur)
                continue;

            var bounds = box.Bounds;
            float left = Math.Max(bounds.X, 0);
            float top = Math.Max(bounds.Y, 0);
            float right = Math.Min(bounds.Right, width);
            float bottom = Math.Min(bounds.Bottom, height);
            if (box.ClipBounds is { } clip)
            {
                left = Math.Max(left, clip.X);
                top = Math.Max(top, clip.Y);
                right = Math.Min(right, clip.Right);
                bottom = Math.Min(bottom, clip.Bottom);
            }

            if (right > left && bottom > top)
                return true;
        }

        return false;
    }
}
