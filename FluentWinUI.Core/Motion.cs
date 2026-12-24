namespace FluentWinUI.Core;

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
    private readonly bool _pingPong;

    private Motion(double from, double to, double seconds, double delay, AnimationCurve curve, bool pingPong)
    {
        _from = from;
        _to = to;
        _seconds = seconds;
        _delay = delay;
        _curve = curve;
        _pingPong = pingPong;
    }

    internal bool IsAnimated => _seconds > 0 && _from != _to;

    /// <summary>Moves from start to end and repeats. The duration is one full cycle.</summary>
    public static Motion Loop(double from, double to, double seconds, AnimationCurve curve = default) =>
        Create(from, to, seconds, curve, pingPong: false);

    /// <summary>Moves to the end and back. The duration is one leg in either direction.</summary>
    public static Motion PingPong(double from, double to, double seconds, AnimationCurve curve = default) =>
        Create(from, to, seconds, curve, pingPong: true);

    /// <summary>Holds the initial value for the given time before the first cycle.</summary>
    public static Motion Delay(double seconds, Motion motion)
    {
        double delay = seconds + motion._delay;
        if (!double.IsFinite(delay) || seconds < 0 || delay > TimeSpan.MaxValue.TotalSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        return new(motion._from, motion._to, motion._seconds, delay, motion._curve, motion._pingPong);
    }

    public double Sample(TimeSpan elapsed)
    {
        double time = elapsed.TotalSeconds - _delay;
        if (!IsAnimated || time <= 0)
            return _from;

        double cycle = _pingPong ? 2 * _seconds : _seconds;
        double progress = time % cycle / _seconds;
        if (progress > 1)
            progress = 2 - progress;
        float eased = _curve.Evaluate((float)progress);
        return _from + (_to - _from) * eased;
    }

    private static Motion Create(double from, double to, double seconds, AnimationCurve curve, bool pingPong)
    {
        FluentNumber.Finite(from, nameof(from));
        FluentNumber.Finite(to, nameof(to));
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > TimeSpan.MaxValue.TotalSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        return new(from, to, seconds, 0, curve, pingPong);
    }
}
