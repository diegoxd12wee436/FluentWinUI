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
        SKRect imageDeviceBounds, TimeSpan elapsed)
    {
        DrawShadow(canvas, rect, style, state);
        DrawBackdrop(canvas, rect, style);

        if (style.HasGradient)
        {
            if (style.GradientFill is { } fill)
                DrawGradientFill(canvas, rect, style.Radius, fill, elapsed);
            else if (style.Gradient is { } gradient)
                DrawGradient(canvas, rect, style.Radius, gradient);
            if (style.HoverBackground is { } hover)
            {
                float strength = Math.Clamp(state.Hover, 0, 1);
                DrawFill(canvas, rect, style.Radius, ToSkia(hover).WithAlpha((byte)(hover.Alpha * strength)));
            }
            var pressed = style.PressedBackground is { } color ? ToSkia(color) : new SKColor(0, 0, 0, 38);
            DrawFill(canvas, rect, style.Radius, pressed.WithAlpha((byte)(pressed.Alpha * Math.Clamp(state.Press, 0, 1))));
        }
        else
        {
            DrawFill(canvas, rect, style.Radius, GetBackground(style, state));
        }

        DrawImage(canvas, rect, imageDeviceBounds, style, state.Press);
        if (style.Border is { Width: > 0, Color.Alpha: > 0 } border)
            DrawBorder(canvas, rect, style.Radius, border);
    }

    public void DrawPageBackdrop(SKCanvas canvas, float width, float height, BackdropMaterial material) =>
        DrawBackdrop(canvas, SKRect.Create(0, 0, width, height), new ElementStyle { Backdrop = material });

    private void DrawBackdrop(SKCanvas canvas, SKRect rect, ElementStyle style)
    {
        var material = style.Backdrop;
        if (material.HasBlur && !canvas.QuickReject(rect))
        {
            var filter = GetOrCreate(_backdropFilters, material.BlurAmount,
                static amount => SKImageFilter.CreateBlur(amount, amount, SKShaderTileMode.Clamp));
            if (filter is not null)
            {
                canvas.Save();
                if (style.Radius > 0)
                {
                    _roundedClip.SetRect(rect, style.Radius, style.Radius);
                    canvas.ClipRoundRect(_roundedClip, SKClipOperation.Intersect, antialias: true);
                }
                else
                {
                    canvas.ClipRect(rect);
                }

                // Replace the sampled backdrop so translucent pixels are not blended over themselves.
                var layer = new SKCanvasSaveLayerRec { Bounds = rect, Backdrop = filter, Paint = _replaceBackdrop };
                canvas.SaveLayer(layer);
                canvas.Restore();
                canvas.Restore();
            }
        }

        DrawFill(canvas, rect, style.Radius, ToSkia(material.Tint));
    }

    private void DrawShadow(SKCanvas canvas, SKRect rect, ElementStyle style, ElementVisualState state)
    {
        var shadow = style.Shadow;
        if (style.HoverElevation > 0 && state.Hover > 0)
        {
            float amount = Math.Clamp(state.Hover, 0, 1);
            // Quantize sigma to avoid loading a different resource every animation frame.
            float blur = MathF.Round(shadow.BlurAmount + (style.HoverElevation * 3 - shadow.BlurAmount) * amount);
            shadow = shadow with { OffsetY = shadow.OffsetY + (style.HoverElevation * 2 - shadow.OffsetY) * amount,
                BlurAmount = blur };
        }
        if (shadow.Color.Alpha == 0)
            return;

        rect.Offset(shadow.OffsetX, shadow.OffsetY);
        _effectPaint.Color = ToSkia(shadow.Color);
        if (shadow.BlurAmount > 0)
        {
            _effectPaint.MaskFilter = GetOrCreate(_shadowFilters, shadow.BlurAmount,
                static amount => SKMaskFilter.CreateBlur(SKBlurStyle.Normal, amount));
        }

        canvas.DrawRoundRect(rect, style.Radius, style.Radius, _effectPaint);
        _effectPaint.MaskFilter = null;
    }

    private void DrawGradient(SKCanvas canvas, SKRect rect, float radius, LinearGradient gradient)
    {
        var shader = GetOrCreate(_gradients, gradient, CreateGradient);
        if (shader is null)
            return;

        canvas.Save();
        canvas.Translate(rect.Left, rect.Top);
        canvas.Scale(rect.Width, rect.Height);
        _effectPaint.Color = SKColors.White;
        _effectPaint.Shader = shader;
        canvas.DrawRoundRect(SKRect.Create(0, 0, 1, 1), radius / rect.Width, radius / rect.Height, _effectPaint);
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

    private void DrawBorder(SKCanvas canvas, SKRect rect, float radius, ElementBorder border)
    {
        float width = Math.Min(border.Width, Math.Min(rect.Width, rect.Height) / 2);
        rect.Inflate(-width / 2, -width / 2);
        _effectPaint.Color = ToSkia(border.Color);
        _effectPaint.Style = SKPaintStyle.Stroke;
        _effectPaint.StrokeWidth = width;
        canvas.DrawRoundRect(rect, Math.Max(0, radius - width / 2), Math.Max(0, radius - width / 2), _effectPaint);
        _effectPaint.Style = SKPaintStyle.Fill;
    }

    private void DrawFill(SKCanvas canvas, SKRect rect, float radius, SKColor color)
    {
        if (color.Alpha == 0)
            return;

        _paint.Color = color;
        canvas.DrawRoundRect(rect, radius, radius, _paint);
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
        _roundedClip.Dispose();
        ClearEffects(_backdropFilters);
        ClearEffects(_shadowFilters);
        ClearEffects(_gradients);
        _gradientShaders.Clear();
    }
}
