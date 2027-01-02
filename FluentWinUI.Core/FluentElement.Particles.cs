namespace FluentWinUI.Core;

internal sealed record ParticleField(UiColor Color, float Spacing, float Speed);

public partial class FluentElement
{
    private ParticleField? _particleField;

    /// <summary>Decorative GPU-only drifting lights, painted behind this element's text and children.
    /// Spacing is the cell size in DIPs (16–128); speed is vertical DIPs/second (0–128).
    /// Raster, battery saver, reduced motion and oversized regions preserve the authored background
    /// without the decoration. No extra controls, hit targets or application animation callback.</summary>
    public FluentElement Particles(string color = "#A0C7E8FF", double spacing = 32, double speed = 12)
    {
        if (!double.IsFinite(spacing) || spacing is < 16 or > 128)
            throw new ArgumentOutOfRangeException(nameof(spacing));
        if (!double.IsFinite(speed) || speed is < 0 or > 128)
            throw new ArgumentOutOfRangeException(nameof(speed));
        var tint = UiColor.Parse(color);
        _particleField = tint.Alpha == 0 ? null : new(tint, (float)spacing, (float)speed);
        return this;
    }
}

public sealed partial class RenderNode
{
    internal ParticleField? Particles { get => _design.Particles; init => _design.Particles = value; }
}
