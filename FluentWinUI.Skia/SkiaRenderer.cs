using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer : ITextMeasurer, IDisposable
{
    private readonly SKPaint _paint = new() { IsAntialias = true };
    private readonly SKPaint _opacityPaint = new();
    private SKPaint? _shapePaint;
    private SKFont? _labelFont;
    internal SKFont LabelFont => _labelFont ??= EnsureUsableFont(new SKFont(SKTypeface.Default, 13),
        13, (int)SKFontStyleWeight.Normal, SKFontStyleSlant.Upright, "system default");
    internal SKPaint ShapePaint => _shapePaint ??= new SKPaint
    {
        IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round
    };
    private readonly Stack<(int Start, int End, float InheritedOpacity, int RestoreCount, long GroupCharge)> _opacityLayers = new();

    public void Draw(SKCanvas canvas, RenderScene scene) => Draw(canvas, scene, null);

    /// <summary>Draws the scene and optionally reports opacity and dynamic foregrounds to native editors.</summary>
    public void Draw(SKCanvas canvas, RenderScene scene, Action<RenderNode, float, UiColor?>? paintTextBox)
    {
        DrawCore(canvas, scene, paintTextBox, default);
        DrawDragDropPreview(canvas, scene);
    }

    // A section is only used by bounded shared-element captures; normal painting selects all boxes.
    private readonly record struct PaintSection(int First, int End, bool Outside, bool Active)
    {
        public bool Includes(int index) => !Active || ((index >= First && index <= End) != Outside);
    }

    private void DrawCore(SKCanvas canvas, RenderScene scene, Action<RenderNode, float, UiColor?>? paintTextBox,
        PaintSection section)
    {
        // Full rendering on an incompatible scene cannot reuse the old backing store.
        // Do not keep a second viewport alive after navigating to effects or masks.
        if (!section.Active && (_retained != null || _preservedTarget != null) &&
            !(_retainedContext is null ? scene.CanRedrawRegion : scene.CanRedrawGpuRegion))
            ReleaseRetainedFrame();
        _retainedScene = null;
        ReusedRows = 0;
        GroupEffectFallbacks = 0;
        AlphaMaskFallbacks = 0;
        long initialVersion = scene.LayoutVersion;
        // Sampling can synchronously lose focus and replace the composition.
        // Take spans only after that phase, and never use one after a callback
        // rebuilds the arrangement.
        // Shared captures sample the current frame; only the host owns frame demand and sibling clocks.
        if (!section.Active) scene.BeginPaintMotionFrame();
        BeginParticles(scene, section.Active);
        long version = scene.LayoutVersion;
        _backdropSlot = 0;
        _rootCanvas = canvas.SaveCount == 1;
        var boxes = scene.Boxes;
        var scrollbars = scene.PaintedScrollbars;
        int nextScrollbar = 0;
        float inheritedOpacity = 1;
        try
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                if (scene.LayoutVersion != version) break;
                // A value copy is safe even if a paint callback clears the list.
                var box = scene.ProjectedOrder.IsEmpty ? boxes[i] : scene.PaintedBox(i);
                // Hidden branches cannot paint. Still finish any ancestor layers
                // and decorations due at the end of the skipped range.
                if (box.IsHidden && paintTextBox is null && box.LastDescendantIndex > i &&
                    (nextScrollbar == scrollbars.Length ||
                     scrollbars[nextScrollbar].PaintAfterBoxIndex >= box.LastDescendantIndex))
                {
                    i = box.LastDescendantIndex;
                    DrawTrailingDecorations(canvas, scene, i, ref nextScrollbar, ref inheritedOpacity, section);
                    RestoreOpacityLayers(canvas, i, -1, ref inheritedOpacity);
                    continue;
                }
                UiColor? foreground = null;
                bool visible = section.Includes(i) && box.Node.IsPlaneVisible && !box.IsHidden && box.EffectiveOpacity > 0 && inheritedOpacity > 0;
                if (visible)
                {
                    var elapsed = scene.GetPaintMotionElapsed(box);
                    if (scene.LayoutVersion != version) break;
                    float dynamicOpacity = box.Node.ResolvePaintOpacity(elapsed, !scene.PaintMotionEnabled);
                    if (scene.LayoutVersion != version) break;
                    float opacity = box.LayerOpacity * dynamicOpacity;
                    int restoreCount = 0;
                    long charge = 0;
                    if (box.GroupScope?.Owner == box.Node)
                    {
                        restoreCount = canvas.Save();
                        try { BeginGroup(canvas, box, box.Node.GroupPaint!, opacity, restoreCount, out charge); }
                        catch { canvas.RestoreToCount(restoreCount); throw; }
                    }
                    else if (opacity is > 0 and < 1)
                    {
                        _opacityPaint.Color = SKColors.White.WithAlpha((byte)Math.Round(opacity * 255));
                        restoreCount = SaveOpacityLayer(canvas, scene, box, i,
                            nextScrollbar == scrollbars.Length || scrollbars[nextScrollbar].PaintAfterBoxIndex > box.LastDescendantIndex);
                    }
                    if (restoreCount != 0 || dynamicOpacity != 1)
                        _opacityLayers.Push((i, box.LastDescendantIndex, inheritedOpacity, restoreCount, charge));
                    inheritedOpacity *= dynamicOpacity;
                    visible = inheritedOpacity > 0;
                    if (visible && (box.Node.HasProjection || !box.Node.CanCacheRowPixels ||
                        !TryDrawRetainedRow(canvas, scene, box, elapsed)))
                        foreground = DrawClippedBox(canvas, scene, box, elapsed, i);
                }
                if (scene.LayoutVersion != version) break;
                if (box.Node.TextBox is not null)
                    paintTextBox?.Invoke(box.Node, visible ? box.EffectiveOpacity * inheritedOpacity : 0, foreground);
                if (scene.LayoutVersion != version) break;

                DrawTrailingDecorations(canvas, scene, i, ref nextScrollbar, ref inheritedOpacity, section);
                RestoreOpacityLayers(canvas, i, -1, ref inheritedOpacity);
            }
        }
        finally
        {
            if (!section.Active) scene.EndPaintMotionFrame();
            _badges.Clear();
            _pendingFocus = null;
            while (_opacityLayers.TryPop(out var layer))
                RestoreGroupLayer(canvas, layer.RestoreCount);
            _liveGroupPixels = 0;
            EndParticles();
            if (!section.Active && !_particleHostFrame)
                TrimBackdropSlots(_backdropSlot, trimPage: false);
            if (scene.LayoutVersion != initialVersion) scene.RequestPaintRestart();
        }
    }

    private void RestoreOpacityLayers(SKCanvas canvas, int end, int keepThrough, ref float inheritedOpacity)
    {
        while (_opacityLayers.TryPeek(out var layer) && layer.End == end && layer.Start > keepThrough)
        {
            _opacityLayers.Pop();
            inheritedOpacity = layer.InheritedOpacity;
            RestoreGroupLayer(canvas, layer.RestoreCount);
            _liveGroupPixels -= layer.GroupCharge;
        }
    }

    private UiColor? DrawClippedBox(SKCanvas canvas, RenderScene scene, in LayoutBox box, TimeSpan elapsed, int index,
        ElementTransform? sampledTransform = null)
    {
        var bounds = box.Bounds;
        var clip = box.Node.HasProjection ? null : box.ClipBounds;
        if (bounds.Width <= 0 || bounds.Height <= 0 || clip is { Width: <= 0 } or { Height: <= 0 })
            return null;

        var transform = sampledTransform ?? box.Node.ResolvePaintTransform(elapsed, !scene.PaintMotionEnabled);
        bool transformed = !transform.IsIdentity;
        bool restore = clip is not null || transformed || box.Node.HasProjection;
        int saved = restore ? canvas.Save() : 0;

        try
        {
            ApplyClipAndTransform(canvas, box, transform);

            if (box.GpuCard is null || scene.HardwareCardsEnabled)
            {
                var style = box.Node.ResolvePaintStyle(scene.Palette);
                if (!box.IsEnabled)
                    style = style with
                    {
                        Foreground = scene.Palette[ThemeColor.TextDisabled],
                        Background = box.Node.IsButton ? scene.Palette[ThemeColor.Button] : style.Background
                    };
                // A focusable container owns its ring, even when opaque children fill it.
                bool deferFocus = box.LastDescendantIndex > index && scene.VisibleFocus == box.Node;
                float scale = DrawBox(canvas, box, scene, style, elapsed, deferFocus);
                if (deferFocus)
                    _pendingFocus = new(index, box.LastDescendantIndex, transform, scale, style);
                if (box.Node.BadgeText is not null)
                    _badges.Push(new(index, box.LastDescendantIndex, transform, scale));
                if (box.Node.TextBox is not null && (box.Node.HasPaintForeground || style.HasCustomForeground))
                    return style.Foreground;
            }
            else if (box.GpuCard == box.Node)
                DrawUnavailableCard(canvas, box, scene.Palette);
            return null;
        }
        finally
        {
            if (restore)
                canvas.RestoreToCount(saved);
        }
    }

    private void ApplyClipAndTransform(SKCanvas canvas, in LayoutBox box, ElementTransform transform)
    {
        if (box.Node.Geometry is { Flat: false } plane) ApplyPlane(canvas,plane);
        else if (box.ClipBounds is { } ancestor)
            canvas.ClipRect(SKRect.Create(ancestor.X, ancestor.Y, ancestor.Width, ancestor.Height));
        if (transform.IsIdentity)
            return;

        var bounds = box.Bounds;
        float pivotX = (float)Math.Min(float.MaxValue, bounds.X + (double)bounds.Width * transform.PivotX);
        float pivotY = (float)Math.Min(float.MaxValue, bounds.Y + (double)bounds.Height * transform.PivotY);
        canvas.Translate(transform.TranslationX, transform.TranslationY);
        canvas.RotateDegrees(transform.Rotation, pivotX, pivotY);
        canvas.Scale(transform.ScaleX, transform.ScaleY, pivotX, pivotY);
    }

    private void DrawUnavailableCard(SKCanvas canvas, in LayoutBox box, FluentPalette palette)
    {
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        DrawFill(canvas, rect, box.Node.Style.Corners, ToSkia(palette[ThemeColor.SurfaceRaised]));
        const string notice = "GPU no disponible";
        var run = GetTextRun(notice, new TextStyle());
        var line = run.Lines[0];
        if (line.Blob is not null)
        {
            canvas.Save();
            canvas.ClipRect(rect);
            _paint.Color = ToSkia(palette[ThemeColor.Text]);
            canvas.DrawText(line.Blob, rect.MidX - line.Width / 2,
                rect.MidY - run.Measurement.Height / 2 + run.Baseline, _paint);
            canvas.Restore();
        }
    }

    private void DrawScrollbar(SKCanvas canvas, VirtualScrollViewport viewport)
    {
        var thumb = viewport.ThumbBounds;
        bool horizontal = viewport.Axis == ScrollAxis.Horizontal;
        if (viewport.MaximumOffset <= 0 || (horizontal ? thumb.Height < 6 || thumb.Width <= 0 : thumb.Width < 6 || thumb.Height <= 0))
            return;

        var indicator = horizontal ? SKRect.Create(thumb.X, thumb.Y + (thumb.Height - 5) / 2, thumb.Width, 5)
            : SKRect.Create(thumb.X + (thumb.Width - 5) / 2, thumb.Y, 5, thumb.Height);
        DrawFill(canvas, indicator, 2.5f, new SKColor(140, 164, 184, 200));
    }

    private float DrawBox(SKCanvas canvas, in LayoutBox box, RenderScene scene, ElementStyle style, TimeSpan elapsed, bool deferFocus = false)
    {
        var state = box.IsEnabled ? scene.GetVisualState(box.Node) : default;
        var bounds = box.Bounds;
        var rect = SKRect.Create(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var imageDeviceBounds = style.Image is null ? default : canvas.TotalMatrix.MapRect(rect);
        float scale = style.InteractionScale(state);
        bool scaled = float.IsFinite(scale) && scale > 0 && scale != 1;
        int saved = scaled ? canvas.Save() : canvas.SaveCount;
        try
        {
            if (scaled) canvas.Scale(scale, scale, rect.MidX, rect.MidY);

            DrawEffects(canvas, rect, style, state, imageDeviceBounds, elapsed, !scene.PaintMotionEnabled, box.Node.CompletedMotionElapsed);
            if (box.Node.Particles is not null) DrawParticles(canvas, box, scene, rect, style);
            if (box.Node.Drawing is Action<SkiaDrawingContext> or Func<ChartDrawing>)
                DrawCustom(canvas, rect, box.Node, scene, style, box.Node.Drawing);
            var content = box.ContentBounds;
            var labelBounds = SKRect.Create(content.X, content.Y, content.Width, content.Height);
            DrawControl(canvas, rect, box.Node, scene, elapsed, ref labelBounds);
            if (labelBounds.Width > 0 && labelBounds.Height > 0)
            {
                if (box.Node.Rich?.Arranged is { } rich) DrawRichLabel(canvas, box, labelBounds, style, scene.Palette, rich);
                else DrawLabel(canvas, box, labelBounds, style);
            }
            if (!deferFocus && scene.VisibleFocus == box.Node)
                DrawFocus(canvas, rect, style, scene.Palette);
            return scaled ? scale : 1;
        }
        finally
        {
            if (scaled) canvas.RestoreToCount(saved);
        }
    }

    private void DrawCustom(SKCanvas canvas, SKRect rect, RenderNode node, RenderScene scene, ElementStyle style,
        Delegate drawing)
    {
        int saved = canvas.Save();
        try
        {
            ClipOutline(canvas, rect, style.Corners);
            canvas.Translate(rect.Left, rect.Top);
            var context = new SkiaDrawingContext(canvas, rect.Width, rect.Height,
                scene.Hovered == node, scene.Pressed == node, scene.Focused == node)
            {
                Interaction = scene.GetVisualState(node),
                ElapsedSeconds = node.ElapsedSeconds,
                Progress = node.Progress,
                Owner = this,
                Palette = scene.Palette,
                Foreground = style.Foreground
            };
            if (drawing.Target is ChartDrawing chart) DrawChart(context, chart);
            else ((Action<SkiaDrawingContext>)drawing)(context);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    private static SKColor GetBackground(ElementStyle style, ElementVisualState state)
    {
        var from = style.Background;
        var to = style.HoverBackground ?? from;
        float hover = Math.Clamp(state.Hover, 0, 1);
        float press = Math.Clamp(state.Press, 0, 1);
        float red = Blend(from.Red, to.Red, hover);
        float green = Blend(from.Green, to.Green, hover);
        float blue = Blend(from.Blue, to.Blue, hover);
        float alpha = Blend(from.Alpha, to.Alpha, hover);
        if (style.PressedBackground is { } pressed)
            return new SKColor((byte)Blend(red, pressed.Red, press), (byte)Blend(green, pressed.Green, press),
                (byte)Blend(blue, pressed.Blue, press), (byte)Blend(alpha, pressed.Alpha, press));

        float brightness = 1 - .15f * press;
        return new SKColor(
            (byte)(red * brightness), (byte)(green * brightness), (byte)(blue * brightness), (byte)alpha);
    }

    private static float Blend(float from, float to, float progress) => from + (to - from) * progress;

    private static SKColor ToSkia(UiColor color) => new(color.Red, color.Green, color.Blue, color.Alpha);

    public void Dispose()
    {
        _retained?.Dispose();
        _rowPixels?.Clear();
        _chartLabels.Clear();
        DisposeTextResources();
        DisposeImages();
        DisposeEffects();
        ReleaseParticles();
        _paint.Dispose();
        _opacityPaint.Dispose();
        _groupPaint?.Dispose();
        ReleaseAlphaMasks();
        _groupPaths?.Clear();
        _groupFilters?.Clear();
        _nearClip?.Dispose();
        _shapePaths.Clear();
        _curves.Clear();
        _fixedPaths?.Clear();
        _svgPaths.Clear();
        _shapePaint?.Dispose();
        _labelFont?.Dispose();
    }
}
