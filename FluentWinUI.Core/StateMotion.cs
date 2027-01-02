namespace FluentWinUI.Core;

/// <summary>A numeric paint or projected rotation property driven by observable state.</summary>
public enum MotionProperty { Opacity, Scale, TranslateX, TranslateY, Rotate, RotateX, RotateY }

/// <summary>One-shot entrance effects that play when the mounted element is first painted.</summary>
public enum Entrance { Fade, Pop, Rise, Bounce }

public partial class FluentElement
{
    private StateMotionDesign? _stateMotion;

    /// <summary>Animates a numeric State value in milliseconds when its target changes. The initial value is immediate.</summary>
    /// <remarks>Default: damped spring. In-flight changes retarget from the current sampled value.
    /// Opacity and 2D paint transforms preserve layout and hit bounds; RotateX/Y use projected geometry.
    /// Replaces any previous state animation of this property.</remarks>
    public FluentElement AnimateOnChange(State<double> state, MotionProperty property,
        int ms = Motion.Slow, AnimationCurve? curve = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return AddStateTrack(state, property, 0, 0, ms, curve);
    }

    /// <summary>Animates between two property values according to observable boolean state.</summary>
    public FluentElement AnimateOnChange(State<bool> state, MotionProperty property, double whenTrue,
        double whenFalse, int ms = Motion.Slow, AnimationCurve? curve = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!Enum.IsDefined(property)) throw new ArgumentOutOfRangeException(nameof(property));
        if (!StateMotionTrack.Valid(property, whenTrue)) throw new ArgumentOutOfRangeException(nameof(whenTrue));
        if (!StateMotionTrack.Valid(property, whenFalse)) throw new ArgumentOutOfRangeException(nameof(whenFalse));
        return AddStateTrack(state, property, whenTrue, whenFalse, ms, curve);
    }

    private FluentElement AddStateTrack(StateSource state, MotionProperty property, double whenTrue,
        double whenFalse, int ms, AnimationCurve? curve)
    {
        if (!Enum.IsDefined(property)) throw new ArgumentOutOfRangeException(nameof(property));
        if (ms < 0) throw new ArgumentOutOfRangeException(nameof(ms));
        var track = new StateMotionTrack(state, property, whenTrue, whenFalse, ms == 0 ? null :
            Motion.Keyframes((0, 0), (ms, 1, curve ?? AnimationCurve.Spring)));
        var tracks = (_stateMotion ??= new()).Tracks;
        int index = tracks.FindIndex(t => t.Property == property);
        if (index < 0) tracks.Add(track); else tracks[index] = track;
        // Like the existing numeric/delegate/Motion setters, the last
        // definition of a property owns it. Independent tracks are untouched.
        switch (property)
        {
            case MotionProperty.Opacity:
                _layout = _layout with { Opacity = 1 };
                _paintOpacity = null; _opacityMotion = null; break;
            case MotionProperty.Scale: _paintScale = null; _scaleMotion = null; break;
            case MotionProperty.Rotate: _paintRotation = null; _rotationMotion = null; break;
            case MotionProperty.TranslateX: _translateX = null; break;
            case MotionProperty.TranslateY: _translateY = null; break;
            case MotionProperty.RotateX: Plane.MotionX = null; break;
            case MotionProperty.RotateY: Plane.MotionY = null; break;
        }
        return this;
    }

    private void ClearStateTrack(MotionProperty property)
    {
        if (_stateMotion is not { } design) return;
        for (int i = 0; i < design.Tracks.Count; i++)
            if (design.Tracks[i].Property == property) { design.Tracks.RemoveAt(i); break; }
    }

    /// <summary>Plays a short entrance once per mount; subsequent redraws retain the final pose.</summary>
    /// <remarks>Paint-only Pop, Rise and Bounce use the existing element transform rules.
    /// This does not delay input, remove the element, or change layout.</remarks>
    public FluentElement Enter(Entrance effect = Entrance.Fade, int ms = Motion.Slow)
    {
        if (!Enum.IsDefined(effect)) throw new ArgumentOutOfRangeException(nameof(effect));
        if (ms < 0) throw new ArgumentOutOfRangeException(nameof(ms));
        Motion? motion = ms == 0 ? null : effect switch
        {
            Entrance.Pop => Motion.Keyframes((0,0), (ms,1,AnimationCurve.Spring)),
            Entrance.Bounce => Motion.Keyframes((0,0), (ms*.55,1.32,AnimationCurve.EaseOut),
                (ms*.82,.85,AnimationCurve.EaseInOut), (ms,1,AnimationCurve.EaseOut)),
            _ => Motion.Keyframes((0,0), (ms,1,AnimationCurve.EaseOut))
        };
        (_stateMotion ??= new()).Entrance = motion is { } m ? new(effect,m) : null;
        return this;
    }
}

