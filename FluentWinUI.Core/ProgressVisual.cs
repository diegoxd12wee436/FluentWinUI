namespace FluentWinUI.Core;

/// <summary>Direction in which a determinate progress bar fills.</summary>
public enum ProgressDirection { LeftToRight, RightToLeft, TopToBottom, BottomToTop }

internal sealed record ProgressAppearance
{
    internal ProgressDirection Direction { get; init; }
    internal int Segments { get; init; } = 1;
    internal float Gap { get; init; } = 3;
    internal float Start { get; init; } = -90;
    internal float Sweep { get; init; } = 360;
    internal float? Thickness { get; init; }
    internal ColorRef? Fill { get; init; }
    internal ColorRef? Track { get; init; }
    internal ColorRef TrailColor { get; init; } = ThemeColor.SecondaryText;
    internal int TrailDuration { get; init; }
    internal int TrailDelay { get; init; }
}

// Allocated only for advanced progress controls. The immutable appearance is
// shared across instances; animation state belongs to a single mounted control.
internal sealed class ProgressVisual(ProgressAppearance appearance)
{
    internal ProgressAppearance Appearance { get; } = appearance;
    internal double TrailValue { get; private set; }
    private double _from;
    private long _started;
    private uint _lastFrame;
    private bool _initialized, _trailing;

    // A steady HUD does not even need to read the clock when it repaints.
    internal bool RequiresTimestamp(double? previous, double? current) =>
        _initialized && previous is double before && current is double value && (_trailing || value < before);

    internal bool UpdateTrail(double? previous, double? current, TimeProvider clock,
        long now, uint frame, bool enabled)
    {
        bool consecutive = _lastFrame == frame || unchecked(_lastFrame + 1) == frame;
        _lastFrame = frame;
        if (!enabled || !_initialized || !consecutive || previous is not double before || current is not double value)
        {
            _initialized = current.HasValue;
            _trailing = false;
            TrailValue = current ?? 0;
            return false;
        }

        if (_trailing)
        {
            double t = Math.Clamp((clock.GetElapsedTime(_started, now).TotalMilliseconds - Appearance.TrailDelay) /
                Appearance.TrailDuration, 0, 1);
            // Sample the previous transition BEFORE retargeting: rapid damage
            // continues from the displayed trail rather than jumping backwards.
            TrailValue = t >= 1 ? before : _from + (before - _from) * AnimationCurve.EaseOut.Evaluate((float)t);
            if (t >= 1) _trailing = false;
        }

        if (value < before)
        {
            _from = _trailing ? Math.Max(before, TrailValue) : before;
            _started = now;
            TrailValue = _from;
            _trailing = true;
        }
        else if (value > before || !_trailing)
        {
            // Healing/refill snaps rather than displaying a misleading damage trail.
            TrailValue = value;
            _trailing = false;
        }
        return _trailing;
    }
}
