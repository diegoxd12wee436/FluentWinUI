namespace FluentWinUI.Hosting;

/// <summary>Admits at most one animation update per unique compositor timestamp.
/// Battery playback follows a fixed phase, rather than drifting by rounding each interval
/// to a monitor's refresh period. No timers or synthetic refresh events are created.</summary>
internal sealed class FramePacer
{
    internal const int BatteryFramesPerSecond = 30;
    private bool _initialized;
    private bool _compositionClock;
    private bool _battery;
    private long _last;
    private long _origin;
    private long _slot;

    internal void Reset() => _initialized = false;

    internal bool ShouldRender(long ticks, bool battery, bool compositionClock)
    {
        if (ticks < 0)
            return false;

        bool restart = !_initialized || _compositionClock != compositionClock || ticks < _last;
        if (!restart && ticks == _last)
            return false; // One opportunity, even when changing profile.

        bool rephase = restart || battery != _battery;
        _last = ticks;
        _compositionClock = compositionClock;
        _battery = battery;
        _initialized = true;
        if (rephase)
        {
            _origin = ticks;
            _slot = 0;
            return true;
        }

        if (!battery)
            return true;

        // TimeSpan is quantized to 100 ns. Account for one tick of quantization (e.g. 1/30 s).
        // Split seconds/remainder to avoid overflow even for very long timelines.
        long elapsed = ticks - _origin;
        long seconds = elapsed / TimeSpan.TicksPerSecond;
        long remainder = elapsed % TimeSpan.TicksPerSecond;
        long slot = seconds * BatteryFramesPerSecond +
            (remainder * BatteryFramesPerSecond + BatteryFramesPerSecond - 1) / TimeSpan.TicksPerSecond;
        if (slot <= _slot)
            return false;

        // After a slow frame or suspend, skip missed slots and restart the phase.
        // Otherwise a frame that arrives just before a slot boundary can be followed
        // immediately by another one, even after a long gap.
        if (slot - _slot > 1)
        {
            _origin = ticks;
            _slot = 0;
            return true;
        }

        _slot = slot;
        return true;
    }
}
