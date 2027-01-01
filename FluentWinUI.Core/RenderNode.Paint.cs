namespace FluentWinUI.Core;

internal sealed record PaintBindings(Func<double>? Rotation, Func<(double X, double Y)>? Translation,
    Func<double>? Scale, Func<double>? Opacity, Func<UiColor>? Background, Func<UiColor>? Foreground,
    Motion? RotationMotion, Motion? ScaleMotion, Motion? OpacityMotion, Motion? TranslateX, Motion? TranslateY)
{
    // Geometry-based disjointness is safe for color/opacity-only paint. A
    // translation, rotation or scale can move the pixels outside layout bounds.
    internal bool ChangesGeometry => Rotation is not null || Translation is not null || Scale is not null ||
        RotationMotion is not null || ScaleMotion is not null || TranslateX is not null || TranslateY is not null;

    internal bool HasMotion { get; } = RotationMotion is { IsAnimated: true } || ScaleMotion is { IsAnimated: true } ||
        OpacityMotion is { IsAnimated: true } || TranslateX is { IsAnimated: true } || TranslateY is { IsAnimated: true };
}

public sealed partial class RenderNode
{
    internal PaintBindings? Paint { get; init; }

    public bool HasPaintBackground => Paint?.Background is not null;
    public bool HasPaintForeground => Paint?.Foreground is not null;

    public float ResolvePaintOpacity() => ResolvePaintOpacity(default);

    public float ResolvePaintOpacity(TimeSpan elapsed)
    {
        double value = Paint?.OpacityMotion?.Sample(elapsed) ?? Paint?.Opacity?.Invoke() ?? 1;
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

    public ElementTransform ResolvePaintTransform() => ResolvePaintTransform(default);

    public ElementTransform ResolvePaintTransform(TimeSpan elapsed)
    {
        var transform = Transform;
        if (Paint is not { } paint)
            return transform;

        if ((paint.RotationMotion?.Sample(elapsed) ?? paint.Rotation?.Invoke()) is double degrees && double.IsFinite(degrees))
            transform = transform with { Rotation = (float)(degrees % 360) };
        if (paint.Translation?.Invoke() is { } offset && IsCoordinate(offset.X) && IsCoordinate(offset.Y))
            transform = transform with { TranslationX = (float)offset.X, TranslationY = (float)offset.Y };
        if (paint.TranslateX is { } mx) transform = transform with { TranslationX = (float)mx.Sample(elapsed) };
        if (paint.TranslateY is { } my) transform = transform with { TranslationY = (float)my.Sample(elapsed) };
        if ((paint.ScaleMotion?.Sample(elapsed) ?? paint.Scale?.Invoke()) is double factor && factor <= float.MaxValue && (float)factor > 0)
            transform = transform with { ScaleX = (float)factor, ScaleY = (float)factor };
        return transform;

        static bool IsCoordinate(double value) => value >= float.MinValue && value <= float.MaxValue;
    }
}
