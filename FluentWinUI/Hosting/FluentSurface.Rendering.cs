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
    private readonly FramePacer _framePacer = new();
    private float _layoutWidth;
    private float _layoutHeight;
    private bool _layoutDirty = true;
#if FLUENT_WINUI_TEST_HOST
    internal long LayoutTicks, DrawTicks, SubmitTicks, ReusedScrollRows;
    internal long UpdatedBoxes, PaintedBoxes, UpdateDrawTicks;
    internal bool BenchmarkWasPartial { get; private set; }
    internal long NativeRasterBytes => _pixels?.Length ?? 0;
    internal bool BenchmarkPaused => _motionClock.Paused;

    internal void VerifyBenchmarkFrame(bool expectPartial)
    {
        bool paused = _motionClock.Paused;
        _motionClock.Pause(true);
        try
        {
            int before = VerifiedUpdates;
            VerifyNextUpdate = true;
            PaintBenchmarkFrame();
            if (BenchmarkWasPartial != expectPartial)
                throw new InvalidOperationException($"Unexpected damage path, partial = {BenchmarkWasPartial}");
            if (VerificationError != null || VerifiedUpdates != before + 1)
                throw new InvalidOperationException(VerificationError ?? "Missing pixel comparison");
        }
        finally { _motionClock.Pause(paused); }
    }

    internal void PaintBenchmarkFrame(bool full = false)
    {
        if (_paintDeferral.Busy || _paintDeferral.TargetChangePending)
            throw new InvalidOperationException("A benchmark frame cannot overlap drawing or target cleanup.");
        using var lifetime = new PaintLifetime(this);
        long before = RenderedFrameCount;
        _fullFrame = full;
        _damage = default(UiRect);
        bool painted = _renderBackend == FluentRenderBackend.Gpu ? DrawSelectedGpuFrame() : TryPaintPersistentRaster();
        if (!painted || RenderedFrameCount != before + 1 || ActualRenderBackend != _renderBackend)
            throw new InvalidOperationException($"Missing benchmark frame. {GpuSelectionDetail} {LastRenderError}");
    }
    internal bool VerifyNextUpdate;
    internal long ImageBytes => _renderer?.RasterImageCacheBytes ?? 0;
    internal int VerifiedUpdates;
    internal string? VerificationError;
