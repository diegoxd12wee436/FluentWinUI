namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private static readonly TimeSpan TooltipDelay = TimeSpan.FromMilliseconds(500);
    private RenderNode? _hoverTooltipTarget;
    private RenderNode? _tooltipTarget;
    private RenderNode? _tooltipContent;
    private long _tooltipStart;
    private bool _tooltipFromFocus;
    private bool _pointerSupportsTooltips;
    private bool _hasTooltipTargets;

    public bool IsTooltipOpen => _tooltipContent is not null;

    /// <summary>The time before a pending tooltip can open, or null if a timer is unnecessary.</summary>
    public TimeSpan? TooltipDelayRemaining => _tooltipTarget is not null && !IsTooltipOpen
        ? TimeSpan.FromTicks(Math.Max(0, (TooltipDelay - _clock.GetElapsedTime(_tooltipStart)).Ticks)) : null;

    /// <summary>Raised when the tooltip timer or visibility changes.</summary>
    public event EventHandler? TooltipChanged;

    /// <summary>Requests contextual help for the element reached through keyboard navigation.</summary>
    public void RequestFocusedTooltip()
    {
        var target = Focused is { TooltipText: not null } ? Focused : null;
        SetTooltipTarget(target, fromFocus: true);
    }

    /// <summary>Opens a pending tooltip when its delay has elapsed. Arrange again to place it.</summary>
    public bool AdvanceTooltip()
    {
        if (TooltipDelayRemaining != TimeSpan.Zero || _tooltipTarget?.TooltipText is not { } text)
            return false;

        if (GetPopupAnchor(_tooltipTarget, requireActiveScope: true) is null)
        {
            DismissTooltip();
            return false;
        }

        _tooltipContent = FluentElement.Panel("tooltip").Text(text).FontSize(13).Padding(10, 3)
            .Background(ThemeColor.SurfaceRaised).TextColor(ThemeColor.Text).Border(ThemeColor.Border).BorderRadius(6)
            .CreateNode();
        TooltipChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Closes the tooltip or cancels a pending one.</summary>
    public bool DismissTooltip() => SetTooltipTarget(null, fromFocus: false);

    private bool SetTooltipTarget(RenderNode? target, bool fromFocus)
    {
        if (target == _tooltipTarget)
        {
            _tooltipFromFocus = fromFocus && target is not null;
            return false;
        }

        _tooltipTarget = target;
        _tooltipContent = null;
        _tooltipFromFocus = fromFocus && target is not null;
        if (target is not null)
            _tooltipStart = _clock.GetTimestamp();
        TooltipChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void UpdatePointerTooltip(bool pointerMoved)
    {
        RenderNode? target = null;
        if (_hasTooltipTargets && _pointerSupportsTooltips && _pointerInScene && _pressed is null && _customCapture is null)
        {
            var (x, y) = _lastPointerPosition;
            if (HitTest(x, y, includeTooltips: true) is { } hit)
            {
                int index = _boxes.FindLastIndex(box => box.Node == hit.Node);
                for (int i = index; i >= 0; i--)
                {
                    var box = _boxes[i];
                    if (box.LastDescendantIndex >= index && box.Node.TooltipText is not null &&
                        IsInPopupScope(box) && IsVisible(box, box.Bounds))
                    {
                        target = box.Node;
                        break;
                    }
                }
            }
        }

        if (target == _hoverTooltipTarget && (!pointerMoved || !_tooltipFromFocus))
            return;

        _hoverTooltipTarget = target;
        if (pointerMoved || !_tooltipFromFocus)
            SetTooltipTarget(target, fromFocus: false);
    }

    private void ArrangeTooltip(ITextMeasurer? textMeasurer)
    {
        if (_tooltipTarget is null)
            return;

        if ((_tooltipFromFocus && Focused != _tooltipTarget) ||
            GetPopupAnchor(_tooltipTarget, requireActiveScope: true) is not { } anchor)
        {
            DismissTooltip();
            return;
        }

        if (_tooltipContent is { } content)
            ArrangeTopLayer(content, anchor, gap: 6, textMeasurer);
    }
}