internal sealed class StateMotionDesign
{
    internal readonly List<StateMotionTrack> Tracks = [];
    internal EntranceMotion? Entrance;
    internal bool HasAnimations => Tracks.Count > 0 || Entrance is not null;
    internal StateAnimations? Capture() => HasAnimations ? new(Tracks.ToArray(), Entrance) : null;
}

internal readonly record struct EntranceMotion(Entrance Effect, Motion Timeline);

internal readonly record struct StateMotionTrack(StateSource Source, MotionProperty Property,
    double WhenTrue, double WhenFalse, Motion? Timeline)
{
    internal bool Read(out double target)
    {
        target = Source is State<double> number ? number.Value : ((State<bool>)Source).Value ? WhenTrue : WhenFalse;
        return Valid(Property, target);
    }

    internal static bool Valid(MotionProperty property, double value) =>
        double.IsFinite(value) && value >= float.MinValue && value <= float.MaxValue &&
        (property != MotionProperty.Scale || (float)value > 0) &&
        (property != MotionProperty.Opacity || value is >= 0 and <= 1);

    internal double Bound(double value) => Property switch
    {
        MotionProperty.Opacity => Math.Clamp(value, 0, 1),
        MotionProperty.Scale => Math.Clamp(value, float.Epsilon, float.MaxValue),
        _ => Math.Clamp(value, float.MinValue, float.MaxValue)
    };

    internal bool IsPlane => Property is MotionProperty.RotateX or MotionProperty.RotateY;
}

// Immutable recipes are shared by captured templates. Runtime samples belong to
// one mounted node and are never stored on a State or the user's builder.
internal sealed class StateAnimations(StateMotionTrack[] tracks, EntranceMotion? entrance)
{
    private readonly Sample[] _samples = new Sample[tracks.Length];
    private long _entranceStart;
    private bool _entranceStarted;
    private double _entranceProgress = 1;

    private struct Sample
    {
        internal bool HasValue, Active;
        internal double Value, From, Target;
        internal long Start;
    }

    internal StateAnimations CopyForMount() => new(tracks, entrance);
    internal bool ChangesOpacity => entrance is not null ||
        Array.Exists(tracks, static track => track.Property == MotionProperty.Opacity);
    internal bool ChangesProjection { get; } = Array.Exists(tracks, static t => t.IsPlane);
    internal bool ChangesGeometry => entrance is { Effect: not Entrance.Fade } ||
        Array.Exists(tracks, static track => !track.IsPlane && track.Property != MotionProperty.Opacity);

    internal bool NeedsTimestamp(bool plane)
    {
        if (!plane && entrance is not null && !_entranceComplete) return true;
        for (int i = 0; i < tracks.Length; i++)
        {
            ref readonly var track = ref tracks[i];
            ref readonly var sample = ref _samples[i];
            if (track.IsPlane == plane && (sample.Active ||
                track.Timeline is not null && sample.HasValue && track.Read(out double target) && target != sample.Target))
                return true;
        }
        return false;
    }

