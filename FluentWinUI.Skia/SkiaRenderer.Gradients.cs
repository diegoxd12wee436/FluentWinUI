using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private readonly LruCache<(GradientKind Kind, GradientStops Stops), SKShader> _gradientShaders =
        new(MaximumEntriesPerEffect, static shader => shader.Dispose());

    private void DrawGradientFill(SKCanvas canvas, SKRect rect, ElementCornerRadii corners, ElementGradient fill, TimeSpan elapsed, bool reducedMotion, TimeSpan completed)
    {
        if (canvas.QuickReject(rect))
            return;

        var key = (fill.Kind, fill.Stops);
        if (!_gradientShaders.TryGetValue(key, out var shader))
        {
            shader = CreateGradientShader(fill.Kind, fill.Stops.Values);
            if (shader is null)
                return;
            _gradientShaders.Add(key, shader);
        }

        int saved = canvas.Save();
        try
        {
            ClipOutline(canvas, rect, corners);

            float angle = fill.AngleAt(elapsed, reducedMotion, completed);
            canvas.Translate(rect.Left + rect.Width * fill.CenterX, rect.Top + rect.Height * fill.CenterY);
            switch (fill.Kind)
            {
                case GradientKind.Linear:
                    canvas.Scale(rect.Width, rect.Height);
                    var (sin, cos) = MathF.SinCos(angle * (MathF.PI / 180));
                    canvas.RotateDegrees(angle);
                    canvas.Scale(MathF.Abs(sin) + MathF.Abs(cos), 1);
                    break;
                case GradientKind.Radial:
                    float size = (float)Math.Min(float.MaxValue, Math.Min(rect.Width, rect.Height) * (double)fill.Radius);
                    canvas.Scale(size, size);
                    break;
                case GradientKind.Conic:
                    canvas.RotateDegrees(angle);
                    break;
            }
            _effectPaint.Color = SKColors.White;
            _effectPaint.Shader = shader;
            canvas.DrawPaint(_effectPaint);
        }
        finally
        {
            _effectPaint.Shader = null;
            canvas.RestoreToCount(saved);
        }
    }

    private static SKShader? CreateGradientShader(GradientKind kind, ReadOnlySpan<GradientStop> stops)
    {
        var (colors, offsets) = GetGradientStops(stops);
        return kind switch
        {
            GradientKind.Linear => SKShader.CreateLinearGradient(new(-.5f, 0), new(.5f, 0),
                colors, offsets, SKShaderTileMode.Clamp),
            GradientKind.Radial => SKShader.CreateRadialGradient(default, 1, colors, offsets, SKShaderTileMode.Clamp),
            GradientKind.Conic => SKShader.CreateSweepGradient(default, colors, offsets),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static (SKColor[] Colors, float[] Offsets) GetGradientStops(ReadOnlySpan<GradientStop> stops)
    {
        var colors = new SKColor[stops.Length];
        var offsets = new float[stops.Length];
        for (int i = 0; i < stops.Length; i++)
        {
            colors[i] = ToSkia(stops[i].Color);
            offsets[i] = stops[i].Offset;
        }
        return (colors, offsets);
    }
}
