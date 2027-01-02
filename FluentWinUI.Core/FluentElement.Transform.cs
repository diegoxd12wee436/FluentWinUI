namespace FluentWinUI.Core;

public partial class FluentElement
{
    private double _cycleSeconds;

    /// <summary>Requests frames for a custom drawing, with a repeating cycle in seconds.</summary>
    public FluentElement Animate(double seconds)
    {
        _cycleSeconds = FluentNumber.Positive(seconds, nameof(seconds));
        return this;
    }

    private ElementTransform _transform = ElementTransform.Identity;
    private Func<double>? _paintRotation;
    private Func<(double X, double Y)>? _paintTranslation;
    private Func<double>? _paintScale;
    private Motion? _rotationMotion;
    private Motion? _scaleMotion;

    /// <summary>Rotates this element's drawing clockwise in degrees around its pivot.</summary>
    /// <remarks>Paint transforms apply to the element itself. Layout and hit testing use its original bounds.</remarks>
    public FluentElement Rotate(double degrees)
    {
        if (!double.IsFinite(degrees))
            throw new ArgumentOutOfRangeException(nameof(degrees));
        _transform = _transform with { Rotation = (float)(degrees % 360) };
        _paintRotation = null;
        _rotationMotion = null;
        ClearStateTrack(MotionProperty.Rotate);
        return this;
    }

    /// <summary>Reads the clockwise angle in degrees when the element is drawn.</summary>
    public FluentElement Rotate(Func<double> degrees)
    {
        ArgumentNullException.ThrowIfNull(degrees);
        _paintRotation = degrees;
        _rotationMotion = null;
        ClearStateTrack(MotionProperty.Rotate);
        return this;
    }

    /// <summary>Rotates this element using a motion sampled in degrees.</summary>
    public FluentElement Rotate(Motion motion)
    {
        _paintRotation = null;
        _rotationMotion = motion;
        ClearStateTrack(MotionProperty.Rotate);
        return this;
    }

    /// <summary>Moves this element's drawing by the given offsets in DIPs.</summary>
    public FluentElement Translate(double x, double y)
    {
        _transform = _transform with
        {
            TranslationX = FluentNumber.Finite(x, nameof(x)),
            TranslationY = FluentNumber.Finite(y, nameof(y))
        };
        _translateX = _translateY = null;
        _paintTranslation = null;
        ClearStateTrack(MotionProperty.TranslateX);
        ClearStateTrack(MotionProperty.TranslateY);
        return this;
    }

    /// <summary>Reads the translation in DIPs when the element is drawn.</summary>
    public FluentElement Translate(Func<(double X, double Y)> offset)
    {
        ArgumentNullException.ThrowIfNull(offset);
        _translateX = _translateY = null;
        _paintTranslation = offset;
        ClearStateTrack(MotionProperty.TranslateX);
        ClearStateTrack(MotionProperty.TranslateY);
        return this;
    }

    /// <summary>Scales this element's drawing uniformly around its pivot.</summary>
    public FluentElement Scale(double factor) => Scale(factor, factor);

    /// <summary>Scales this element's drawing around its pivot on each axis.</summary>
    public FluentElement Scale(double x, double y)
    {
        _transform = _transform with
        {
            ScaleX = FluentNumber.Positive(x, nameof(x)),
            ScaleY = FluentNumber.Positive(y, nameof(y))
        };
        _paintScale = null;
        _scaleMotion = null;
        ClearStateTrack(MotionProperty.Scale);
        return this;
    }

    /// <summary>Reads a uniform scale factor when the element is drawn.</summary>
    public FluentElement Scale(Func<double> factor)
    {
        ArgumentNullException.ThrowIfNull(factor);
        _paintScale = factor;
        _scaleMotion = null;
        ClearStateTrack(MotionProperty.Scale);
        return this;
    }

    /// <summary>Scales this element uniformly using the scene clock.</summary>
    public FluentElement Scale(Motion motion)
    {
        _paintScale = null;
        _scaleMotion = motion;
        ClearStateTrack(MotionProperty.Scale);
        return this;
    }

    /// <summary>Sets the rotation and scale pivot. Each fraction ranges from 0 to 1, with .5 at the center.</summary>
    public FluentElement Pivot(double x, double y)
    {
        if (!double.IsFinite(x) || x is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(x));
        if (!double.IsFinite(y) || y is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(y));
        _transform = _transform with { PivotX = (float)x, PivotY = (float)y };
        return this;
    }
}
