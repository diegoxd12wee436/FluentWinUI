namespace FluentWinUI.Hosting;

/// <summary>A participant in the host's animation cadence. Access on the host UI thread.
/// SetActive subscribes on demand; Dispose releases the callback. No private timer is created.</summary>
public sealed class AnimationTickLease : IDisposable
{
    private AnimationTicks? _owner;
    private Action<TimeSpan>? _advance;
    internal bool Active;
    internal long Revision;
    internal long Last;

    internal AnimationTickLease(AnimationTicks owner, Action<TimeSpan> advance)
    { _owner = owner; _advance = advance; }

    /// <summary>Start or pause this participant; paused time is not accumulated.</summary>
    public void SetActive(bool active)
    {
        var owner = _owner ?? throw new ObjectDisposedException(nameof(AnimationTickLease));
        owner.Change(this, active);
    }

    internal void Tick(TimeSpan delta) => _advance?.Invoke(delta);

    public void Dispose()
    {
        var owner = _owner;
        if (owner is null) return;
        owner.Change(this, false);
        _advance = null;
        _owner = null;
    }
}

/// <summary>One owner per host, using its existing monotonic motion clock and compositor pacer.
/// Only active leases are retained. A revision protects against reentrant removal/restart.</summary>
internal sealed class AnimationTicks(TimeProvider clock, Action verifyThread, Action demandChanged)
{
    private readonly List<(AnimationTickLease Lease, long Revision)> _active = [];
    private int _count;
    private bool _ready, _advancing;
    private long _epoch;

    internal bool HasActive => _count > 0;
    internal AnimationTickLease Create(Action<TimeSpan> advance)
    {
        verifyThread();
        ArgumentNullException.ThrowIfNull(advance);
        return new(this, advance);
    }

    internal void Change(AnimationTickLease lease, bool active)
    {
        verifyThread();
        if (lease.Active == active) return;
        bool hadWork = HasActive;
        lease.Active = active;
        lease.Revision++;
        if (active)
        {
            lease.Last = clock.GetTimestamp();
            _active.Add((lease, lease.Revision));
            _count++;
        }
        else
        {
            _count--;
            if (!_advancing) Prune();
        }
        if (hadWork != HasActive) demandChanged();
    }

    internal void SetReady(bool ready)
    {
        if (_ready == ready) return;
        _ready = ready;
        _epoch++;
        if (!ready) return;

        // Do not charge time spent offscreen, unloaded or inactive to any effect.
        long now = clock.GetTimestamp();
        foreach (var entry in _active)
            if (Live(entry)) entry.Lease.Last = now;
    }

    internal bool Advance()
    {
        if (!_ready || !HasActive || _advancing) return false;
        _advancing = true;
        bool invoked = false;
        long now = clock.GetTimestamp(), epoch = _epoch;
        int count = _active.Count;
        try
        {
            for (int i = 0; i < count && _ready && _epoch == epoch; i++)
            {
                var entry = _active[i];
                if (!Live(entry)) continue;
                var lease = entry.Lease;
                long last = lease.Last;
                if (now <= last) continue; // Newly started/restarted during this tick or no elapsed time.
                lease.Last = now;
                invoked = true;
                try { lease.Tick(clock.GetElapsedTime(last, now)); }
                catch
                {
                    // Stop the failing participant so the host can report the error once.
                    Change(lease, false);
                    throw;
                }
            }
        }
        finally
        {
            _advancing = false;
            if (_active.Count != _count) Prune();
        }
        return invoked;
    }

    private static bool Live((AnimationTickLease Lease, long Revision) entry) =>
        entry.Lease.Active && entry.Lease.Revision == entry.Revision;
    private void Prune() => _active.RemoveAll(static entry => !Live(entry));
}
