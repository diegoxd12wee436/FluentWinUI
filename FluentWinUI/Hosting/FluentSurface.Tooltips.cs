using Microsoft.UI.Dispatching;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private DispatcherQueueTimer? _tooltipTimer;
    private bool _tooltipWasOpen;

    private void UpdateTooltipTimer()
    {
        _tooltipTimer?.Stop();
        if (_paintVisible && _scene.TooltipDelayRemaining is { } delay)
        {
            if (_tooltipTimer is null)
            {
                _tooltipTimer = DispatcherQueue.CreateTimer();
                _tooltipTimer.IsRepeating = false;
                _tooltipTimer.Tick += OnTooltipTimer;
            }

            _tooltipTimer.Interval = delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(1);
            _tooltipTimer.Start();
        }

        if (_tooltipWasOpen != _scene.IsTooltipOpen)
        {
            _tooltipWasOpen = _scene.IsTooltipOpen;
            InvalidateSceneLayout();
        }
    }

    private void OnTooltipTimer(DispatcherQueueTimer sender, object args)
    {
        if (!_paintVisible)
            return;

        ArrangeScene();
        if (!_scene.AdvanceTooltip())
            UpdateTooltipTimer();
    }
}
