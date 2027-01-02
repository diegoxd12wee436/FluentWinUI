namespace FluentWinUI.Core;

public readonly record struct ElementVisualState(float Hover, float Press);

public sealed partial class RenderScene
{
    private readonly Dictionary<RenderNode, Transition> _transitions = [];
    private RenderNode? _hoveredCard;
    private long _frameTime;

    public bool HasActiveAnimations => HasInteractionAnimations || _hasPaintMotion || _planesAnimating;

    private bool HasInteractionAnimations => _transitions.Count > 0 || _ripple is not null || _toggleAnimations.Count > 0;

    public void AdvanceAnimations()
    {
        if (_planesAnimating) SamplePlanes(_clock.GetTimestamp(), true);
        AdvanceInteractions();
    }

    // The host samples geometry once inside BeginPaintMotionFrame.
    internal void AdvanceInteractions()
    {
        if (!HasInteractionAnimations)
            return;

        _frameTime = _clock.GetTimestamp();
        if (_ripple is { } ripple && Progress(ripple.Start, _frameTime, RippleDuration) >= 1)
            _ripple = null;
        foreach (var (node, motion) in _toggleAnimations)
            if (Progress(motion.Start, _frameTime, ToggleDuration) >= 1)
                _toggleAnimations.Remove(node);
        foreach (var (node, transition) in _transitions)
        {
            if (_clock.GetElapsedTime(transition.Start, _frameTime) >= node.Transition.Duration)
                _transitions.Remove(node);
        }
    }

    public ElementVisualState GetVisualState(RenderNode node) =>
        _transitions.TryGetValue(node, out var transition)
            ? Sample(node, transition, _frameTime)
            : GetTarget(node, _hovered, _pressed, _hoveredCard);

    public void FinishAnimations()
    {
        _transitions.Clear();
        _toggleAnimations.Clear();
        _ripple = null;
        StopPaintMotion();
        FinishStateMotion();
    }

    private bool _sampledStateMotion;

    private void FinishStateMotion()
    {
        if (!_sampledStateMotion) return;
        // A previously painted node may be collapsed now, so the arranged
        // boxes alone cannot cancel its track. Visit mounted roots, popups and
        // realized rows only on this explicit opt-in stop (not every frame).
        foreach (var node in _roots) Finish(node, _clock);
        foreach (var popup in _popups) Finish(popup.Content, _clock);
        foreach (var list in _virtualLists.Values)
            foreach (var row in list.Rows.Values) Finish(row, _clock);
        _sampledStateMotion = false;

        static void Finish(RenderNode node, TimeProvider clock)
        {
            node.Paint?.StateMotion?.Finish(clock);
            foreach (var child in node.Children) Finish(child, clock);
        }
    }

    private void UpdatePointerState(RenderNode? hovered, RenderNode? pressed, RenderNode? card = null)
    {
        var previousHover = _hovered;
        var previousPress = _pressed;
        if (previousHover == hovered && previousPress == pressed)
            return;

        var previousCard = _hoveredCard;
        if (previousHover != hovered)
            _hoveredCard = HardwareCardsEnabled ? card : null;
        _hovered = hovered;
        _pressed = pressed;
        long now = _clock.GetTimestamp();
        Retarget(previousHover, previousHover, previousPress, previousCard, now);
        if (hovered != previousHover)
            Retarget(hovered, previousHover, previousPress, previousCard, now);
        if (previousCard != _hoveredCard)
        {
            if (previousCard != previousHover && previousCard != hovered)
                Retarget(previousCard, previousHover, previousPress, previousCard, now);
            if (_hoveredCard != previousHover && _hoveredCard != hovered)
                Retarget(_hoveredCard, previousHover, previousPress, previousCard, now);
        }
    }

    private void Retarget(RenderNode? node, RenderNode? previousHover, RenderNode? previousPress,
        RenderNode? previousCard, long now)
    {
        if (!_paintMotionEnabled || node is null || node.Transition.Duration == TimeSpan.Zero)
            return;

        var fromTarget = GetTarget(node, previousHover, previousPress, previousCard);
        var to = GetTarget(node, _hovered, _pressed, _hoveredCard);
        if (fromTarget == to)
            return;

        var from = _transitions.TryGetValue(node, out var running)
            ? Sample(node, running, now)
            : fromTarget;
        if (from == to)
            _transitions.Remove(node);
        else
            _transitions[node] = new Transition(from, to, now);
    }

    private static ElementVisualState GetTarget(RenderNode node, RenderNode? hovered, RenderNode? pressed,
        RenderNode? hoveredCard) =>
        node == hovered || node == hoveredCard ? new(1, node == pressed ? 1 : 0) : default;

    private ElementVisualState Sample(RenderNode node, Transition transition, long now)
    {
        var (curve, duration) = node.Transition;
        float progress = (float)(_clock.GetElapsedTime(transition.Start, now).TotalMilliseconds / duration.TotalMilliseconds);
        float eased = curve.Evaluate(progress);
        return new(
            Interpolate(transition.From.Hover, transition.To.Hover, eased),
            Interpolate(transition.From.Press, transition.To.Press, eased));
    }

    private static float Interpolate(float from, float to, float progress) =>
        (float)(from + ((double)to - from) * progress);

    private readonly record struct Transition(ElementVisualState From, ElementVisualState To, long Start);
}
