namespace FluentWinUI.Core;

internal sealed record PaintBindings(Func<double>? Rotation, Func<(double X, double Y)>? Translation,
    Func<double>? Scale, Func<double>? Opacity, Func<UiColor>? Background, Func<UiColor>? Foreground,
    Motion? RotationMotion, Motion? ScaleMotion, Motion? OpacityMotion, Motion? TranslateX, Motion? TranslateY, StateAnimations? StateMotion)
{
    // Geometry-based disjointness is safe for color/opacity-only paint. A
    // translation, rotation or scale can move the pixels outside layout bounds.
    internal bool ChangesGeometry => Rotation is not null || Translation is not null || Scale is not null ||
        RotationMotion is not null || ScaleMotion is not null || TranslateX is not null || TranslateY is not null || StateMotion?.ChangesGeometry == true;

    internal bool HasDynamicOpacity => Opacity is not null || OpacityMotion is not null || StateMotion?.ChangesOpacity == true;

    internal bool HasMotion { get; } = RotationMotion is { IsAnimated: true } || ScaleMotion is { IsAnimated: true } ||
        OpacityMotion is { IsAnimated: true } || TranslateX is { IsAnimated: true } || TranslateY is { IsAnimated: true };

    internal bool HasKeyframes { get; } = RotationMotion?.HasKeyframes == true || ScaleMotion?.HasKeyframes == true ||
        OpacityMotion?.HasKeyframes == true || TranslateX?.HasKeyframes == true || TranslateY?.HasKeyframes == true;

    internal bool NeedsFrames(TimeSpan elapsed, TimeSpan completed) =>
        RotationMotion?.NeedsFrames(elapsed, completed) == true || ScaleMotion?.NeedsFrames(elapsed, completed) == true ||
        OpacityMotion?.NeedsFrames(elapsed, completed) == true || TranslateX?.NeedsFrames(elapsed, completed) == true ||
        TranslateY?.NeedsFrames(elapsed, completed) == true;
}

public sealed partial class RenderNode
{
    internal PaintBindings? Paint { get; set; }
    // Keep the elapsed high-water mark on this mounted identity. Visibility or
    // a clock reset may restart repeating/interrupted tracks, but never a
    // one-shot track that has already reached its own terminal pose.
    internal TimeSpan CompletedMotionElapsed { get; set; }

    internal void RecordMotionElapsed(TimeSpan elapsed)
    {
        if (elapsed > CompletedMotionElapsed) CompletedMotionElapsed = elapsed;
    }

    public bool HasPaintBackground => Paint?.Background is not null;
    public bool HasPaintForeground => Paint?.Foreground is not null;

    public float ResolvePaintOpacity() => ResolvePaintOpacity(default);

    public float ResolvePaintOpacity(TimeSpan elapsed) => ResolvePaintOpacity(elapsed, false);

    public float ResolvePaintOpacity(TimeSpan elapsed, bool reducedMotion)
    {
        if (Paint is not { } paint) return 1;
        double value = paint.StateMotion?.Value(MotionProperty.Opacity, reducedMotion) ??
            paint.OpacityMotion?.Sample(elapsed, reducedMotion, CompletedMotionElapsed) ?? paint.Opacity?.Invoke() ?? 1;
        float opacity = double.IsNaN(value) ? 1 : (float)Math.Clamp(value, 0, 1);
        return paint.StateMotion is { } motion ? opacity*motion.EntryOpacity(reducedMotion) : opacity;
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

    public ElementTransform ResolvePaintTransform(TimeSpan elapsed) => ResolvePaintTransform(elapsed, false);

    public ElementTransform ResolvePaintTransform(TimeSpan elapsed, bool reducedMotion)
    {
        var transform = Transform;
        if (Paint is not { } paint)
            return transform;

        if ((paint.RotationMotion?.Sample(elapsed, reducedMotion, CompletedMotionElapsed) ?? paint.Rotation?.Invoke()) is double degrees && double.IsFinite(degrees))
            transform = transform with { Rotation = (float)(degrees % 360) };
        if (paint.Translation?.Invoke() is { } offset && IsCoordinate(offset.X) && IsCoordinate(offset.Y))
            transform = transform with { TranslationX = (float)offset.X, TranslationY = (float)offset.Y };
        if (paint.TranslateX is { } mx) transform = transform with { TranslationX = (float)mx.Sample(elapsed, reducedMotion, CompletedMotionElapsed) };
        if (paint.TranslateY is { } my) transform = transform with { TranslationY = (float)my.Sample(elapsed, reducedMotion, CompletedMotionElapsed) };
        if ((paint.ScaleMotion?.Sample(elapsed, reducedMotion, CompletedMotionElapsed) ?? paint.Scale?.Invoke()) is double factor && factor <= float.MaxValue && (float)factor > 0)
            transform = transform with { ScaleX = (float)factor, ScaleY = (float)factor };
        return paint.StateMotion?.Apply(transform, reducedMotion) ?? transform;

        static bool IsCoordinate(double value) => value >= float.MinValue && value <= float.MaxValue;
    }
}
