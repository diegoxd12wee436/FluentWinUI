using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private const int MaximumEntriesPerEffect = 32;
    private readonly Dictionary<float, SKImageFilter> _backdropFilters = [];
    private readonly Dictionary<float, SKMaskFilter> _shadowFilters = [];
    private readonly Dictionary<LinearGradient, SKShader> _gradients = [];
    private readonly SKPaint _effectPaint = new() { IsAntialias = true };
    private readonly SKPaint _replaceBackdrop = new() { BlendMode = SKBlendMode.Src };
    private readonly SKRoundRect _roundedClip = new();

    private void DrawEffects(SKCanvas canvas, SKRect rect, ElementStyle style, ElementVisualState state,
        SKRect imageDeviceBounds, TimeSpan elapsed, bool reducedMotion, TimeSpan completed)
    {
        var corners = style.Corners;
        DrawOuterShadows(canvas, rect, style, state);
        DrawBackdrop(canvas, rect, style);

        if (style.HasGradient)
        {
            if (style.GradientFill is { } fill)
                DrawGradientFill(canvas, rect, corners, fill, elapsed, reducedMotion, completed);
            else if (style.Gradient is { } gradient)
                DrawGradient(canvas, rect, corners, gradient);
            if (style.HoverBackground is { } hover)
            {
                float strength = Math.Clamp(state.Hover, 0, 1);
                DrawFill(canvas, rect, corners, ToSkia(hover).WithAlpha((byte)(hover.Alpha * strength)));
            }
            var pressed = style.PressedBackground is { } color ? ToSkia(color) : new SKColor(0, 0, 0, 38);
            DrawFill(canvas, rect, corners, pressed.WithAlpha((byte)(pressed.Alpha * Math.Clamp(state.Press, 0, 1))));
        }
        else
        {
            DrawFill(canvas, rect, corners, GetBackground(style, state));
        }

        DrawImage(canvas, rect, imageDeviceBounds, style, state.Press);
        DrawInsetShadows(canvas, rect, style);
        if (!style.Border.IsVisible) return;
        if (style.Border.Gradient is { Kind: GradientKind.Conic } fillBorder)
            DrawConicBorder(canvas, rect, corners, style.Border.Width, fillBorder, elapsed, reducedMotion, completed);
        else
            DrawBorder(canvas, rect, corners, style.Border);
    }

    private void DrawConicBorder(SKCanvas canvas, SKRect rect, ElementCornerRadii corners,
        float width, ElementGradient gradient, TimeSpan elapsed, bool reducedMotion, TimeSpan completed)
    {
        int saved = canvas.Save();
        try
        {
            var inner = rect;
            inner.Inflate(-width, -width);
            if (inner.Width > 0 && inner.Height > 0)
            {
                var radii = InsetCorners(rect, corners, width);
                canvas.ClipRoundRect(SetRoundRect(inner, radii), SKClipOperation.Difference, antialias: true);
            }
            // Reuse the fill shader and rotate the canvas, never the cache key.
            DrawGradientFill(canvas, rect, corners, gradient, elapsed, reducedMotion, completed);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    public void DrawPageBackdrop(SKCanvas canvas, float width, float height, BackdropMaterial material)
    {
        _rootCanvas = canvas.SaveCount == 1;
        if (!material.HasBlur) _pageBackdrop.Dispose();
        DrawBackdrop(canvas, SKRect.Create(0, 0, width, height), new ElementStyle { Backdrop = material }, page: true);
    }

    private void DrawBackdrop(SKCanvas canvas, SKRect rect, ElementStyle style, bool page = false)
    {
        var material = style.Backdrop;
        if (material.HasBlur && !canvas.QuickReject(rect))
        {
            var filter = GetOrCreate(_backdropFilters, material.BlurAmount,
                static amount => SKImageFilter.CreateBlur(amount, amount, SKShaderTileMode.Clamp));
            if (filter is not null && !TryDrawCachedBlur(canvas, rect, style.Corners, material.BlurAmount, filter, page))
                DrawBlur(canvas, rect, style.Corners, filter);
        }

        DrawFill(canvas, rect, style.Corners, ToSkia(material.Tint));
    }

    private void DrawBlur(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, SKImageFilter filter)
    {
        int saved = canvas.Save();
        try
        {
            ClipOutline(canvas, rect, corners);
            // Replace the sampled backdrop so translucent pixels are not blended over themselves.
            var layer = new SKCanvasSaveLayerRec { Bounds = rect, Backdrop = filter, Paint = _replaceBackdrop };
            canvas.SaveLayer(layer);
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }

    private void DrawGradient(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, LinearGradient gradient)
    {
        // Match multipoint gradients: a completely clipped fill needs no shader.
        if (canvas.QuickReject(rect))
            return;
        var shader = GetOrCreate(_gradients, gradient, CreateGradient);
        if (shader is null)
            return;

        canvas.Save();
        if (!corners.IsUniform)
            ClipOutline(canvas, rect, corners);
        canvas.Translate(rect.Left, rect.Top);
        canvas.Scale(rect.Width, rect.Height);
        _effectPaint.Color = SKColors.White;
        _effectPaint.Shader = shader;
        var unit = SKRect.Create(0, 0, 1, 1);
        if (corners.IsUniform)
            canvas.DrawRoundRect(unit, corners.TopLeft / rect.Width, corners.TopLeft / rect.Height, _effectPaint);
        else
            canvas.DrawPaint(_effectPaint);
        _effectPaint.Shader = null;
        canvas.Restore();
    }

    private static SKShader? CreateGradient(LinearGradient gradient)
    {
        float angle = gradient.Angle * (MathF.PI / 180);
        float x = MathF.Cos(angle);
        float y = MathF.Sin(angle);
        float extent = (MathF.Abs(x) + MathF.Abs(y)) / 2;
        return SKShader.CreateLinearGradient(new(.5f - x * extent, .5f - y * extent),
            new(.5f + x * extent, .5f + y * extent), [ToSkia(gradient.Start), ToSkia(gradient.End)],
            SKShaderTileMode.Clamp);
    }

    private void DrawFill(SKCanvas canvas, SKRect rect, float radius, SKColor color) =>
        DrawFill(canvas, rect, new ElementCornerRadii(radius), color);

    private void DrawFill(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, SKColor color)
    {
        if (color.Alpha == 0)
            return;

        _paint.Color = color;
        DrawOutline(canvas, rect, corners, _paint);
    }

    private static TValue? GetOrCreate<TKey, TValue>(Dictionary<TKey, TValue> cache, TKey key, Func<TKey, TValue?> create)
        where TKey : notnull where TValue : class, IDisposable
    {
        if (cache.TryGetValue(key, out var value))
            return value;

        value = create(key);
        if (value is not null)
        {
            if (cache.Count >= MaximumEntriesPerEffect)
                ClearEffects(cache);

            cache.Add(key, value);
        }

        return value;
    }

    private static void ClearEffects<TKey, TValue>(Dictionary<TKey, TValue> cache)
        where TKey : notnull where TValue : IDisposable
    {
        foreach (var entry in cache.Values)
            entry.Dispose();

        cache.Clear();
    }

    private void DisposeEffects()
    {
        _effectPaint.Dispose();
        _replaceBackdrop.Dispose();
        _backdropPixels.Dispose();
        _pageBackdrop.Dispose();
        foreach (var slot in _backdrops)
            slot.Dispose();
        _roundedClip.Dispose();
        ClearEffects(_backdropFilters);
        ClearEffects(_shadowFilters);
        _shadowImages.Clear();
        _shadowPaint.Dispose();
        _shadowCutPaint.Dispose();
        ClearEffects(_gradients);
        _gradientShaders.Clear();
        _borderShaders.Clear();
        ClearEffects(_borderPatterns);
    }
}
