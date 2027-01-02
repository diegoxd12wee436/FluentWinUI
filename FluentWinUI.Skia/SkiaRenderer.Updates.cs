using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private SKSurface? _retained;
    private SKImageInfo _retainedInfo;
    private RenderScene? _retainedScene;
    private long _retainedVersion;
    private long _retainedEnabledVersion;
    private SKColor _retainedClear;
    private FluentPalette? _retainedPalette;
    private SKMatrix _retainedMatrix;

    private GRContext? _retainedContext;
    private SKCanvas? _preservedTarget;
    private RenderNode? _retainedFocus, _retainedVisualFocus;
    private readonly List<PaintSample> _samples = [];
    private Dictionary<int, long>? _layerVersions;
    private readonly List<int> _rounded = [];
    private SKRect _previousPaint;

    private readonly record struct PaintSample(int Index, TimeSpan Elapsed, ElementTransform Transform, float Opacity);

    /// <summary>Release the retained frame before detaching a graphics context.</summary>
    public void ReleaseRetainedFrame()
    {
        _retained?.Dispose();
        _retained = null;
        _retainedContext = null;
        _preservedTarget = null;
        _retainedFocus = _retainedVisualFocus = null;
        _retainedScene = null;
    }

    /// <summary>Replays accumulated layout damage and moving paint. Pass default for paint-only changes.
    /// The target need not preserve its pixels.</summary>
    public bool TryDrawUpdated(SKCanvas target, RenderScene scene, UiRect damage, SKColor clear,
        out int paintedBoxes) => TryDrawUpdated(target, scene, damage, clear, out paintedBoxes, null, false);

    /// <summary>Use a matching context for a full RGBA swapchain. Set preserveRaster only when the
    /// same raster canvas still contains the entire previous frame and is owned by this renderer.</summary>
    public bool TryDrawUpdated(SKCanvas target, RenderScene scene, UiRect damage, SKColor clear,
        out int paintedBoxes, GRContext? context, bool preserveRaster)
    {
        paintedBoxes = 0;
        var matrix = target.TotalMatrix;
        if (!(context is null ? scene.CanRedrawRegion : scene.CanRedrawGpuRegion) ||
            matrix.ScaleX <= 0 || matrix.ScaleY <= 0 ||
            matrix.SkewX != 0 || matrix.SkewY != 0 || matrix.Persp0 != 0 || matrix.Persp1 != 0 ||
            matrix.Persp2 != 1 || !target.IsClipRect)
        {
            ReleaseRetainedFrame();
            return false;
        }

        SKImageInfo info;
        if (context is null)
        {
            if (target.SaveCount != 1 || target.Surface is not { } surface || !surface.PeekPixels(_backdropPixels))
                return false;
            info = _backdropPixels.Info;
        }
        else
        {
            var bounds = target.DeviceClipBounds;
            if (context.IsAbandoned || bounds.Left != 0 || bounds.Top != 0 || bounds.IsEmpty)
                return false;
            info = new(bounds.Width, bounds.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        }
        if (info.AlphaType != SKAlphaType.Premul || info.ColorSpace is not null ||
            info.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            (long)info.Width * info.Height > 4096 * 2160)
            return false;

        if (preserveRaster)
        {
            if (context != null || target.DeviceClipBounds != new SKRectI(0, 0, info.Width, info.Height))
                return false;
            if (_preservedTarget != target)
            {
                ReleaseRetainedFrame();
                _preservedTarget = target;
            }
        }
        else if (_retained is null || _retainedInfo != info || context != _retainedContext)
        {
            ReleaseRetainedFrame();
            _retainedInfo = info;
            _retainedContext = context;
            _retained = context is null ? SKSurface.Create(info) : SKSurface.Create(context, true, info);
            if (_retained is null)
                return false;
        }
        bool focusChanged = _retainedFocus != scene.Focused || _retainedVisualFocus != scene.VisibleFocus;
        bool reset = _retainedScene != scene || _retainedVersion != scene.LayoutVersion ||
            _retainedEnabledVersion != scene.EnabledVersion ||
            (focusChanged && !scene.CanRedrawFocus) ||
            _retainedClear != clear || _retainedPalette != scene.Palette || _retainedMatrix != matrix;
        _retainedScene = null;
        var canvas = preserveRaster ? target : _retained!.Canvas;
        canvas.SetMatrix(matrix);
        long version = scene.LayoutVersion;
        scene.BeginPaintMotionFrame();
        int saved = canvas.Save();
        try
        {
            // Do not replay cached indices after a callback rebuilt the scene.
            // A false return leaves the retained frame invalid and uses full drawing.
            if (scene.LayoutVersion != version || !(context is null ? scene.CanRedrawRegion : scene.CanRedrawGpuRegion))
                return false;
            focusChanged = _retainedFocus != scene.Focused || _retainedVisualFocus != scene.VisibleFocus;
            reset |= focusChanged && !scene.CanRedrawFocus;
            if (reset) _layerVersions?.Clear();
            if (SamplePaint(canvas, scene, version) is not { } current) return false;
            if (reset)
            {
                _rounded.Clear();
                var boxes = scene.Boxes;
                for (int i = 0; i < boxes.Length; i++)
                    if (boxes[i].Node.Style.Radius != 0 || boxes[i].Node.Style.CornerRadii is not null ||
                        boxes[i].Node.Style.Border.IsVisible || boxes[i].LayerOpacity != 1)
                        _rounded.Add(i);
                canvas.Clear(clear);
            }
            else
            {
                // Union in device pixels. The old footprint also covers the last
                // frame of a transition, including a leaf that became transparent.
                var area = Union(current, _previousPaint);
                // Include both static borders, even when the focus jumps or leaves the scene.
                if (focusChanged)
                {
                    foreach (ref readonly var box in scene.Boxes)
                    {
                        if (box.Node != _retainedFocus && box.Node != scene.Focused &&
                            box.Node != _retainedVisualFocus && box.Node != scene.VisibleFocus) continue;
                        var b = box.Bounds;
                        area = Union(area, matrix.MapRect(SKRect.Create(b.X, b.Y, b.Width, b.Height)));
                    }
                }
                if (damage.Width > 0 && damage.Height > 0)
                    area = Union(area, matrix.MapRect(SKRect.Create(damage.X, damage.Y, damage.Width, damage.Height)));
                canvas.ResetMatrix();
                if (!area.IsEmpty) area.Inflate(1, 1);
                if (!area.IsEmpty && _rounded.Count > 0)
                    area = IncludeRoundedEdges(scene, matrix, area, canvas.DeviceClipBounds);
                canvas.ClipRect(new SKRect(MathF.Floor(area.Left), MathF.Floor(area.Top),
                    MathF.Ceiling(area.Right), MathF.Ceiling(area.Bottom)));
                canvas.SetMatrix(matrix);
                canvas.DrawColor(clear, SKBlendMode.Src);
            }
            if (!canvas.IsClipEmpty)
            {
                int painted = Replay(canvas, scene, reset, version);
                if (painted < 0) return false;
                paintedBoxes = painted;
            }
            _previousPaint = current;
        }
        finally
        {
            _pendingFocus = null;
            canvas.RestoreToCount(saved);
            scene.EndPaintMotionFrame();
            if (scene.LayoutVersion != version) scene.RequestPaintRestart();
        }
        _retainedScene = scene;
        _retainedFocus = scene.Focused;
        _retainedVisualFocus = scene.VisibleFocus;
        _retainedVersion = scene.LayoutVersion;
        _retainedEnabledVersion = scene.EnabledVersion;
        _retainedClear = clear;
        _retainedPalette = scene.Palette;
        _retainedMatrix = matrix;
        if (!_particleHostFrame) TrimBackdropSlots(0, trimPage: false);
        if (preserveRaster) return true;
        int count = target.Save();
        try
        {
            target.ResetMatrix();
            _retained!.Draw(target, 0, 0, new SKSamplingOptions(), _replaceBackdrop);
        }
        finally
        {
            target.RestoreToCount(count);
        }
        return true;
    }

    private static SKRect Union(SKRect a, SKRect b) => a.IsEmpty ? b : b.IsEmpty ? a : SKRect.Union(a, b);

    // Skia can rasterize clipped outlines differently at antialiased
    // edges. Include the full outline and a device-pixel guard; newly
    // included outlines can intersect other shapes earlier in paint order.
    // Baked *shadow extents* need replay, not expansion: expanding them
    // transitively would repaint an entire gallery of neighbouring shadows.
    private SKRect IncludeRoundedEdges(RenderScene scene, SKMatrix matrix, SKRect area, SKRectI full)
    {
        for (int pass = 0; pass < 8; pass++)
        {
            var before = area;
            foreach (int index in _rounded)
            {
                var b = scene.Boxes[index].ProjectedBounds;
                var outline = matrix.MapRect(SKRect.Create(b.X, b.Y, b.Width, b.Height));
                outline.Inflate(2, 2);
                if (outline.IntersectsWith(area)) area = Union(area, outline);
            }
            if (area == before) return area;
        }
        return new(full.Left, full.Top, full.Right, full.Bottom);
    }

    private SKRect? SamplePaint(SKCanvas canvas, RenderScene scene, long version)
    {
        _samples.Clear();
        SKRect area = default;
        if (!scene.HasDynamicPaint)
            return area;
        var boxes = scene.Boxes;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (scene.LayoutVersion != version) return null;
            var box = boxes[i];
            var node = box.Node;
            if (box.IsHidden || !node.IsPlaneVisible || box.EffectiveOpacity <= 0)
                continue;
            bool changed = false;
            if (node.Drawing?.Target is IVersionedDrawing drawing)
            {
                _layerVersions ??= [];
                changed = !_layerVersions.TryGetValue(i, out long previousVersion) || previousVersion != drawing.Revision;
                if (changed) _layerVersions[i] = drawing.Revision;
            }
            if (!changed && !scene.NeedsPaintSample(node))
                continue;
            var elapsed = scene.GetPaintMotionElapsed(box);
            if (scene.LayoutVersion != version) return null;
            float opacity = box.LayerOpacity * node.ResolvePaintOpacity(elapsed, !scene.PaintMotionEnabled);
            if (scene.LayoutVersion != version) return null;
            var b = box.Bounds;
            bool visible = opacity > 0 && b.Width > 0 && b.Height > 0 && (node.HasProjection || box.ClipBounds is not ({ Width: <= 0 } or { Height: <= 0 }));
            var transform = visible ? node.ResolvePaintTransform(elapsed, !scene.PaintMotionEnabled) : ElementTransform.Identity;
            if (scene.LayoutVersion != version) return null;
            _samples.Add(new(i, elapsed, transform, opacity));
            if (!visible) continue;
            // Use exactly the same matrix order as DrawClippedBox and DrawBox.
            int saved = canvas.Save();
            ApplyClipAndTransform(canvas, box, transform);
            var rect = SKRect.Create(b.X, b.Y, b.Width, b.Height);
            var paintBounds = PaintBounds(rect, node.Style);
            float scale = node.Style.InteractionScale(box.IsEnabled ? scene.GetVisualState(node) : default);
            if (node.Style.HoverScale != 1 || node.Style.PressedScale != 1)
                area = Union(area, canvas.TotalMatrix.MapRect(paintBounds));
            if (float.IsFinite(scale) && scale > 0 && scale != 1)
                canvas.Scale(scale, scale, rect.MidX, rect.MidY);
            var footprint = canvas.TotalMatrix.MapRect(paintBounds);
            canvas.RestoreToCount(saved);
            area = Union(area, footprint);
        }
        return area;
    }

    private int Replay(SKCanvas canvas, RenderScene scene, bool all, long version)
    {
        var clip = canvas.LocalClipBounds;
        var deviceClip = canvas.DeviceClipBounds;
        var matrix = canvas.TotalMatrix;
        var boxes = scene.Boxes;
        int painted = 0, next = 0;
        bool shadows = !scene.CanRedrawGpuRegion;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (scene.LayoutVersion != version) return -1;
            var box = boxes[i];
            bool sampled = next < _samples.Count && _samples[next].Index == i;
            var sample = sampled ? _samples[next++] : default;
            var b = box.Bounds;
            if (!all && !sampled && (b.Right <= clip.Left || b.X >= clip.Right || b.Bottom <= clip.Top || b.Y >= clip.Bottom))
            {
                // A neighbouring card can cast a shadow into the cleared region.
                if (!shadows || !PaintBounds(SKRect.Create(b.X, b.Y, b.Width, b.Height), box.Node.Style).IntersectsWith(clip))
                {
                    if (box.ClipsDescendants && _samples.Count == 0)
                        i = box.LastDescendantIndex;
                    CompleteFocus(canvas, scene, i);
                    continue;
                }
            }
            float opacity = sampled ? sample.Opacity : box.LayerOpacity;
            if (box.IsHidden || !box.Node.IsPlaneVisible || opacity <= 0)
            {
                CompleteFocus(canvas, scene, i);
                continue;
            }
            bool keepOrigin = !all && opacity < 1;
            if (opacity < 1)
            {
                _opacityPaint.Color = SKColors.White.WithAlpha((byte)Math.Round(opacity * 255));
                // Clipping before SaveLayer shifts its origin. Fractionally scaled
                // images and antialiased shapes can round differently from an unclipped full draw.
                if (keepOrigin)
                {
                    canvas.Restore();
                    canvas.Save();
                }
                SaveOpacityLayer(canvas, scene, box, i, noScrollbars: true);
                if (keepOrigin) ApplyDamageClip();
            }
            DrawClippedBox(canvas, scene, box, sample.Elapsed, i, sampled ? sample.Transform : null);
            if (opacity < 1) canvas.Restore();
            if (keepOrigin) ApplyDamageClip();
            if (scene.LayoutVersion != version) return -1;
            CompleteFocus(canvas, scene, i);
            painted++;
        }
        return painted;

        void ApplyDamageClip()
        {
            canvas.ResetMatrix();
            canvas.ClipRect(deviceClip);
            canvas.SetMatrix(matrix);
        }
    }
}
