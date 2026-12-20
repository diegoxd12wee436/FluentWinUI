using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private AppWindow? _motionWindow;
    private bool _paintVisible;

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
        if (_motionWindow is not null)
            _motionWindow.Changed -= OnMotionWindowChanged;
        var id = root?.ContentIslandEnvironment?.AppWindowId;
        _motionWindow = id is { Value: not 0 } windowId ? AppWindow.GetFromWindowId(windowId) : null;
        if (_motionWindow is not null)
            _motionWindow.Changed += OnMotionWindowChanged;
        UpdatePaintVisibility();
    }

    private void OnMotionWindowChanged(AppWindow sender, AppWindowChangedEventArgs args) => UpdatePaintVisibility();

    private void UpdatePaintVisibility()
    {
        bool visible = _observedXamlRoot?.IsHostVisible == true && _motionWindow?.IsVisible != false &&
            _motionWindow?.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        if (_paintVisible == visible)
            return;

        _paintVisible = visible;
        if (visible)
        {
            ReadMotionPreference();
            if (_textBoxes.Count != 0)
                DispatcherQueue.TryEnqueue(SyncEditorFocus);
            RequestFrame();
        }
        else
        {
            _scene.DismissTooltip();
            _scene.FinishAnimations();
            _pageBackground?.FinishAnimations();
            ListenForAnimationFrames(false);
        }
    }
}
