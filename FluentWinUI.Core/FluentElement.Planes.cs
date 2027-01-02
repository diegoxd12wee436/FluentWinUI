namespace FluentWinUI.Core;

internal sealed record PlaneOptions
{
    internal double X, Y, Depth, Distance, Delay, Stagger, HoverX, HoverY;
    internal Motion? MotionX, MotionY, Float;
    internal bool Cube, DragRotate;
    internal double FaceDistance;
    internal bool Follow, Hover, HasBack, Flipped, FlipHover, FlipClick;
}

public partial class FluentElement
{
    private PlaneOptions? _plane;
    private PlaneOptions Plane => _plane ??= new();
    private RenderNode? _back;
    private Motion? _translateX, _translateY;

    internal FluentElement AsVolume(double faceDistance = 0)
    {
        Plane.Cube = faceDistance == 0;
        Plane.FaceDistance = faceDistance;
        return this;
    }

    /// <summary>Rotates a Cube by dragging a visible face. Arrow keys turn 15 degrees and Home resets.
    /// Click, Enter and Space turn right unless a click handler is supplied.</summary>
    public FluentElement DragRotate()
    {
        if (_plane is not { Cube: true })
            throw new InvalidOperationException("DragRotate requires Cube(size).");
        _plane.DragRotate = true;
        _automationName ??= "Rotate cube";
        return this;
    }

    public FluentElement Rotate(double? x = null, double? y = null)
    {
        if (x is double a) { Plane.X = FluentNumber.Finite(a, nameof(x)); Plane.MotionX = null; ClearStateTrack(MotionProperty.RotateX); }
        if (y is double b) { Plane.Y = FluentNumber.Finite(b, nameof(y)); Plane.MotionY = null; ClearStateTrack(MotionProperty.RotateY); }
        return this;
    }

    public FluentElement Rotate(Motion? x = null, Motion? y = null)
    {
        if (x.HasValue) { Plane.MotionX = x; ClearStateTrack(MotionProperty.RotateX); }
        if (y.HasValue) { Plane.MotionY = y; ClearStateTrack(MotionProperty.RotateY); }
        return this;
    }

    public FluentElement Perspective(double distance)
    {
        Plane.Distance = FluentNumber.Positive(distance, nameof(distance));
        return this;
    }

    public FluentElement Depth(double dip)
    {
        Plane.Depth = FluentNumber.Finite(dip, nameof(dip));
        return this;
    }

    public FluentElement Delay(double milliseconds)
    {
        Plane.Delay = FluentNumber.NonNegative(milliseconds, nameof(milliseconds));
        return this;
    }

    public FluentElement Stagger(double milliseconds)
    {
        Plane.Stagger = FluentNumber.NonNegative(milliseconds, nameof(milliseconds));
        return this;
    }

    public FluentElement Float(double amplitude = 6, double seconds = 2)
    {
        Plane.Float = Motion.PingPong(0, -FluentNumber.NonNegative(amplitude, nameof(amplitude)), seconds);
        return this;
    }

    public FluentElement RotateOnHover(double? x = null, double? y = null)
    {
        Plane.HoverX = FluentNumber.Finite(x ?? (y.HasValue ? 0 : 12), nameof(x));
        Plane.HoverY = FluentNumber.Finite(y ?? (x.HasValue ? 0 : 12), nameof(y));
        Plane.Follow = !x.HasValue && !y.HasValue;
        Plane.Hover = true;
        return this;
    }

    private void ValidateBack()
    {
        if (_plane is { DragRotate: true } && (_drag is not null || _swipes.Length > 0 || _back is not null))
            throw new InvalidOperationException("DragRotate owns the cube gesture. Use OnDrag, OnSwipe or Back on a face instead.");
        if (_back is null)
        {
            if (_plane is { FlipClick: true } or { FlipHover: true } or { Flipped: true })
                throw new InvalidOperationException("FlipOnClick, FlipOnHover and Flipped(true) require Back(content).");
            return;
        }

        if (_scrolls)
            throw new InvalidOperationException("Back cannot share the front face's Scroll viewport. Put Scroll inside each face instead.");
        if (this is FluentTextBox || _radioGroup is not null || _tabs is not null ||
            _virtualList is not null || _layout.CircleDiameter is not null)
            throw new InvalidOperationException("A back face requires a container that supports ordinary children.");
    }

    /// <summary>Sets or replaces the back face. Its ID must be distinct from all front children.</summary>
    public FluentElement Back(FluentElement content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (ReferenceEquals(this, content)) throw new ArgumentException("Self reference.", nameof(content));
        _back = content.CreateNode(asTemplate: true);
        Plane.HasBack = true;
        return this;
    }

    public FluentElement FlipOnHover()
    {
        Plane.FlipHover = true;
        return this;
    }

    public FluentElement FlipOnClick()
    {
        Plane.FlipClick = true;
        return this;
    }

    public FluentElement Flipped(bool value = true)
    {
        Plane.Flipped = value;
        return this;
    }

    public FluentElement Translate(Motion? x = null, Motion? y = null)
    {
        _paintTranslation = null;
        if (x.HasValue) { _translateX = x; ClearStateTrack(MotionProperty.TranslateX); }
        if (y.HasValue) { _translateY = y; ClearStateTrack(MotionProperty.TranslateY); }
        return this;
    }
}
