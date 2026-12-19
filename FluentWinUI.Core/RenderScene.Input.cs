namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private RenderNode? _hovered;
    private RenderNode? _pressed;
    private (float X, float Y) _lastPointerPosition;
    private bool _pointerInScene;
    private LayoutBox? _customHover;
    private LayoutBox? _customCapture;
    private bool _hasCursorTargets;

    public RenderNode? Hovered => _hovered;
    public RenderNode? Pressed => _pressed;
    /// <summary>The scene cursor override for the current pointer, or null for the host default.</summary>
    public CursorKind? PointerCursor { get; private set; }
    internal event Action<CursorKind?>? PointerCursorChanged;
    public bool HardwareCardsEnabled { get; private set; }

    public void SetHardwareCardsEnabled(bool enabled)
    {
        if (HardwareCardsEnabled == enabled)
            return;

        HardwareCardsEnabled = enabled;
        CancelPointer();
        if (Focused is { } node && !FocusNode(node))
            ClearFocus();
    }

    public bool MovePointer(float x, float y) => MovePointer(x, y, supportsTooltips: true);

    public bool MovePointer(float x, float y, bool supportsTooltips)
    {
        RememberPointer(x, y);
        _pointerSupportsTooltips = supportsTooltips;
        bool sliding = false;
        if (_pressed is { Control.Kind: ControlKind.Slider } slider)
        {
            AdjustPointerSlider(slider, x);
            if (_customCapture is null)
                return true;
            sliding = true;
        }
        var hit = HitTest(x, y);
        bool changed = hit?.Node != _hovered;
        UpdatePointerTargets(hit, _pressed);
        UpdatePointerTooltip(pointerMoved: true);
        var target = _customCapture ?? _customHover;
        if (_pressed is null || _customCapture is not null)
            changed |= NotifyPointer(target, ElementPointerEventKind.Moved, target?.Node == hit?.Node);
        if (_pointerGesture is { } gesture && _customCapture is { } capture)
            changed |= gesture.Move(x, y, LocalPoint(capture.Bounds, x, y));
        return changed || sliding;
    }

    public bool LeavePointer()
    {
        bool changed = _hovered is not null;
        _pointerInScene = false;
        _hoverTooltipTarget = null;
        if (!_tooltipFromFocus)
            DismissTooltip();
        UpdatePointerTargets(null, _pressed);
        return changed;
    }

    public bool PressPointer(float x, float y)
    {
        RememberPointer(x, y);
        DismissTooltip();
        if (IsPopupOpen && _viewport.Contains(x, y) && !ContainsActivePopup(x, y))
            return DismissPopup();

        var hit = HitTest(x, y);
        _customCapture = hit is { } box && (box.Node.PointerHandler is not null || box.Node.HasGestures) ? hit : null;
        _pointerGesture = hit is { Node.HasGestures: true } gestureTarget
            ? new PointerGesture(gestureTarget.Node, x, y, _clock) : null;
        UpdatePointerTargets(hit, hit?.Node);
        if (hit is { } target)
        {
            FocusNode(target.Node);
            StartRipple(target.Node, x, y);
            AdjustPointerSlider(target.Node, x);
            NotifyPointer(_customCapture, ElementPointerEventKind.Pressed, true);
        }
        return hit is not null || IsPopupOpen;
    }

    public Action? ReleasePointer(float x, float y)
    {
        RememberPointer(x, y);
        var hit = HitTest(x, y);
        var pressed = _pressed;
        var capture = _customCapture;
        var gesture = _pointerGesture;
        _customCapture = null;
        _pointerGesture = null;
        UpdatePointerTargets(hit, null);
        NotifyPointer(capture, ElementPointerEventKind.Released, capture?.Node == hit?.Node);
        if (capture is { } box && gesture?.Release(x, y, LocalPoint(box.Bounds, x, y)) == true)
            return null;
        if (pressed is null || pressed != hit?.Node || (pressed.Control is null && pressed.Click is null))
            return null;
        return pressed.Control is null && !_hasEnabledRules ? pressed.Click : () => ActivateControl(pressed);
    }

    public bool CancelPointer()
    {
        bool changed = _pressed is not null || _hovered is not null || _customCapture is not null;
        var capture = _customCapture;
        var gesture = _pointerGesture;
        _customCapture = null;
        _pointerGesture = null;
        _pointerInScene = false;
        _hoverTooltipTarget = null;
        DismissTooltip();
        UpdatePointerTargets(null, null);
        NotifyPointer(capture, ElementPointerEventKind.Canceled, false);
        gesture?.Cancel();
        return changed;
    }

    private void RememberPointer(float x, float y)
    {
        _lastPointerPosition = (x, y);
        _pointerInScene = true;
    }

    private void UpdatePointerTargets(LayoutBox? hit, RenderNode? pressed)
    {
        var previous = _customHover;
        _customHover = hit?.Node.PointerHandler is null ? null : hit;
        UpdatePointerState(hit?.Node, pressed);
        UpdatePointerCursor(pressed);
        if (previous?.Node == _customHover?.Node)
            return;

        NotifyPointer(previous, ElementPointerEventKind.Exited, false);
        NotifyPointer(_customHover, ElementPointerEventKind.Entered, true);
    }

    private bool NotifyPointer(LayoutBox? target, ElementPointerEventKind kind, bool isOver)
    {
        if (target is not { } box || box.Node.PointerHandler is not { } handler)
            return false;

        var (x, y) = _lastPointerPosition;
        handler(new ElementPointerEvent(kind, LocalPoint(box.Bounds, x, y), isOver) { SceneX = x, SceneY = y });
        return true;
    }

    private void RefreshPointerAfterLayout()
    {
        var (x, y) = _lastPointerPosition;
        var hit = _pointerInScene ? HitTest(x, y) : null;
        LayoutBox? canceled = null;
        if (_customCapture is { } capture)
        {
            _customCapture = null;
            foreach (var box in _boxes)
            {
                if (box.Node != capture.Node)
                    continue;
                var visible = box.Bounds.Intersect(box.ClipBounds ?? _viewport).Intersect(_viewport);
                if (box.IsEnabled && IsInPopupScope(box) && !box.IsHidden && visible.Width > 0 && visible.Height > 0)
                    _customCapture = box;
                break;
            }
            if (_customCapture is null)
                canceled = capture;
        }

        var pressed = canceled is null && _pressed is { } node && IsEnabled(node) && IsAvailable(node) ? node : null;
        var canceledGesture = canceled is null ? null : _pointerGesture;
        if (canceled is not null)
            _pointerGesture = null;
        UpdatePointerTargets(hit, pressed);
        UpdatePointerTooltip(pointerMoved: false);
        NotifyPointer(canceled, ElementPointerEventKind.Canceled, false);
        canceledGesture?.Cancel();
    }

    private void UpdatePointerCursor(RenderNode? pressed)
    {
        var cursor = pressed?.Cursor;
        if (cursor is null && _pointerInScene && _hasCursorTargets)
        {
            var (x, y) = _lastPointerPosition;
            cursor = HitTest(x, y, forCursor: true)?.Node.Cursor;
        }
        if (PointerCursor == cursor)
            return;

        PointerCursor = cursor;
        PointerCursorChanged?.Invoke(cursor);
    }

    private LayoutBox? HitTest(float x, float y, bool includeTooltips = false, bool forCursor = false)
    {
        if (!_viewport.Contains(x, y))
            return null;

        for (int i = _boxes.Count - 1; i >= 0; i--)
        {
            var box = _boxes[i];
            if (box.IsHidden || !IsInPopupScope(box))
                continue;
            var node = box.Node;
            if (box.GpuCard is not null && !HardwareCardsEnabled)
            {
                if (node == box.GpuCard && box.Bounds.Contains(x, y) && (box.ClipBounds?.Contains(x, y) ?? true))
                    return null;
                continue;
            }
            bool cursorTarget = forCursor && (node.TextBox is not null || (box.IsEnabled && node.Cursor is not null));
            if (box.Bounds.Contains(x, y) && (box.ClipBounds?.Contains(x, y) ?? true) &&
                (cursorTarget || node.PointerHandler is not null || node.HasGestures || node.Click is not null ||
                 node.Style.HoverBackground is not null ||
                 node.Style.HoverToken is not null || (node.IsScrollContainer && IsFocusable(box)) ||
                 node.Style.HoverScale != 1 || node.Style.HoverElevation > 0 || node.IsButton ||
                 (includeTooltips && node.TooltipText is not null)) &&
                (node.ContainsPoint?.Invoke(LocalPoint(box.Bounds, x, y)) ?? true))
            {
                return box.IsEnabled ? box : null;
            }
        }

        return null;
    }

    private static ElementPointerPosition LocalPoint(UiRect bounds, float x, float y) =>
        new(x - bounds.X, y - bounds.Y, bounds.Width, bounds.Height);
}
