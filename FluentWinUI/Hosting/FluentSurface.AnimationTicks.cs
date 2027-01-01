namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private AnimationTicks? _animationTicks;

    private bool HasFrameDemand => _scene.HasActiveAnimations || _pageBackground?.HasActiveAnimations == true ||
        _animationTicks?.HasActive == true;

    internal AnimationTickLease CreateAnimationTick(Action<TimeSpan> advance)
    {
        _animationTicks ??= new AnimationTicks(_motionClock,
            () => FluentHost.VerifyThread(DispatcherQueue), OnAnimationDemandChanged);
        _animationTicks.SetReady(_paintVisible && !_motionClock.Paused && _renderer is not null);
        return _animationTicks.Create(advance);
    }

    private void OnAnimationDemandChanged()
    {
        if (!HasFrameDemand)
            ListenForAnimationFrames(false);
        else if (_paintVisible && !_motionClock.Paused)
            RequestPaintFrame(); // A first external animation starts even on a previously static scene.
    }
}
