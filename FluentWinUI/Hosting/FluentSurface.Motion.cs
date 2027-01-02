using Microsoft.UI.Windowing;
using Microsoft.UI.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private AppWindow? _motionWindow;
    private InputActivationListener? _activation;

    // Both scenes share one monotonic clock. Stop time without losing the
    // current pose or jumping past delayed effects when the window returns.
    private sealed class MotionClock : TimeProvider
    {
        private long? _pausedAt;
        private long _excluded;
        public bool Paused => _pausedAt.HasValue;
        public override long GetTimestamp() => (_pausedAt ?? System.GetTimestamp()) - _excluded;

        public void Pause(bool pause)
        {
            if (pause == Paused) return;
            long now = System.GetTimestamp();
            if (_pausedAt is long start) _excluded += now - start;
            _pausedAt = pause ? now : null;
        }
    }

    private void UpdateMotionClock()
    {
        bool pause = !_paintVisible || (_activation != null && _activation.State != InputActivationState.Activated);
        bool changed = pause != _motionClock.Paused;
        _motionClock.Pause(pause);
        _animationTicks?.SetReady(!pause && _renderer is not null);
        if (!changed) return;
        if (pause) ListenForAnimationFrames(false);
        else RequestFrame();
    }

    private void OnActivationChanged(InputActivationListener sender, InputActivationListenerActivationChangedEventArgs args) =>
        UpdateMotionClock();

    private void DetachActivation()
    {
        if (_activation is null) return;
        _activation.InputActivationChanged -= OnActivationChanged;
        _activation = null;
    }
    private bool _paintVisible;
    private DispatcherQueueTimer? _imageTrim;
    private long _lastHeavyFrame;

    private void ScheduleImageTrim()
    {
        // One delayed check per burst. Static windows do not need a rendering callback.
        if (_renderer is null || _renderer.RasterImageCacheBytes <= ImageTarget) return;
        if (_imageTrim is null)
        {
            _imageTrim = DispatcherQueue.CreateTimer();
            _imageTrim.Interval = TimeSpan.FromSeconds(3);
            _imageTrim.IsRepeating = false;
            _imageTrim.Tick += TrimIdleImages;
        }
        if (!_imageTrim.IsRunning) _imageTrim.Start();
    }

    private long ImageTarget => (_paintVisible ? 8L : 2L) * 1024 * 1024;

    private void TrimIdleImages(DispatcherQueueTimer sender, object args)
    {
        // Protect the last visible working set even if the window has been static.
        long idle = _paintVisible ? Math.Max(1000, Environment.TickCount64 - _lastHeavyFrame + 1) : 1000;
        _renderer?.TrimImageCache(ImageTarget, TimeSpan.FromMilliseconds(idle));
    }

    private void ObserveMotionPreference(bool observe)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            if (observe)
                _uiSettings.AnimationsEnabledChanged += OnAnimationsEnabledChanged;
            else
                _uiSettings.AnimationsEnabledChanged -= OnAnimationsEnabledChanged;
        }
        if (observe)
            ReadMotionPreference();
    }

    private void OnAnimationsEnabledChanged(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args) =>
        DispatcherQueue.TryEnqueue(ReadMotionPreference);

    private void ReadMotionPreference()
    {
        bool enabled = _uiSettings.AnimationsEnabled;
        if (_scene.PaintMotionEnabled == enabled)
            return;

        _scene.PaintMotionEnabled = enabled;
        if (_pageBackground is not null)
            _pageBackground.PaintMotionEnabled = enabled;
        RequestFrame();
    }

    private void ObserveMotionWindow(XamlRoot? root)
    {
        DetachActivation();
        if (_motionWindow is not null)
        {
            _motionWindow.Changed -= OnMotionWindowChanged;
            _motionWindow.Destroying -= OnWindowDestroying;
        }
        var id = root?.ContentIslandEnvironment?.AppWindowId;
        _motionWindow = id is { Value: not 0 } windowId ? AppWindow.GetFromWindowId(windowId) : null;
        if (_motionWindow is not null)
        {
            _activation = InputActivationListener.GetForWindowId(_motionWindow.Id);
            if (_activation != null)
                _activation.InputActivationChanged += OnActivationChanged;
            _motionWindow.Changed += OnMotionWindowChanged;
            _motionWindow.Destroying += OnWindowDestroying;
        }
        UpdatePaintVisibility();
    }

    private void OnWindowDestroying(AppWindow sender, object args)
    {
        _motionClock.Pause(true);
        _animationTicks?.SetReady(false);
        ListenForAnimationFrames(false);
        DetachActivation();
        // Release automation peers and native editors while the XAML tree is still connected.
        // Unloaded also handles navigation without destroying the window.
        ObservePeer(null);
        ClearTextBoxes();
    }

    private void ReleaseHiddenResources()
    {
        if (_renderer is not { } renderer) return;
        renderer.AllowGpuParticles = false;
        renderer.ReleaseAlphaMasks();
    }

    private void OnMotionWindowChanged(AppWindow sender, AppWindowChangedEventArgs args) => UpdatePaintVisibility();

    private void UpdatePaintVisibility()
    {
        bool visible = _observedXamlRoot?.IsHostVisible == true && _motionWindow?.IsVisible != false &&
            _motionWindow?.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        bool changed = _paintVisible != visible;
        _paintVisible = visible;
        UpdateMotionClock();
        if (!changed) return;
        _imageTrim?.Stop();
        if (visible)
        {
            ReadMotionPreference();
            if (_textBoxes.Count != 0)
                DispatcherQueue.TryEnqueue(SyncEditorFocus);
            RequestFrame();
        }
        else
        {
            if (!_paintDeferral.TryDefer(HostPaintWork.ReleaseHiddenResources))
                ReleaseHiddenResources();
            else
                ScheduleDeferredPaintWork();
            ScheduleImageTrim();
            _scene.DismissTooltip();
            ListenForAnimationFrames(false);
        }
    }
}
