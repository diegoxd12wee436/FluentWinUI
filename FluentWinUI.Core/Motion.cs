namespace FluentWinUI.Core;

/// <summary>How a keyframe track plays after reaching its last keyframe.</summary>
public enum MotionPlayback { Once, Loop, PingPong }

/// <summary>A value at a specific time in milliseconds. Ease controls the segment arriving at this value.</summary>
public readonly record struct MotionKeyframe(double AtMs, double Value, AnimationCurve Ease = default)
{
    public static implicit operator MotionKeyframe((double AtMs, double Value) frame) =>
        new(frame.AtMs, frame.Value);
    public static implicit operator MotionKeyframe((double AtMs, double Value, AnimationCurve Ease) frame) =>
        new(frame.AtMs, frame.Value, frame.Ease);
}

/// <summary>A numeric animation sampled against the scene clock.</summary>
public readonly record struct Motion
{
    /// <summary>Fast transition duration in milliseconds.</summary>
    public const int Fast = 120;

    /// <summary>Standard transition duration in milliseconds.</summary>
    public const int Normal = 160;

    /// <summary>Slow transition duration in milliseconds.</summary>
    public const int Slow = 240;

    private readonly double _from;
    private readonly double _to;
    private readonly double _seconds;
    private readonly double _delay;
    private readonly AnimationCurve _curve;
    private readonly MotionPlayback _playback;
    private readonly MotionKeyframe[]? _keyframes;
    private readonly bool _hasChanges;

    private Motion(double from, double to, double seconds, double delay, AnimationCurve curve, MotionPlayback playback,
        MotionKeyframe[]? keyframes = null, bool hasChanges = false)
    {
        _from = from;
        _to = to;
        _seconds = seconds;
        _delay = delay;
        _curve = curve;
        _playback = playback;
        _keyframes = keyframes;
        _hasChanges = keyframes is null ? from != to : hasChanges;
    }

    internal bool HasKeyframes => _keyframes is not null;

    internal bool IsAnimated => (_seconds > 0 || _keyframes is not null) && _hasChanges;

    // Completed tracks still have a value, but must not keep the host clock running.
    internal bool NeedsFrames(TimeSpan elapsed) => IsAnimated &&
        (_playback != MotionPlayback.Once || elapsed.TotalMilliseconds - _delay * 1000 < DurationMs);

    // The clock may restart after a track becomes invisible or animation is
    // disabled. Only a finite track that actually completed is pinned.
    internal bool NeedsFrames(TimeSpan elapsed, TimeSpan completedElapsed) =>
        NeedsFrames(_playback == MotionPlayback.Once && completedElapsed > elapsed
            ? completedElapsed : elapsed);

    internal double Sample(TimeSpan elapsed, bool reducedMotion, TimeSpan completedElapsed) =>
        !reducedMotion && _playback == MotionPlayback.Once && completedElapsed > elapsed &&
        !NeedsFrames(completedElapsed) ? _to : Sample(elapsed, reducedMotion);

    private double DurationMs => _keyframes is { } frames ? frames[^1].AtMs : _seconds * 1000;

    /// <summary>Moves from start to end and repeats. The duration is one full cycle.</summary>
    public static Motion Loop(double from, double to, double seconds, AnimationCurve curve = default) =>
        Create(from, to, seconds, curve, MotionPlayback.Loop);

    /// <summary>Moves to the end and back. The duration is one leg in either direction.</summary>
    public static Motion PingPong(double from, double to, double seconds, AnimationCurve curve = default) =>
        Create(from, to, seconds, curve, MotionPlayback.PingPong);

    /// <summary>Plays ordered keyframes once and holds the last value. Times are milliseconds.</summary>
    public static Motion Keyframes(params ReadOnlySpan<MotionKeyframe> frames) =>
        Keyframes(MotionPlayback.Once, frames);

    /// <summary>Plays ordered keyframes once, in a loop, or back and forth.</summary>
    /// <remarks>First time must be zero, later times strictly increase. Inputs are copied ONCE.</remarks>
    public static Motion Keyframes(MotionPlayback playback, params ReadOnlySpan<MotionKeyframe> frames)
    {
        if (!Enum.IsDefined(playback))
            throw new ArgumentOutOfRangeException(nameof(playback));
        if (frames.Length < 2 || frames[0].AtMs != 0)
            throw new ArgumentException("Supply at least two keyframes starting at 0 ms.", nameof(frames));

        double previous = -1;
        bool changed = false;
        foreach (var frame in frames)
        {
            if (!double.IsFinite(frame.AtMs) || frame.AtMs <= previous || frame.AtMs > TimeSpan.MaxValue.TotalMilliseconds)
                throw new ArgumentException("Keyframe times must increase and fit in a TimeSpan.", nameof(frames));
            FluentNumber.Finite(frame.Value, nameof(frames));
            changed |= frame.Value != frames[0].Value;
            previous = frame.AtMs;
        }
        return new(frames[0].Value, frames[^1].Value, previous / 1000, 0, default,
            playback, frames.ToArray(), changed);
    }

    /// <summary>Holds the initial value for the given time before the first cycle.</summary>
    public static Motion Delay(double seconds, Motion motion)
    {
        double delay = seconds + motion._delay;
        if (!double.IsFinite(delay) || seconds < 0 || delay > TimeSpan.MaxValue.TotalSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        if (motion._keyframes is not null && motion._playback == MotionPlayback.Once &&
            delay * 1000 + motion.DurationMs > TimeSpan.MaxValue.TotalMilliseconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        return new(motion._from, motion._to, motion._seconds, delay, motion._curve,
            motion._playback, motion._keyframes, motion._hasChanges);
    }

    public double Sample(TimeSpan elapsed)
    {
        if (_keyframes is { } frames)
            return SampleKeyframes(frames, elapsed.TotalMilliseconds - _delay * 1000);
        double time = elapsed.TotalSeconds - _delay;
        if (!IsAnimated || time <= 0)
            return _from;

        double cycle = _playback == MotionPlayback.PingPong ? 2 * _seconds : _seconds;
        double progress = time % cycle / _seconds;
        if (progress > 1)
            progress = 2 - progress;
        float eased = _curve.Evaluate((float)progress);
        return _from + (_to - _from) * eased;
    }

    /// <summary>Finite tracks show their final pose under reduced motion. Repeating tracks show their first pose.</summary>
    public double Sample(TimeSpan elapsed, bool reducedMotion) =>
        reducedMotion ? (_playback == MotionPlayback.Once ? _to : _from) : Sample(elapsed);

    private double SampleKeyframes(MotionKeyframe[] frames, double time)
    {
        if (!IsAnimated || time <= 0) return _from;
        double end = frames[^1].AtMs;
        if (_playback == MotionPlayback.Once)
        {
            if (time >= end) return _to;
        }
        else
        {
            double cycle = _playback == MotionPlayback.PingPong ? end * 2 : end;
            time %= cycle;
            if (time > end) time = cycle - time;
            if (time == end) return _to;
            if (time == 0) return _from;
        }

        int left = 0, right = frames.Length - 1;
        while (right - left > 1)
        {
            int middle = left + (right-left)/2;
            if (frames[middle].AtMs <= time) left = middle; else right = middle;
        }
        var from = frames[left];
        var to = frames[right];
        if (time == from.AtMs) return from.Value;
        double progress = (time - from.AtMs) / (to.AtMs - from.AtMs);
        double value = from.Value + (to.Value-from.Value)*to.Ease.Evaluate((float)progress);
        // A custom curve can overshoot. Do not pass infinite float coordinates to the renderer.
        return Math.Clamp(value, float.MinValue, float.MaxValue);
    }

    private static Motion Create(double from, double to, double seconds, AnimationCurve curve, MotionPlayback playback)
    {
        FluentNumber.Finite(from, nameof(from));
        FluentNumber.Finite(to, nameof(to));
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > TimeSpan.MaxValue.TotalSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        return new(from, to, seconds, 0, curve, playback);
    }
}
