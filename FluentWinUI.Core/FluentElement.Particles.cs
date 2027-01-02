namespace FluentWinUI.Core;

internal enum ProceduralKind { Particles, AuroraWaves, LightSweep }
internal sealed record ParticleField(UiColor Color, float Spacing, float Speed, ProceduralKind Kind);

public partial class FluentElement
{
    private ParticleField? _particleField;

    /// <summary>Decorative GPU-only drifting lights, painted behind this element's text and children.
    /// Spacing is the cell size in DIPs (16–128); speed is vertical DIPs/second (0–128).
    /// Raster, battery saver, reduced motion and oversized regions preserve the authored background
    /// without the decoration. No extra controls, hit targets or application animation callback.</summary>
    public FluentElement Particles(string color = "#A0C7E8FF", double spacing = 32, double speed = 12)
        => Procedural(ProceduralKind.Particles, color, spacing, speed);

    /// <summary>Soft flowing bands on the element background, computed analytically on GPU.
    /// Same spacing/speed and resource budget as Particles. This decorates, not distorts, content.</summary>
    public FluentElement AuroraWaves(string color = "#805DDDD0", double spacing = 48, double speed = 16)
        => Procedural(ProceduralKind.AuroraWaves, color, spacing, speed);

    /// <summary>A moving soft light band behind this element's contents. GPU only; uses the
    /// same capped decoration budget. Use speed zero for a static GPU light band.</summary>
    public FluentElement LightSweep(string color = "#80D9EDFF", double spacing = 64, double speed = 20)
        => Procedural(ProceduralKind.LightSweep, color, spacing, speed);

    private FluentElement Procedural(ProceduralKind kind, string color, double spacing, double speed)
    {
        if (!double.IsFinite(spacing) || spacing is < 16 or > 128)
            throw new ArgumentOutOfRangeException(nameof(spacing));
        if (!double.IsFinite(speed) || speed is < 0 or > 128)
            throw new ArgumentOutOfRangeException(nameof(speed));
        var tint = UiColor.Parse(color);
        _particleField = tint.Alpha == 0 ? null : new(tint, (float)spacing, (float)speed, kind);
        return this;
    }
}

public sealed partial class RenderNode
{
    internal ParticleField? Particles { get => _design.Particles; init => _design.Particles = value; }
}
