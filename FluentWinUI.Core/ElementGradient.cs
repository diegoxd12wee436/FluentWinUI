namespace FluentWinUI.Core;

public enum GradientKind { Linear, Radial, Conic }

/// <summary>A color and its normalized position from the start of the gradient.</summary>
public readonly record struct GradientStop
{
    public GradientStop(UiColor color, double offset)
    {
        if (!double.IsFinite(offset) || offset is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(offset));
        Color = color;
        Offset = (float)offset;
    }

    public GradientStop(string color, double offset) : this(UiColor.Parse(color), offset) { }

    public UiColor Color { get; }
    public float Offset { get; }

    public static implicit operator GradientStop((string Color, double Offset) stop) => new(stop.Color, stop.Offset);
}

/// <summary>An immutable, ordered sequence of gradient stops.</summary>
public sealed class GradientStops : IEquatable<GradientStops>
{
    private readonly GradientStop[] _values;
    private readonly int _hashCode;

    internal GradientStops(ReadOnlySpan<GradientStop> stops)
    {
        if (stops.Length < 2)
            throw new ArgumentException("A gradient requires at least two stops.", nameof(stops));

        var hash = new HashCode();
        bool opaque = true;
        float previous = 0;
        foreach (var stop in stops)
        {
            if (stop.Offset < previous)
                throw new ArgumentException("Gradient stop positions must be in ascending order.", nameof(stops));
            previous = stop.Offset;
            opaque &= stop.Color.Alpha == 255;
            hash.Add(stop);
        }
        _values = stops.ToArray();
        _hashCode = hash.ToHashCode();
        IsOpaque = opaque;
    }

    public ReadOnlySpan<GradientStop> Values => _values;
    public bool IsOpaque { get; }

    public bool Equals(GradientStops? other) =>
        ReferenceEquals(this, other) || other is not null && _hashCode == other._hashCode &&
        Values.SequenceEqual(other.Values);

    public override bool Equals(object? obj) => obj is GradientStops other && Equals(other);
    public override int GetHashCode() => _hashCode;
}

/// <summary>Describes a gradient independently of the drawing surface and device scale.</summary>
public sealed class ElementGradient
{
    private readonly float _angle;
    private readonly Motion? _angleMotion;

    internal ElementGradient(GradientKind kind, (double X, double Y) center, double radius, double angle,
        Motion? angleMotion, ReadOnlySpan<GradientStop> stops)
    {
        if (!double.IsFinite(center.X) || !double.IsFinite(center.Y) || center.X is < 0 or > 1 || center.Y is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(center));
        if (!double.IsFinite(angle))
            throw new ArgumentOutOfRangeException(nameof(angle));
        Kind = kind;
        CenterX = (float)center.X;
        CenterY = (float)center.Y;
        Radius = FluentNumber.Positive(radius, nameof(radius));
        _angle = (float)(angle % 360);
        _angleMotion = angleMotion;
        Stops = new GradientStops(stops);
    }

    public GradientKind Kind { get; }
    public float CenterX { get; }
    public float CenterY { get; }
    public float Radius { get; }
    public GradientStops Stops { get; }
    internal bool HasMotion => _angleMotion is { IsAnimated: true };

    public float AngleAt(TimeSpan elapsed) => _angleMotion is { } motion
        ? (float)(motion.Sample(elapsed) % 360)
        : _angle;
}
