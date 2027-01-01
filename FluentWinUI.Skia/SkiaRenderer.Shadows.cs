using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private const long ShadowCacheBudget = 16L * 1024 * 1024;
    private readonly SKPaint _shadowPaint = new() { IsAntialias = true };
    private readonly SKPaint _shadowCutPaint = new()
    {
        IsAntialias = true,
        Color = SKColors.White,
        BlendMode = SKBlendMode.DstOut
    };
    private readonly LruCache<ShadowKey, BakedShadow> _shadowImages = new(MaximumEntriesPerEffect,
        static entry => entry.Image.Dispose(), maxWeight: ShadowCacheBudget, getWeight: static entry => entry.Bytes);

    public int CachedShadowImages => _shadowImages.Count;
    public long CachedShadowBytes => _shadowImages.Weight;

    private void DrawOuterShadows(SKCanvas canvas, SKRect rect, ElementStyle style, ElementVisualState state)
    {
        var shadow = style.Shadow;
        float hover = 0;
        if (style.HoverElevation > 0 && state.Hover > 0)
        {
            hover = Math.Clamp(state.Hover, 0, 1);
            // Reuse filter sigma values while the pointer transition is in flight.
            float blur = MathF.Round(shadow.BlurAmount + (style.HoverElevation * 3 - shadow.BlurAmount) * hover);
            shadow = shadow with
            {
                OffsetY = shadow.OffsetY + (style.HoverElevation * 2 - shadow.OffsetY) * hover,
                BlurAmount = blur
            };
        }

        DrawShadowLayer(canvas, rect, style.Corners, shadow, cache: hover is 0 or 1);
        foreach (ref readonly var layer in style.AdditionalShadows)
            if (!layer.IsInset)
                DrawShadowLayer(canvas, rect, style.Corners, layer, cache: true);
    }

    private void DrawInsetShadows(SKCanvas canvas, SKRect rect, ElementStyle style)
    {
        foreach (ref readonly var layer in style.AdditionalShadows)
            if (layer.IsInset)
                DrawShadowLayer(canvas, rect, style.Corners, layer, cache: true);
    }

    private void DrawShadowLayer(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, ElementShadow shadow, bool cache)
    {
        if (shadow.Color.Alpha == 0 || shadow is { IsInset: true, OffsetX: 0, OffsetY: 0, BlurAmount: 0 })
            return;

        if (canvas.QuickReject(ShadowBounds(rect, shadow)))
            return;

        if (cache && (shadow.IsInset || shadow.BlurAmount > 0) &&
            GetBakedShadow(rect, corners, shadow, canvas.TotalMatrix) is { } baked)
        {
            float x = shadow.IsInset ? 0 : shadow.OffsetX;
            float y = shadow.IsInset ? 0 : shadow.OffsetY;
            var target = SKRect.Create(x - baked.Padding, y - baked.Padding, baked.Width, baked.Height);
            target.Offset(rect.Left, rect.Top);
            canvas.DrawImage(baked.Image, target, ImageSampling);
            return;
        }

        if (!shadow.IsInset)
        {
            rect.Offset(shadow.OffsetX, shadow.OffsetY);
            DrawOuterShadowShape(canvas, rect, corners, shadow);
            return;
        }

        // Very large layers can exceed the cache budget. Isolate the cutout from the underlying fill.
        int saved = canvas.SaveLayer(rect, null);
        try
        {
            DrawInsetShadowShape(canvas, rect, corners, shadow);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    // Match the blur support used by the baked shadow, including the sampling border.
    private static SKRect ShadowBounds(SKRect rect, ElementShadow shadow)
    {
        // Retained damage uses the unresolved style. A palette token stores a transparent
        // placeholder here; only an explicitly transparent literal has no footprint.
        if (shadow.IsInset || (shadow.Token is null && shadow.Color.Alpha == 0)) return rect;
        rect.Offset(shadow.OffsetX, shadow.OffsetY);
        float support = (float)Math.Min(float.MaxValue, 3d * shadow.BlurAmount + 2);
        rect.Inflate(support, support);
        return rect;
    }

    private static SKRect PaintBounds(SKRect rect, ElementStyle style)
    {
        var bounds = style.Shadow == default ? rect : SKRect.Union(rect, ShadowBounds(rect, style.Shadow));
        foreach (ref readonly var shadow in style.AdditionalShadows)
            bounds = SKRect.Union(bounds, ShadowBounds(rect, shadow));
        return bounds;
    }

    private BakedShadow? GetBakedShadow(SKRect rect, ElementCornerRadii corners, ElementShadow shadow, SKMatrix matrix)
    {
        double scaleX = Math.Sqrt((double)matrix.ScaleX * matrix.ScaleX + (double)matrix.SkewY * matrix.SkewY);
        double scaleY = Math.Sqrt((double)matrix.ScaleY * matrix.ScaleY + (double)matrix.SkewX * matrix.SkewX);
        float scale = (float)Math.Max(.125, Math.Round(Math.Max(scaleX, scaleY) * 8) / 8);
        // The resolved color, not its theme token, determines the pixels. Outer offsets
        // position the finished stamp; inset offsets really change the cutout inside it.
        var stamp = shadow.IsInset ? shadow with { Token = null }
            : shadow with { OffsetX = 0, OffsetY = 0, Token = null };
        var key = new ShadowKey(rect.Width, rect.Height, corners, scale, stamp);
        if (_shadowImages.TryGetValue(key, out var baked))
            return baked;

        // Reserve the Gaussian support and a two-pixel transparent border for sampling the image.
        double padding = (shadow.IsInset ? 0d : 3d * shadow.BlurAmount) + 2 / (double)scale;
        double width = Math.Ceiling((rect.Width + 2 * padding) * scale);
        double height = Math.Ceiling((rect.Height + 2 * padding) * scale);
        if (!(width is > 0 and <= MaximumTargetPixels && height is > 0 and <= MaximumTargetPixels) ||
            width * height * 4 > ShadowCacheBudget)
            return null;

        using var surface = SKSurface.Create(new SKImageInfo((int)width, (int)height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (surface is null)
            return null;

        var source = surface.Canvas;
        source.Clear(SKColors.Transparent);
        source.Scale(scale);
        float pad = (float)padding;
        var shape = SKRect.Create(pad, pad, rect.Width, rect.Height);
        if (shadow.IsInset)
            DrawInsetShadowShape(source, shape, corners, shadow);
        else
            DrawOuterShadowShape(source, shape, corners, shadow);

        baked = new BakedShadow(surface.Snapshot(), pad, (float)(width / scale), (float)(height / scale),
            (long)width * (long)height * 4);
        _shadowImages.Add(key, baked);
        return baked;
    }

    private void DrawOuterShadowShape(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, ElementShadow shadow)
    {
        _shadowPaint.Color = ToSkia(shadow.Color);
        _shadowPaint.MaskFilter = GetShadowFilter(shadow.BlurAmount);
        DrawOutline(canvas, rect, corners, _shadowPaint);
        _shadowPaint.MaskFilter = null;
    }

    private void DrawInsetShadowShape(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, ElementShadow shadow)
    {
        _shadowPaint.Color = ToSkia(shadow.Color);
        DrawOutline(canvas, rect, corners, _shadowPaint);

        rect.Offset(shadow.OffsetX, shadow.OffsetY);
        _shadowCutPaint.MaskFilter = GetShadowFilter(shadow.BlurAmount);
        DrawOutline(canvas, rect, corners, _shadowCutPaint);
        _shadowCutPaint.MaskFilter = null;
    }

    private SKMaskFilter? GetShadowFilter(float sigma) => sigma > 0
        ? GetOrCreate(_shadowFilters, sigma, static amount => SKMaskFilter.CreateBlur(SKBlurStyle.Normal, amount))
        : null;

    private readonly record struct ShadowKey(float Width, float Height, ElementCornerRadii Corners, float Scale,
        ElementShadow Shadow);
    private readonly record struct BakedShadow(SKImage Image, float Padding, float Width, float Height, long Bytes);
}
