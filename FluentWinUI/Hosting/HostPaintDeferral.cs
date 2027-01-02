namespace FluentWinUI.Hosting;

[Flags]
internal enum HostPaintWork : byte
{
    None = 0,
    Frame = 1,
    ResetTarget = 2,
    Unload = 4,
    Load = 8,
    ReleaseHiddenResources = 16
}

// All access is on the host UI thread. A vendor PaintSurface callback may
// return to native code that still owns the target, so destruction must wait
// for a later dispatcher turn, not merely the end of Skia drawing.
internal struct HostPaintDeferral
{
    private int _depth;
    private bool _draining;
    private HostPaintWork _pending;

    internal readonly bool Busy => _depth != 0 || _draining;
    internal readonly bool HasWork => _pending != HostPaintWork.None;
    internal readonly bool TargetChangePending =>
        (_pending & (HostPaintWork.ResetTarget | HostPaintWork.Unload | HostPaintWork.Load)) != 0;

    internal void Enter() => _depth++;
    internal void Exit() => _depth--;

    internal bool TryDefer(HostPaintWork work)
    {
        if (!Busy && !HasWork) return false;
        if (work == HostPaintWork.Unload)
            _pending &= ~(HostPaintWork.Load | HostPaintWork.Frame);
        _pending |= work;
        return true;
    }

    // A repaint requested by a user callback needs only the normal frame
    // dispatch. Avoid an extra dispatcher hop if no resources are changing.
    internal bool TryConsumeFrame()
    {
        if (Busy || _pending != HostPaintWork.Frame) return false;
        _pending = HostPaintWork.None;
        return true;
    }

    internal bool TryBeginDrain(out HostPaintWork work)
    {
        work = HostPaintWork.None;
        if (Busy || !HasWork) return false;
        work = _pending;
        _pending = HostPaintWork.None;
        _draining = true;
        return true;
    }

    internal void EndDrain() => _draining = false;
}