    internal bool Update(bool plane, TimeProvider clock, long now, bool play, bool includeEntrance = true)
    {
        bool active = false;
        for (int i = 0; i < tracks.Length; i++)
        {
            ref readonly var track = ref tracks[i];
            if (track.IsPlane != plane) continue;
            ref var sample = ref _samples[i];
            bool valid = track.Read(out double target);
            if (!sample.HasValue || !play || track.Timeline is null)
            {
                if (valid) { sample.HasValue = true; sample.Value = sample.Target = target; }
                else if (sample.HasValue) sample.Value = sample.Target;
                sample.Active = false;
                continue;
            }

            // Sample the old track before replacing its target: the actual
            // clamped onscreen pose is the origin of the next transition.
            var timeline = track.Timeline.Value;
            if (sample.Active)
            {
                var elapsed = clock.GetElapsedTime(sample.Start, now);
                sample.Active = timeline.NeedsFrames(elapsed);
                sample.Value = sample.Active ?
                    track.Bound(sample.From + (sample.Target - sample.From)*timeline.Sample(elapsed)) : sample.Target;
            }
            if (valid && target != sample.Target)
            {
                sample.From = sample.Value;
                sample.Target = target;
                sample.Start = now;
                sample.Active = sample.From != target;
            }
            active |= sample.Active;
        }

        if (!plane && includeEntrance && entrance is { } entry)
        {
            if (!play) { _entranceStarted = _entranceComplete = true; _entranceProgress = 1; }
            else
            {
                if (!_entranceStarted)
                {
                    _entranceStarted = true;
                    _entranceStart = now;
                    _entranceProgress = 0;
                }
                // A progress of exactly one may occur mid-bounce. The timeline,
                // not its numeric value, determines completion.
                if (!_entranceComplete)
                {
                    var elapsed = clock.GetElapsedTime(_entranceStart, now);
                    _entranceProgress = entry.Timeline.Sample(elapsed);
                    _entranceComplete = !entry.Timeline.NeedsFrames(elapsed);
                    active |= !_entranceComplete;
                }
            }
        }
        return active;
    }
    private bool _entranceComplete;

    internal void Finish(TimeProvider clock)
    {
        Update(true, clock, 0, false);
        Update(false, clock, 0, false);
        _entranceComplete = true;
    }

    internal double? Value(MotionProperty property, bool reducedMotion)
    {
        for (int i = 0; i < tracks.Length; i++)
        {
            ref readonly var track = ref tracks[i];
            if (track.Property != property) continue;
            ref readonly var sample = ref _samples[i];
            if ((reducedMotion || !sample.HasValue) && track.Read(out double target)) return target;
            return sample.HasValue ? reducedMotion ? sample.Target : sample.Value : null;
        }
        return null;
    }

    internal float EntryOpacity(bool reducedMotion) =>
        reducedMotion || entrance is null ? 1 : (float)Math.Clamp(_entranceProgress,0,1);

    internal ElementTransform Apply(ElementTransform transform, bool reducedMotion)
    {
        if (Value(MotionProperty.Rotate, reducedMotion) is double rotation)
            transform = transform with { Rotation = (float)(rotation % 360) };
        if (Value(MotionProperty.TranslateX, reducedMotion) is double x)
            transform = transform with { TranslationX = (float)x };
        if (Value(MotionProperty.TranslateY, reducedMotion) is double y)
            transform = transform with { TranslationY = (float)y };
        if (Value(MotionProperty.Scale, reducedMotion) is double scale)
            transform = transform with { ScaleX = (float)scale, ScaleY = (float)scale };
        if (reducedMotion || entrance is not { } entry || _entranceProgress == 1) return transform;
        if (entry.Effect == Entrance.Rise)
            return transform with { TranslationY = (float)Math.Clamp(transform.TranslationY + 12*(1-_entranceProgress),
                float.MinValue, float.MaxValue) };
        if (entry.Effect is Entrance.Pop or Entrance.Bounce)
        {
            double factor = .84 + .16*_entranceProgress;
            return transform with
            {
                ScaleX = (float)Math.Clamp(transform.ScaleX*factor,float.Epsilon,float.MaxValue),
                ScaleY = (float)Math.Clamp(transform.ScaleY*factor,float.Epsilon,float.MaxValue)
            };
        }
        return transform;
    }
}