#endif
    private bool _frameQueued;
    private bool _listeningForFrames;
    private bool _hasVisibleBlur;
    private bool _hasVisibleCards;
    private bool _gpuIsSoftware;
    private RenderScene? _pageBackground;
    private DispatcherQueueTimer? _bindingTimer;
    private BackdropMaterial _pageMaterial;

    internal void SetPageBackground(FluentElement background, BackdropMaterial material)
    {
        var scene = new RenderScene(_motionClock) { Palette = Palette, PaintMotionEnabled = _scene.PaintMotionEnabled };
        background.Apply(scene);
#if DEBUG
        if (_pendingComposition is not null)
        {
            _pendingBackground = (scene, material);
            return;
        }
#endif
        SetBackgroundScene(scene, material);
    }

    private void SetBackgroundScene(RenderScene scene, BackdropMaterial material)
    {
        if (_pageBackground is { } previous)
        {
            previous.LayoutInvalidated -= InvalidateSceneLayout;
            previous.SetActionsAttached(false);
        }
        scene.SetActionsAttached(IsLoaded);
        scene.LayoutInvalidated += InvalidateSceneLayout;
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

    private UiRect? _damage;
    private bool _fullFrame;

    internal void InvalidateImage(string path)
    {
        if (_renderer is null)
            throw new InvalidOperationException("InvalidateImage requires a mounted surface.");
        _renderer.InvalidateImage(path);
        RequestFrame();
    }

    internal Task<bool> PreloadImageAsync(string path, double width, double height,
        ImageFit fit, CancellationToken cancellationToken)
    {
        if (_renderer is null)
            throw new InvalidOperationException("PreloadImageAsync requires a mounted surface.");
        return _renderer.PreloadImageAsync(path, (float)(width * _rasterizationScale),
            (float)(height * _rasterizationScale), fit, cancellationToken);
    }

    internal void UpdateText(string id, string text)
    {
        if (_renderer is null)
            throw new InvalidOperationException("UpdateText requires a mounted surface.");

        // A new Apply can leave already-arranged roots in Boxes until the
        // queued frame runs. Resolve text against the current composition, not
        // just the previous frame's nonempty boxes. Keep the warm update fast path.
        if (_layoutDirty || _scene.Boxes.IsEmpty ||
            _layoutWidth != (float)ActualWidth || _layoutHeight != (float)ActualHeight)
            ArrangeScene();
        var update = _scene.UpdateText(id, text, _renderer);
#if FLUENT_WINUI_TEST_HOST
        UpdatedBoxes += update.ArrangedBoxes;
#endif
        if (!update.Changed)
            return;
        if (update.Damage is not { } rect)
        {
            InvalidateSceneLayout();
            return;
        }
        if (_damage is { Width: > 0, Height: > 0 } previous)
        {
            float x = Math.Min(previous.X, rect.X), y = Math.Min(previous.Y, rect.Y);
            rect = new(x, y, Math.Max(previous.Right, rect.Right) - x, Math.Max(previous.Bottom, rect.Bottom) - y);
        }
        _damage = rect;
        QueueFrame();
    }

    internal void RequestFrame()
    {
        _fullFrame = true;
        QueueFrame();
    }

    internal void RequestPaintFrame()
    {
        _damage ??= default(UiRect);
        QueueFrame();
    }

    private void QueueFrame()
    {
        if (_renderer is null || _frameQueued || !_paintVisible)
            return;
        if (_paintDeferral.TryDefer(HostPaintWork.Frame))
        {
            ScheduleDeferredPaintWork();
            return;
        }

        _frameQueued = DispatcherQueue.TryEnqueue(_drawQueuedFrame);
    }

    private void DrawQueuedFrame()
    {
        _frameQueued = false;
        if (_renderer is null || !_paintVisible)
            return;
        if (_paintDeferral.TryDefer(HostPaintWork.Frame))
        {
            ScheduleDeferredPaintWork();
            return;
        }

        using var lifetime = new PaintLifetime(this);
        try { ArrangeScene(); }
        catch (Exception error)
        {
            _layoutDirty = true;
            ReportRenderingFailure(error);
            return;
        }
        // Arrangement also invokes user predicates. If one changed the
        // backend or unloaded the host, do not create/paint another target.
        if (!_paintVisible || _paintDeferral.TargetChangePending)
            return;
        if (_layoutWidth <= 0 || _layoutHeight <= 0)
        {
            ListenForAnimationFrames(false);
            return;
        }

        bool useGpu = GpuInitializationError is null &&
            RenderBackendPolicy.UseGpu(_renderBackend, _hasVisibleBlur, _hasVisibleCards ||
                (_renderBackend == FluentRenderBackend.Auto && _renderProfile == FluentRenderProfile.Performance &&
                 (_scene.HasVisibleParticles((float)(XamlRoot?.RasterizationScale ?? 1)) ||
                 _pageBackground?.HasVisibleParticles((float)(XamlRoot?.RasterizationScale ?? 1)) == true)));
        if (useGpu)
        {
            if (_renderProfile == FluentRenderProfile.Performance && DrawSelectedGpuFrame())
                return;
            if (!_paintVisible || _paintDeferral.TargetChangePending)
                return;
            if (DrawGpuFrame())
                return;
        }

        if (!_paintVisible || _paintDeferral.TargetChangePending)
            return;
        // Native editors trigger several compositor updates while a form opens.
        // Keep a single backing store for its lifetime, even on full redraws.
        if (_pageBackground is null &&
            (_textBoxes.Count != 0 || ((_persistentRaster is not null || _damage.HasValue) && _scene.CanRedrawRegion)) &&
            TryPaintPersistentRaster())
            return;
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

    internal Exception? LastRenderError { get; private set; }

    private void ReportRenderingFailure(Exception error)
    {
        LastRenderError = error;
        _renderer?.ReleaseRetainedFrame();
        _fullFrame = true;
        ListenForAnimationFrames(false);
        Trace.TraceError("FluentWinUI frame failed while painting: {0}", error);
    }

    private static bool IsGpuStartupFailure(Exception error)
    {
        // Driver failures thrown asynchronously by the vendor control's Loaded event cannot be intercepted here.
        return error.GetBaseException() is DllNotFoundException or EntryPointNotFoundException or
            BadImageFormatException or PlatformNotSupportedException or COMException;
    }

    private void DetachTarget()
    {
        _renderer?.ReleaseRetainedFrame();
        DetachPersistentRaster();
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
        if (!ReferenceEquals(sender, _rasterTarget) || !_paintVisible || _paintDeferral.TargetChangePending)
            return;
        if (_paintingScene) { RequestFrame(); return; }
        using var lifetime = new PaintLifetime(this);

        float scale = (float)(XamlRoot?.RasterizationScale ?? 1);
        try { PaintScene(e.Surface.Canvas, FluentRenderBackend.Raster, SKColors.Transparent, scale, scale); }
        catch (Exception error) { ReportRenderingFailure(error); }
    }

    private void PaintGpuScene(object? sender, SKPaintGLSurfaceEventArgs e)
    {
        if (sender is not SKSwapChainPanel target || !ReferenceEquals(target, _gpuTarget) ||
            !_paintVisible || _paintDeferral.TargetChangePending)
            return;
        if (_paintingScene) { RequestFrame(); return; }
        using var lifetime = new PaintLifetime(this);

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

        try
        {
            _scene.SetHardwareCardsEnabled(!_gpuIsSoftware && !string.IsNullOrEmpty(GpuRendererName));
            PaintGpuCanvas(e.Surface.Canvas, context, target.CompositionScaleX, target.CompositionScaleY);
        }
        catch (Exception error) { ReportRenderingFailure(error); }
    }

    private bool PaintGpuCanvas(SKCanvas canvas, GRContext context, float scaleX, float scaleY)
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
        if (!PaintScene(canvas, FluentRenderBackend.Gpu, background, scaleX, scaleY, context))
            return false;
        context.GetResourceCacheUsage(out _, out long cacheBytes);
        GpuCacheBytes = cacheBytes;
        return true;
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

    private bool PaintScene(SKCanvas canvas, FluentRenderBackend backend, SKColor clearColor, float scaleX, float scaleY,
        GRContext? context = null)
    {
        if (_paintingScene || !_paintVisible || _paintDeferral.TargetChangePending)
            return false;
        _paintingScene = true;
        try { return PaintSceneCore(canvas, backend, clearColor, scaleX, scaleY, context); }
        finally { _paintingScene = false; }
    }

    private bool PaintSceneCore(SKCanvas canvas, FluentRenderBackend backend, SKColor clearColor, float scaleX, float scaleY,
        GRContext? context)
    {
        if (Palette.IsHighContrast)
        {
            var background = Palette[ThemeColor.Surface];
            clearColor = new SKColor(background.Red, background.Green, background.Blue, background.Alpha);
        }
        if (_renderer is null || !_paintVisible)
            return false;

        ArrangeScene();
        if (!_paintVisible || _paintDeferral.TargetChangePending)
            return false;
        _renderer.AllowGpuParticles = backend == FluentRenderBackend.Gpu && _scene.HardwareCardsEnabled &&
            !_gpuIsSoftware && _renderProfile == FluentRenderProfile.Performance;
        _lastHeavyFrame = Environment.TickCount64;
        _scene.AdvanceInteractions();
        _pageBackground?.AdvanceInteractions();
        if (!_paintVisible || _paintDeferral.TargetChangePending)
            return false;
        var damage = _fullFrame ? null : _damage;
        _damage = null;
        _fullFrame = false;
        // Keep the raster root identifiable for backdrop sampling. A saved layer
        // can have different pixels from the surface returned by canvas.Surface.
        var originalMatrix = canvas.TotalMatrix;
        int saveCount = backend == FluentRenderBackend.Raster ? canvas.SaveCount : canvas.Save();
        var particleOwner = _renderer;
        particleOwner.BeginParticleHostFrame();
        try
        {
            canvas.Scale(scaleX, scaleY);
#if FLUENT_WINUI_TEST_HOST
            BenchmarkWasPartial = false;
            long updateStart = Stopwatch.GetTimestamp();
#endif
            if (damage is not { } rect || _pageBackground is not null ||
                !_renderer.TryDrawUpdated(canvas, _scene, rect, clearColor, out int painted, context, _persistentRaster != null))
            {
                canvas.Clear(clearColor);
                if (_pageBackground is not null)
                {
                    _renderer.Draw(canvas, _pageBackground);
                    if (!_paintVisible || _paintDeferral.TargetChangePending)
                        return false;
                    _renderer.DrawPageBackdrop(canvas, _layoutWidth, _layoutHeight, _pageMaterial);
                }
#if FLUENT_WINUI_TEST_HOST
                long drawStart = Stopwatch.GetTimestamp();
#endif
                _renderer.Draw(canvas, _scene, _textBoxes.Count == 0 ? null : _paintTextBox);
#if FLUENT_WINUI_TEST_HOST
                DrawTicks += Stopwatch.GetTimestamp() - drawStart;
                ReusedScrollRows += _renderer.ReusedRows;
                PaintedBoxes += _scene.Boxes.Length;
#endif
            }
#if FLUENT_WINUI_TEST_HOST
            else
            {
                BenchmarkWasPartial = true;
                PaintedBoxes += painted;
            }
            UpdateDrawTicks += Stopwatch.GetTimestamp() - updateStart;
            if (VerifyNextUpdate)
            {
                VerifyNextUpdate = false;
                try
                {
                    ProbeCheckPixels(canvas, _scene, clearColor);
                    VerifiedUpdates++;
                }
                catch (Exception e) { VerificationError = e.ToString(); }
            }
#endif
        }
        finally
        {
            particleOwner.EndParticleHostFrame();
            canvas.RestoreToCount(saveCount);
            if (backend == FluentRenderBackend.Raster)
                canvas.SetMatrix(originalMatrix);
        }

        // The active native resource remains alive through restore and submit
        // cleanup. Never present an old frame for an unloaded/replaced target.
        if (!_paintVisible || _paintDeferral.TargetChangePending)
            return false;
        LastRenderError = null;
        ActualRenderBackend = backend;
        RenderedFrameCount++;
        ScheduleImageTrim();
        ListenForAnimationFrames(_paintVisible && !_motionClock.Paused &&
            HasFrameDemand);
        return true;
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
            _framePacer.Reset();
        }

        _listeningForFrames = listen;
    }

    private void OnAnimationFrame(object? sender, object args)
    {
        if (!_listeningForFrames || !_paintVisible || _motionClock.Paused || _renderer is null)
            return;

        // Use actual compositor opportunities, not a guessed 60 Hz timer or nominal display mode.
        // RenderingTime can repeat and the compositor can change its cadence after a monitor move.
        bool compositionClock = args is RenderingEventArgs;
        long ticks = args is RenderingEventArgs frame ? frame.RenderingTime.Ticks
            : Stopwatch.GetElapsedTime(0).Ticks;
        if (!_framePacer.ShouldRender(ticks, IsBatterySaving, compositionClock))
            return;
        // Preset clients share this one admitted opportunity and the monotonic host clock.
        // Their own invalidations are coalesced with the normal animation paint request.
        try
        {
            _animationTicks?.Advance();
            if (_renderer is not null && _paintVisible && !_motionClock.Paused)
                RequestPaintFrame();
        }
        catch (Exception error) { ReportRenderingFailure(error); }
    }

    private void UpdateBindingTimer()
    {
        if (!IsLoaded || (!_scene.NeedsBindingPoll && _pageBackground?.NeedsBindingPoll != true))
        {
            _bindingTimer?.Stop();
            return;
        }
        if (_bindingTimer is null)
        {
            _bindingTimer = DispatcherQueue.CreateTimer();
            _bindingTimer.Interval = TimeSpan.FromMilliseconds(33);
            _bindingTimer.Tick += (_, _) =>
            {
                if (_layoutDirty || !_paintVisible || _paintDeferral.Busy || _paintDeferral.TargetChangePending)
                    return;
                try
                {
                    using var lifetime = new PaintLifetime(this);
                    _scene.RefreshBindings();
                    if (_paintVisible && !_paintDeferral.TargetChangePending)
                        _pageBackground?.RefreshBindings();
                }
                catch (Exception error)
                {
                    // Poll delegates are user code, like frame delegates. Stop
                    // retrying the same error at timer cadence; a subsequent
                    // successful layout may restart polling.
                    _bindingTimer?.Stop();
                    _layoutDirty = true;
                    ReportRenderingFailure(error);
                }
            };
        }
        if (!_bindingTimer.IsRunning) _bindingTimer.Start();
    }

    private void ArrangeScene()
    {
        float width = (float)ActualWidth;
        float height = (float)ActualHeight;
        if (_layoutDirty || _layoutWidth != width || _layoutHeight != height)
        {
            _layoutDirty = false;
#if FLUENT_WINUI_TEST_HOST
            long layoutStart = Stopwatch.GetTimestamp();
#endif
            _scene.Arrange(width, height, _renderer);
#if FLUENT_WINUI_TEST_HOST
            LayoutTicks += Stopwatch.GetTimestamp() - layoutStart;
            UpdatedBoxes += _scene.Boxes.Length;
#endif
            _pageBackground?.ArrangeBackground(width, height, _renderer);
            UpdateBindingTimer();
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
            if (box.IsHidden || box.EffectiveOpacity == 0 || !box.Node.Style.Backdrop.HasBlur || !box.Node.IsPlaneVisible)
                continue;

            var bounds = box.Node.HasProjection ? box.ProjectedBounds : box.Bounds;
            float left = Math.Max(bounds.X, 0);
            float top = Math.Max(bounds.Y, 0);
            float right = Math.Min(bounds.Right, width);
            float bottom = Math.Min(bounds.Bottom, height);
            if (!box.Node.HasProjection && box.ClipBounds is { } clip)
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
