using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly Dictionary<(BorderLineStyle LineStyle, float Width), SKPathEffect> _borderPatterns = [];
    private readonly LruCache<(float Width, float Height, float Angle, GradientStops Stops), SKShader> _borderShaders =
        new(MaximumEntriesPerEffect, static shader => shader.Dispose());

    private void ClipOutline(SKCanvas canvas, SKRect rect, ElementCornerRadii corners)
    {
        if (corners.IsSquare)
            canvas.ClipRect(rect);
        else
            canvas.ClipRoundRect(SetRoundRect(rect, corners), SKClipOperation.Intersect, antialias: true);
    }

    private void DrawOutline(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, SKPaint paint)
    {
        if (corners.IsUniform)
            canvas.DrawRoundRect(rect, corners.TopLeft, corners.TopLeft, paint);
        else
            canvas.DrawRoundRect(SetRoundRect(rect, corners), paint);
    }

    private SKRoundRect SetRoundRect(SKRect rect, ElementCornerRadii corners)
    {
        if (corners.IsUniform)
            _roundedClip.SetRect(rect, corners.TopLeft, corners.TopLeft);
        else
            _roundedClip.SetRectRadii(rect, stackalloc SKPoint[]
            {
                new(corners.TopLeft, corners.TopLeft),
                new(corners.TopRight, corners.TopRight),
                new(corners.BottomRight, corners.BottomRight),
                new(corners.BottomLeft, corners.BottomLeft)
            });
        return _roundedClip;
    }

    private void DrawBorder(SKCanvas canvas, SKRect rect, float radius, ElementBorder border) =>
        DrawBorder(canvas, rect, new ElementCornerRadii(radius), border);

    private void DrawBorder(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, ElementBorder border)
    {
        float width = Math.Min(border.Width, Math.Min(rect.Width, rect.Height) / 2);
        if (width <= 0 || canvas.QuickReject(rect))
            return;

        bool gradient = border.Gradient is not null;
        SKShader? shader = null;
        int saved = 0;
        if (border.Gradient is { } fill)
        {
            shader = GetBorderShader(rect.Width, rect.Height, fill);
            if (shader is null)
                return;
            saved = canvas.Save();
            canvas.Translate(rect.Left, rect.Top);
            rect = SKRect.Create(rect.Width, rect.Height);
        }

        float inset = width / 2;
        corners = InsetCorners(rect, corners, inset);
        rect.Inflate(-inset, -inset);
        var lineStyle = border.LineStyle;
        if (lineStyle != BorderLineStyle.Solid)
        {
            _effectPaint.PathEffect = GetOrCreate(_borderPatterns, (lineStyle, width), CreateBorderPattern);
            _effectPaint.StrokeCap = lineStyle == BorderLineStyle.Dotted ? SKStrokeCap.Round : SKStrokeCap.Butt;
        }

        _effectPaint.Color = gradient ? SKColors.White : ToSkia(border.Color);
        _effectPaint.Style = SKPaintStyle.Stroke;
        _effectPaint.StrokeWidth = width;
        if (gradient)
            _effectPaint.Shader = shader;
        try
        {
            DrawOutline(canvas, rect, corners, _effectPaint);
        }
        finally
        {
            _effectPaint.Style = SKPaintStyle.Fill;
            if (lineStyle != BorderLineStyle.Solid)
            {
                _effectPaint.PathEffect = null;
                _effectPaint.StrokeCap = SKStrokeCap.Butt;
            }
            if (gradient)
            {
                _effectPaint.Shader = null;
                canvas.RestoreToCount(saved);
            }
        }
    }

    private static SKPathEffect? CreateBorderPattern((BorderLineStyle LineStyle, float Width) key)
    {
        var (lineStyle, width) = key;
        return lineStyle == BorderLineStyle.Dotted
            ? SKPathEffect.CreateDash([width * .01f, width * 2.2f], 0)
            : SKPathEffect.CreateDash([width * 3, width * 2], 0);
    }

    private static ElementCornerRadii InsetCorners(SKRect rect, ElementCornerRadii corners, float inset)
    {
        if (corners.IsUniform)
            return new(Math.Max(0, corners.TopLeft - inset));

        // Fit the outer contour first so the inset remains parallel even with oversized corner radii.
        double horizontal = Math.Max((double)corners.TopLeft + corners.TopRight,
            (double)corners.BottomLeft + corners.BottomRight);
        double vertical = Math.Max((double)corners.TopLeft + corners.BottomLeft,
            (double)corners.TopRight + corners.BottomRight);
        float scale = (float)Math.Min(1, Math.Min(rect.Width / horizontal, rect.Height / vertical));
        return new(
            Math.Max(0, corners.TopLeft * scale - inset),
            Math.Max(0, corners.TopRight * scale - inset),
            Math.Max(0, corners.BottomRight * scale - inset),
            Math.Max(0, corners.BottomLeft * scale - inset));
    }

    private SKShader? GetBorderShader(float width, float height, ElementGradient fill)
    {
        float angle = fill.AngleAt(default);
        var key = (width, height, angle, fill.Stops);
        if (_borderShaders.TryGetValue(key, out var shader))
            return shader;

        // Convert the normalized gradient's projection to DIPs while keeping the stroke width in DIPs.
        var (sin, cos) = MathF.SinCos(angle * (MathF.PI / 180));
        double x = cos / (double)width;
        double y = sin / (double)height;
        double extent = (MathF.Abs(cos) + MathF.Abs(sin)) / (2 * (x * x + y * y));
        var center = new SKPoint(width / 2, height / 2);
        var delta = new SKPoint((float)(x * extent), (float)(y * extent));
        var (colors, offsets) = GetGradientStops(fill.Stops.Values);
        shader = SKShader.CreateLinearGradient(center - delta, center + delta, colors, offsets, SKShaderTileMode.Clamp);
        if (shader is not null)
            _borderShaders.Add(key, shader);
        return shader;
    }
}
