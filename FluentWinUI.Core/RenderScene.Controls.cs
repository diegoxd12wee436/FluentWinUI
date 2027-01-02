namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private const double RippleDuration = 320;
    private const double ToggleDuration = 150;
    private readonly Dictionary<RenderNode, (float From, long Start)> _toggleAnimations = [];
    private (RenderNode Node, float X, float Y, long Start)? _ripple;
    private RenderNode? _focused;
    private bool _focusVisual = true;
    /// <summary>Focused element whose keyboard/programmatic indicator is visible.</summary>
    public RenderNode? VisibleFocus => _focusVisual ? Focused : null;
    /// <summary>Changes only the indicator; never changes logical focus or FocusChanged.</summary>
    public bool SetFocusIndicatorVisible(bool visible)
    {
        bool changed = _focusVisual != visible && Focused is not null;
        _focusVisual = visible;
        return changed;
    }

    public RenderNode? Focused
    {
        get => _focused;
        private set
        {
            if (_focused == value)
                return;
            _focused = value;
            FocusChanged?.Invoke();
        }
    }

    /// <summary>Reports when the focused scene element changes or loses focus.</summary>
    public event Action? FocusChanged;

    /// <summary>Reports the control and its previous and current values after a change.</summary>
    public event Action<RenderNode, double, double>? ControlValueChanged;

    public bool IsAvailable(RenderNode node)
    {
        foreach (var box in _boxes)
            if (box.Node == node)
                return IsAvailable(box);
        return false;
    }

    private bool IsAvailable(in LayoutBox box) =>
        box.Node.IsPlaneVisible && !box.IsHidden && (HardwareCardsEnabled || box.GpuCard is null);

    public bool IsInteractive(LayoutBox box) => box.IsEnabled && IsButtonVisible(box);

    public bool IsButtonVisible(LayoutBox box) => IsInPopupScope(box) && box.Node.IsActionable && IsExposed(box, box.Bounds);

    public bool IsTextBoxVisible(LayoutBox box) => IsInPopupScope(box) && box.Node.TextBox is not null && IsExposed(box, box.ContentBounds);

    public bool IsFocusable(LayoutBox box) => TryGetFocusBounds(box, out _);

    private bool TryGetFocusBounds(in LayoutBox box, out UiRect bounds)
    {
        bounds = default;
        if (!box.IsEnabled || box.IsHidden || !box.Node.IsPlaneVisible || !IsInPopupScope(box) ||
            (!HardwareCardsEnabled && box.GpuCard is not null)) return false;
        var node = box.Node;
        if (node.TextBox is null && !node.IsActionable && node.DragSource is null && node.DropTarget is null && !(node.IsScrollContainer &&
            TryGetScrollViewport(node, out var viewport) && viewport.MaximumOffset > 0)) return false;
        bounds = FocusBounds(box);
        return bounds.Width > 0 && bounds.Height > 0 && !IsClippedByPlaneAncestor(box, bounds) && !IsCompletelyCovered(box, bounds);
    }

    private bool IsExposed(in LayoutBox box, UiRect bounds) =>
        IsVisible(box, bounds) && !IsCompletelyCovered(box, VisibleBounds(box, bounds));

    private bool IsVisible(LayoutBox box, UiRect bounds)
    {
        if (box.IsHidden || !box.Node.IsPlaneVisible || (!HardwareCardsEnabled && box.GpuCard is not null))
            return false;
        var visible = VisibleBounds(box, bounds);
        return visible.Width > 0 && visible.Height > 0 && !IsClippedByPlaneAncestor(box, visible);
    }

    private UiRect VisibleBounds(in LayoutBox box, UiRect bounds) =>
        box.Node.HasProjection ? box.ProjectedBounds.Intersect(_viewport) :
        bounds.Intersect(box.ClipBounds ?? _viewport).Intersect(_viewport);

    public bool TryGetInteractiveBox(RenderNode node, out LayoutBox box)
    {
        if (TryGetButtonBox(node, out box) && box.IsEnabled)
            return true;
        box = default;
        return false;
    }

    public bool TryGetButtonBox(RenderNode node, out LayoutBox box)
    {
        foreach (var candidate in _boxes)
        {
            if (candidate.Node == node && IsButtonVisible(candidate))
            {
                box = candidate;
                return true;
            }
        }
        box = default;
        return false;
    }

    public bool TryGetRadioGroupBox(RenderNode node, out LayoutBox box) => TryGetNonInteractiveBox(node, node.IsRadioGroup, out box);

    public bool TryGetTabBox(RenderNode node, out LayoutBox box) =>
        TryGetNonInteractiveBox(node, node.IsTabGroup || node.TabPanelOwner is not null, out box);

    public bool TryGetProgressBox(RenderNode node, out LayoutBox box) =>
        TryGetNonInteractiveBox(node, node.Control?.IsProgressIndicator == true, out box);

    public bool TryGetVisibleBox(RenderNode node, out LayoutBox box) => TryGetNonInteractiveBox(node, true, out box);

    private bool TryGetNonInteractiveBox(RenderNode node, bool eligible, out LayoutBox box)
    {
        if (eligible)
        {
            foreach (var candidate in _boxes)
            {
                if (candidate.Node == node && IsInPopupScope(candidate) && IsExposed(candidate, candidate.Bounds))
                {
                    box = candidate;
                    return true;
                }
            }
        }
        box = default;
        return false;
    }

    public bool FocusNode(RenderNode node) => FocusNodeCore(node, showIndicator: true);

    // Internal revalidation/pointer paths preserve modality.
    internal bool FocusNodeCore(RenderNode node) => FocusNodeCore(node, showIndicator: false);

    private bool FocusNodeCore(RenderNode node, bool showIndicator)
    {
        foreach (var box in _boxes)
        {
            if (box.Node != node || !IsFocusable(box))
                continue;
            // FocusChanged observers must see the correct modality. A nested
            // pointer action may change it again; do not override that on return.
            if (showIndicator) SetFocusIndicatorVisible(true);
            Focused = node;
            return true;
        }
        return false;
    }

    /// <summary>Moves focus and selection within the focused radio group, wrapping at its ends.</summary>
    public bool MoveRadioFocus(bool reverse) => MoveChoiceFocus(ControlKind.Radio, reverse, toEdge: false);

    /// <summary>Moves focus and selection among tabs. Set toEdge to go to the first or last tab.</summary>
    public bool MoveTabFocus(bool reverse, bool toEdge = false) => MoveChoiceFocus(ControlKind.Tab, reverse, toEdge);

    private bool MoveChoiceFocus(ControlKind kind, bool reverse, bool toEdge)
    {
        if (Focused?.Control is not { ChoiceSelection: { } group } control || control.Kind != kind)
            return false;

        SetFocusIndicatorVisible(true);
        int index = control.ChoiceIndex;
        int step = reverse ? -1 : 1;
        int remaining = group.Options.Length - 1;
        if (toEdge)
        {
            index = reverse ? -1 : group.Options.Length;
            step = -step;
            remaining++;
        }

        for (; remaining > 0; remaining--)
        {
            index += step;
            if (index < 0)
                index = group.Options.Length - 1;
            else if (index == group.Options.Length)
                index = 0;

            var option = group.Options[index];
            if (FocusNodeCore(option))
            {
                if (Focused == option && TryGetInteractiveBox(option, out _))
                    SetValue(option, option.Control!, 1);
                break;
            }
        }
        return true;
    }

    public void ClearFocus()
    {
        Focused = null;
        if (_tooltipFromFocus)
            DismissTooltip();
    }

    /// <summary>Raised for a failed scene activation without a local status observer.</summary>
    public event Action<RenderNode, Exception>? ActionFailed;

    internal bool ReportActionFailure(RenderNode source, Exception failure)
    {
        // Resolve observers at completion. Views can subscribe or leave while work is in flight.
        if (ActionFailed is not { } observers) return false;
        foreach (var observer in Delegate.EnumerateInvocationList(observers))
        {
            try { observer(source, failure); }
            catch (Exception error) { System.Diagnostics.Trace.TraceError("ActionFailed observer failed: {0}", error); }
        }
        return true;
    }

    public bool Activate(RenderNode node)
    {
        if (!TryGetInteractiveBox(node, out var box))
            return false;
        DismissTooltip();
        StartRipple(node, box.Bounds.X + box.Bounds.Width / 2, box.Bounds.Y + box.Bounds.Height / 2);
        ActivateControl(node);
        return true;
    }

    public bool SetControlValue(RenderNode node, double value) =>
        double.IsFinite(value) && node.Control is { IsProgressIndicator: false } control &&
        TryGetInteractiveBox(node, out _) && SetValue(node, control, value);

    public (float X, float Y, float Progress)? GetRipple(RenderNode node) =>
        _ripple is { } ripple && ripple.Node == node
            ? (ripple.X, ripple.Y, Progress(ripple.Start, _frameTime, RippleDuration))
            : null;

    public float GetTogglePosition(RenderNode node) => GetTogglePosition(node, _frameTime);

    private float GetTogglePosition(RenderNode node, long now)
    {
        float target = (float)(node.Control?.Value ?? 0);
        return _toggleAnimations.TryGetValue(node, out var motion)
            ? motion.From + (target - motion.From) * AnimationCurve.EaseOut.Evaluate(Progress(motion.Start, now, ToggleDuration))
            : target;
    }

    private void StartRipple(RenderNode node, float x, float y)
    {
        if (_paintMotionEnabled && (node.RippleColor is not null || node.RippleToken is not null))
            _ripple = (node, x, y, _clock.GetTimestamp());
    }

    private void ActivateControl(RenderNode node)
    {
        if (!TryGetInteractiveBox(node, out _))
            return;
        if (node.CanFlip) TryFlip(node);
        if (node.CanDragRotate && node.Click is null) TurnCube(node.Geometry!, FluentKey.Right);
        if (node.Control is { } control)
        {
            switch (control.Kind)
            {
                case ControlKind.Toggle:
                    SetValue(node, control, 1 - control.Value);
                    break;
                case ControlKind.Checkbox:
                    var next = control.IsChecked switch { false => 1, true when control.IsThreeState => 2, _ => 0 };
                    SetValue(node, control, next);
                    break;
                case ControlKind.Radio:
                case ControlKind.Tab:
                    SetValue(node, control, 1);
                    break;
                case ControlKind.Dropdown:
                    ExpandDropdown(node);
                    break;
            }
        }
        if (!TryGetInteractiveBox(node, out _) &&
            !(ActiveDropdown?.Owner == node && IsEnabled(node) && IsAvailable(node)))
            return;
        if (node.AsyncAction is { } action) _ = action.InvokeAsync(node, this);
        else node.Click?.Invoke();
    }

    private bool SetValue(RenderNode node, ElementControl control, double value)
    {
        if (!double.IsFinite(value)) return false;
        if (control.ChoiceSelection is { } group)
        {
            if (value <= .5 || group.SelectedIndex == control.ChoiceIndex)
                return false;

            var previousOption = group.Selected;
            group.Select(control.ChoiceIndex);
            uint selectedRevision = control.ValueRevision;
            AnnounceValue(previousOption, 1, 0, previousOption.Control!.ValueRevision, allowDisabled: true);
            if (AnnounceValue(node, 0, 1, selectedRevision))
                group.NotifyChanged(control.ChoiceIndex);
            return true;
        }

        long now = _clock.GetTimestamp();
        float from = control.Kind == ControlKind.Toggle ? GetTogglePosition(node, now) : 0;
        double previous = control.Value;
        if (!control.SetValue(value))
            return false;
        double current = control.Value;
        uint revision = control.ValueRevision;
        if (!AnnounceValue(node, previous, current, revision))
            return true;
        control.NotifyValueChanged(current);
        if (_paintMotionEnabled && control.Kind == ControlKind.Toggle && control.ValueRevision == revision &&
            IsAvailable(node) && IsEnabled(node))
            _toggleAnimations[node] = (from, now);
        return true;
    }

    // A listener can synchronously validate a value, redirect a radio choice or
    // replace the view. Do not broadcast a superseded state to later listeners
    // (including UI Automation), even when it returned to the same value.
    private bool AnnounceValue(RenderNode node, double previous, double current, uint revision, bool allowDisabled = false)
    {
        int index = -1;
        bool Current()
        {
            if (node.Control!.ValueRevision != revision) return false;
            // A callback may rearrange or replace the scene. Reuse the live slot if
            // the exact node is still there; do not scan all boxes per subscriber.
            var boxes = Boxes;
            if ((uint)index >= (uint)boxes.Length || boxes[index].Node != node)
                index = IndexOfNode(node);
            return index >= 0 && IsAvailable(boxes[index]) && (allowDisabled || boxes[index].IsEnabled);
        }
        if (ControlValueChanged is { } observers)
            foreach (var observer in Delegate.EnumerateInvocationList(observers))
            {
                if (!Current()) return false;
                observer(node, previous, current);
            }
        return Current();
    }

    private void AdjustPointerSlider(RenderNode node, float x)
    {
        if (node.Control is not { Kind: ControlKind.Slider } slider || !TryGetInteractiveBox(node, out var box))
            return;
        double fraction = Math.Clamp(((double)x - box.Bounds.X - 12) / Math.Max(1, (double)box.Bounds.Width - 24), 0, 1);
        SetValue(node, slider, slider.Minimum + fraction * (slider.Maximum - slider.Minimum));
    }

    private float Progress(long start, long now, double duration) =>
        (float)Math.Clamp(_clock.GetElapsedTime(start, now).TotalMilliseconds / duration, 0, 1);
}
