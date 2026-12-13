namespace FluentWinUI.Core;

internal sealed record PaintBindings(Func<double>? Rotation, Func<(double X, double Y)>? Translation,
    Func<double>? Scale, Func<double>? Opacity, Func<UiColor>? Background, Func<UiColor>? Foreground);

public sealed partial class RenderNode
{
    internal PaintBindings? Paint { get; init; }

    public bool HasPaintBackground => Paint?.Background is not null;
    public bool HasPaintForeground => Paint?.Foreground is not null;

    public float ResolvePaintOpacity()
    {
        double value = Paint?.Opacity?.Invoke() ?? 1;
        return double.IsNaN(value) ? 1 : (float)Math.Clamp(value, 0, 1);
    }

    public ElementStyle ResolvePaintStyle(FluentPalette palette)
    {
        var style = Style.ResolveColors(palette);
        if (Paint is not { } paint)
            return style;
        return style with
        {
            Background = paint.Background?.Invoke() ?? style.Background,
            Foreground = paint.Foreground?.Invoke() ?? style.Foreground
        };
    }

    public ElementTransform ResolvePaintTransform()
    {
        var transform = Transform;
        if (Paint is not { } paint)
            return transform;

        if (paint.Rotation?.Invoke() is double degrees && double.IsFinite(degrees))
            transform = transform with { Rotation = (float)(degrees % 360) };
        if (paint.Translation?.Invoke() is { } offset && IsCoordinate(offset.X) && IsCoordinate(offset.Y))
            transform = transform with { TranslationX = (float)offset.X, TranslationY = (float)offset.Y };
        if (paint.Scale?.Invoke() is double factor && factor <= float.MaxValue && (float)factor > 0)
            transform = transform with { ScaleX = (float)factor, ScaleY = (float)factor };
        return transform;

        static bool IsCoordinate(double value) => value >= float.MinValue && value <= float.MaxValue;
    }
}
