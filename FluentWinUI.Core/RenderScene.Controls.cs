namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private const double RippleDuration = 320;
    private const double ToggleDuration = 150;
    private readonly Dictionary<RenderNode, (float From, long Start)> _toggleAnimations = [];
    private (RenderNode Node, float X, float Y, long Start)? _ripple;
    public RenderNode? Focused { get; private set; }

    /// <summary>Reports the control and its previous and current values after a change.</summary>
    public event Action<RenderNode, double, double>? ControlValueChanged;

    public bool IsAvailable(RenderNode node)
    {
        foreach (var box in _boxes)
            if (box.Node == node)
                return !box.IsHidden && (HardwareCardsEnabled || box.GpuCard is null);
        return false;
    }

    public bool IsInteractive(LayoutBox box) => box.IsEnabled && IsButtonVisible(box);

    public bool IsButtonVisible(LayoutBox box) => IsInPopupScope(box) && box.Node.IsButton && IsVisible(box, box.Bounds);

    public bool IsTextBoxVisible(LayoutBox box) => IsInPopupScope(box) && box.Node.TextBox is not null && IsVisible(box, box.ContentBounds);

    public bool IsFocusable(LayoutBox box) =>
        box.IsEnabled && IsInPopupScope(box) && (box.Node.TextBox is not null ? IsTextBoxVisible(box) :
        IsInteractive(box) || (box.Node.IsScrollContainer && IsVisible(box, box.Bounds) &&
            TryGetScrollViewport(box.Node, out var viewport) && viewport.MaximumOffset > 0));

    private bool IsVisible(LayoutBox box, UiRect bounds)
    {
        if (box.IsHidden || (!HardwareCardsEnabled && box.GpuCard is not null))
            return false;
        var visible = bounds.Intersect(box.ClipBounds ?? _viewport).Intersect(_viewport);
        return visible.Width > 0 && visible.Height > 0;
    }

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

    private bool TryGetNonInteractiveBox(RenderNode node, bool eligible, out LayoutBox box)
    {
        if (eligible)
        {
            foreach (var candidate in _boxes)
            {
                if (candidate.Node == node && IsInPopupScope(candidate) && IsVisible(candidate, candidate.Bounds))
                {
                    box = candidate;
                    return true;
                }
            }
        }
        box = default;
        return false;
    }

    public bool FocusNode(RenderNode node)
    {
        foreach (var box in _boxes)
        {
            if (box.Node != node || !IsFocusable(box))
                continue;
            Focused = node;
            return true;
        }
        return false;
    }

    public bool MoveFocus(bool reverse)
    {
        var currentGroup = Focused?.Control?.ChoiceSelection;
        int start = reverse ? _boxes.Count : -1;
        for (int i = 0; Focused is not null && i < _boxes.Count; i++)
        {
            if (_boxes[i].Node == Focused)
            {
                start = i;
                break;
            }
        }
        int step = reverse ? -1 : 1;
        for (int i = start + step; i >= 0 && i < _boxes.Count; i += step)
        {
            var box = _boxes[i];
            var group = box.Node.Control?.ChoiceSelection;
            if ((group is not null && group == currentGroup) || !IsFocusable(box))
                continue;
            Focused = group is not null && TryGetInteractiveBox(group.Selected, out _) ? group.Selected : box.Node;
            return true;
        }
        if (!IsPopupOpen)
            return false;
        if (Focused is not null)
        {
            ClearFocus();
            return MoveFocus(reverse);
        }
        return true; // Tab stays in the popup even when it has no focusable children.
    }

    /// <summary>Moves focus and selection within the focused radio group, wrapping at its ends.</summary>
    public bool MoveRadioFocus(bool reverse) => MoveChoiceFocus(ControlKind.Radio, reverse, toEdge: false);

    /// <summary>Moves focus and selection among tabs. Set toEdge to go to the first or last tab.</summary>
    public bool MoveTabFocus(bool reverse, bool toEdge = false) => MoveChoiceFocus(ControlKind.Tab, reverse, toEdge);

    private bool MoveChoiceFocus(ControlKind kind, bool reverse, bool toEdge)
    {
        if (Focused?.Control is not { ChoiceSelection: { } group } control || control.Kind != kind)
            return false;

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
            if (FocusNode(option))
            {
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
        if (node.RippleColor is not null)
            _ripple = (node, x, y, _clock.GetTimestamp());
    }

    private void ActivateControl(RenderNode node)
    {
        if (!IsEnabled(node))
            return;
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
        node.Click?.Invoke();
    }

    private bool SetValue(RenderNode node, ElementControl control, double value)
    {
        if (control.ChoiceSelection is { } group)
        {
            if (value <= .5 || group.SelectedIndex == control.ChoiceIndex)
                return false;

            var previousOption = group.Selected;
            group.Select(control.ChoiceIndex);
            ControlValueChanged?.Invoke(previousOption, 1, 0);
            ControlValueChanged?.Invoke(node, 0, 1);
            group.NotifyChanged(control.ChoiceIndex);
            return true;
        }

        long now = _clock.GetTimestamp();
        float from = control.Kind == ControlKind.Toggle ? GetTogglePosition(node, now) : 0;
        double previous = control.Value;
        if (!control.SetValue(value))
            return false;
        double current = control.Value;
        ControlValueChanged?.Invoke(node, previous, current);
        control.NotifyValueChanged(current);
        if (control.Kind == ControlKind.Toggle)
            _toggleAnimations[node] = (from, now);
        return true;
    }

    private void AdjustPointerSlider(RenderNode node, float x)
    {
        if (node.Control is not { Kind: ControlKind.Slider } slider || !TryGetInteractiveBox(node, out var box))
            return;
        double fraction = Math.Clamp((x - box.Bounds.X - 12) / Math.Max(1, box.Bounds.Width - 24), 0, 1);
        SetValue(node, slider, slider.Minimum + fraction * (slider.Maximum - slider.Minimum));
    }

    private float Progress(long start, long now, double duration) =>
        (float)Math.Clamp(_clock.GetElapsedTime(start, now).TotalMilliseconds / duration, 0, 1);
}
