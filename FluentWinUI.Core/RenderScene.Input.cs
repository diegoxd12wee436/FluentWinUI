namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private RenderNode? _hovered;
    private RenderNode? _pressed;
    private (float X, float Y) _lastPointerPosition;
    private bool _pointerInScene;
    private LayoutBox? _customHover;
    // The target used for hit testing can change during a synchronous callback.
    // Only send Exit to a target which actually received Enter.
    private LayoutBox? _notifiedHover;
    private LayoutBox? _customCapture;
    private bool _hasCursorTargets;
    private ulong _pointerDispatchVersion;
    private ulong _pointerInteractionVersion;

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
        InvalidateInputGeometry();
        CancelPointer();
        if (Focused is { } node && !FocusNodeCore(node))
            ClearFocus();
    }

    public bool MovePointer(float x, float y) => MovePointer(x, y, supportsTooltips: true);

    public bool MovePointer(float x, float y, bool supportsTooltips)
    {
        if (_changingComposition || !float.IsFinite(x) || !float.IsFinite(y)) return false;
        ulong dispatch = ++_pointerDispatchVersion;
        RememberPointer(x, y);
        _pointerSupportsTooltips = supportsTooltips;
        bool changed = PlanePointer(x, y, supportsTooltips);
        if (changed) { InvalidateInputGeometry(); RevalidatePlaneFocus(); }
        if (dispatch != _pointerDispatchVersion) return true;
        bool sliding = false;
        if (_pressed is { Control.Kind: ControlKind.Slider } slider)
        {
            if (!slider.TryUnproject(x, y, out float sliderX, out _)) return CancelPointer();
            AdjustPointerSlider(slider, sliderX);
            if (dispatch != _pointerDispatchVersion)
                return true;
            sliding = true;
        }
        var hit = HitTest(x, y);
        changed |= hit?.Node != _hovered;
        UpdatePointerTargets(hit, _pressed);
        if (dispatch != _pointerDispatchVersion) return true;
        UpdatePointerTooltip(pointerMoved: true);
        if (dispatch != _pointerDispatchVersion) return true;
        var target = _customCapture ?? _customHover;
        if (_pressed is null || _customCapture is not null)
            changed |= NotifyPointer(target, ElementPointerEventKind.Moved, target?.Node == _hovered, (x, y));
        // A raw pointer callback may have sent a more recent Move or canceled
        // the interaction. Do not feed the older sample to its gesture.
        if (dispatch != _pointerDispatchVersion) return true;
        if (_pointerGesture.Active && _customCapture is { } capture)
            changed |= _pointerGesture.Move(this, x, y, LocalPoint(capture, x, y));
        return changed || sliding;
    }

    public bool LeavePointer()
    {
        if (_changingComposition) return false;
        ulong dispatch = ++_pointerDispatchVersion;
        bool changed = _hovered is not null;
        _pointerInScene = false;
        bool planeChanged = PlanePointer(0, 0, false);
        changed |= planeChanged;
        if (planeChanged) { InvalidateInputGeometry(); RevalidatePlaneFocus(); }
        if (dispatch != _pointerDispatchVersion) return true;
        _hoverTooltipTarget = null;
        if (!_tooltipFromFocus)
            DismissTooltip();
        if (dispatch != _pointerDispatchVersion) return true;
        UpdatePointerTargets(null, _pressed);
        if (dispatch == _pointerDispatchVersion && _drop is { Keyboard: false } drop) { _drop = drop with { Target = null }; changed = true; }
        return changed;
    }

    public bool PressPointer(float x, float y) => PressPointer(x, y, _pointerSupportsTooltips);

    internal bool PressPointer(float x, float y, bool supportsHover)
    {
        // Recomposition cancels callbacks before clearing the old boxes. An
        // input requested during that transaction cannot target those boxes.
        if (_changingComposition || !float.IsFinite(x) || !float.IsFinite(y)) return false;
        // The scene tracks one pointer interaction, like the host. A second
        // press cannot silently replace a captured gesture before its terminal event.
        if (_pressed is not null || _customCapture is not null || _pointerGesture.Active)
            return false;
        _pointerDispatchVersion++;
        ulong interaction = ++_pointerInteractionVersion;
        SetFocusIndicatorVisible(false);
        RememberPointer(x, y);
        _pointerSupportsTooltips = supportsHover;
        if (_drop is { Keyboard: true }) CancelDropSession();
        DismissTooltip();
        if (interaction != _pointerInteractionVersion) return false;
        if (IsPopupOpen && _viewport.Contains(x, y) && !ContainsActivePopup(x, y))
            return DismissPopup();

        if (PlanePointer(x, y, supportsHover)) { InvalidateInputGeometry(); RevalidatePlaneFocus(); }
        if (interaction != _pointerInteractionVersion) return false;
        var hit = HitTest(x, y);
        UpdatePointerTargets(hit, hit?.Node);
        if (interaction != _pointerInteractionVersion) return false;
        if (hit is { } target)
        {
            FocusNodeCore(target.Node);
            if (interaction != _pointerInteractionVersion || _pressed != target.Node) return false;
            if (!TryGetVisibleBox(target.Node, out var current) || !current.IsEnabled ||
                !target.Node.TryUnproject(x, y, out float planeX, out float planeY))
            {
                CancelPointer();
                return false;
            }
            StartRipple(target.Node, planeX, planeY);
            long arranged = LayoutVersion;
            AdjustPointerSlider(target.Node, planeX);
            if (interaction != _pointerInteractionVersion || _pressed != target.Node) return false;

            // A capture begins only after Enter/focus/value callbacks complete.
            // Otherwise canceling before Pressed would emit Canceled for a raw
            // interaction that never started. Rebind to any new arranged slot.
            if (target.Node.PointerHandler is not null || target.Node.HasGestures)
            {
                if (arranged != LayoutVersion &&
                    (!TryGetVisibleBox(target.Node, out current) || !current.IsEnabled))
                {
                    CancelPointer();
                    return false;
                }
                _customCapture = current;
            }
            _pointerGesture = target.Node.HasGestures
                ? new PointerGesture(target.Node, x, y, _clock, interaction) : default;
            NotifyPointer(_customCapture, ElementPointerEventKind.Pressed, true, (x, y));
            if (interaction != _pointerInteractionVersion) return false;
        }
        return hit is not null || IsPopupOpen;
    }

    public Action? ReleasePointer(float x, float y)
    {
        if (_changingComposition) return null;
        if (!float.IsFinite(x) || !float.IsFinite(y))
        {
            CancelPointer();
            return null;
        }
        _pointerDispatchVersion++;
        ulong interaction = ++_pointerInteractionVersion;
        RememberPointer(x, y);
        if (PlanePointer(x, y, _pointerSupportsTooltips)) { InvalidateInputGeometry(); RevalidatePlaneFocus(); }
        if (interaction != _pointerInteractionVersion) return null;
        var hit = HitTest(x, y);
        var pressed = _pressed;
        var capture = _customCapture;
        var gesture = _pointerGesture;
        _customCapture = null;
        _pointerGesture = default;
        UpdatePointerTargets(hit, null);
        if (interaction != _pointerInteractionVersion)
        {
            NotifyPointer(capture, ElementPointerEventKind.Canceled, false, (x, y));
            gesture.Cancel(this);
            return null;
        }
        NotifyPointer(capture, ElementPointerEventKind.Released, capture?.Node == hit?.Node, (x, y));
        if (interaction != _pointerInteractionVersion)
        {
            gesture.Cancel(this);
            return null;
        }
        if (capture is { } box && gesture.Active)
        {
            if (!(box.Node.DragSource is not null ? CanContinueDrop(box.Node)
                : TryGetVisibleBox(box.Node, out _) && IsEnabled(box.Node)))
            {
                gesture.Cancel(this);
                return null;
            }
            if (gesture.Release(this, x, y, LocalPoint(box, x, y), interaction)) return null;
        }
        if (interaction != _pointerInteractionVersion ||
            pressed is null || pressed != hit?.Node || (pressed.Control is null && pressed.Click is null && !pressed.CanFlip && !pressed.CanDragRotate) ||
            !TryGetInteractiveBox(pressed, out _))
            return null;
        return BindActivation(pressed);
    }

    private System.Runtime.CompilerServices.ConditionalWeakTable<RenderNode, Action>? _activationBindings;
    private Action BindActivation(RenderNode node)
    {
        _activationBindings ??= new();
        if (_activationBindings.TryGetValue(node, out var existing)) return existing;
        Action activation = () => ActivateControl(node);
        _activationBindings.Add(node, activation);
        return activation;
    }

    public bool CancelPointer()
    {
        ulong dispatch = ++_pointerDispatchVersion;
        _pointerInteractionVersion++;
        bool changed = _drop is not null || _pressed is not null || _hovered is not null || _customCapture is not null;
        bool planeChanged = PlanePointer(0, 0, false);
        changed |= planeChanged;
        if (planeChanged) InvalidateInputGeometry();
        var capture = _customCapture;
        var gesture = _pointerGesture;
        var endingDrop = _drop;
        _drop = null;
        var position = _lastPointerPosition;
        _customCapture = null;
        _pointerGesture = default;
        _pointerInScene = false;
        _hoverTooltipTarget = null;
        // Clear ownership before notifying any synchronous callback. A nested
        // input operation may now establish its own state without being erased.
        _customHover = null;
        UpdatePointerState(null, null);
        DismissTooltip();
        if (dispatch == _pointerDispatchVersion)
        {
            UpdatePointerCursor(null);
            ReportPointerHover();
        }
        NotifyPointer(capture, ElementPointerEventKind.Canceled, false, position);
        gesture.Cancel(this);
        endingDrop?.Source.DragSource?.Cancel?.Invoke();
        if (planeChanged && dispatch == _pointerDispatchVersion) RevalidatePlaneFocus();
        return changed || dispatch != _pointerDispatchVersion;
    }

    private void RememberPointer(float x, float y)
    {
        _lastPointerPosition = (x, y);
        _pointerInScene = true;
    }

    private void UpdatePointerTargets(LayoutBox? hit, RenderNode? pressed)
    {
        _customHover = hit?.Node.PointerHandler is null ? null : hit;
        UpdatePointerState(hit?.Node, pressed, hit?.GpuCard);
        UpdatePointerCursor(pressed);
        ReportPointerHover();
    }

    private void ReportPointerHover()
    {
        if (_notifiedHover?.Node == _customHover?.Node)
        {
            _notifiedHover = _customHover;
            return;
        }

        var previous = _notifiedHover;
        _notifiedHover = null;
        NotifyPointer(previous, ElementPointerEventKind.Exited, false);
        // Exit can replace the scene or move the pointer again. That call may
        // already have delivered Enter for the final target; do not repeat it
        // or report an Exit for a target which was never entered.
        if (_notifiedHover is null && _customHover is { } next)
        {
            _notifiedHover = next;
            NotifyPointer(next, ElementPointerEventKind.Entered, true);
        }
    }

    private bool NotifyPointer(LayoutBox? target, ElementPointerEventKind kind, bool isOver,
        (float X, float Y)? position = null)
    {
        if (target is not { } box || box.Node.PointerHandler is not { } handler)
            return false;

        var (x, y) = position ?? _lastPointerPosition;
        handler(new ElementPointerEvent(kind, LocalPoint(box, x, y), isOver) { SceneX = x, SceneY = y });
        return true;
    }

    private RenderNode? _focusAfterFlip;

    partial void RefreshPlaneInput()
    {
        InvalidateInputGeometry();
        if (_pointerInScene || _customCapture is not null || _pressed is not null || _drop is not null)
            RefreshPointerAfterLayout();
        RevalidatePlaneFocus();
    }

    private void RevalidatePlaneFocus()
    {
        if (_focusAfterFlip is { } pending && (Focused != null || FocusNodeCore(pending)))
            _focusAfterFlip = null;
        if (Focused is not { } current || FocusNodeCore(current)) return;
        if (!current.HasProjection) { ClearFocus(); return; }
        if (current.CanFlip && !current.IsPlaneVisible) _focusAfterFlip = current;

        // Transfer focus once when the currently focused face ceases to be visible.
        int index = IndexOfNode(current);
        for (int i = index - 1; i >= 0; --i)
        {
            var owner = _boxes[i];
            if (owner.LastDescendantIndex < index || !owner.Node.CanFlip) continue;
            if (!owner.Node.IsPlaneVisible) _focusAfterFlip = owner.Node;
            if (IsFocusable(owner))
            {
                Focused = owner.Node;
                return;
            }
        }
        ClearFocus();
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
                if (box.IsEnabled && IsInPopupScope(box) &&
                    (IsExposed(box, box.Bounds) || _drop is { Keyboard: false } drop && drop.Source == box.Node && IsAvailable(box)))
                    _customCapture = box;
                break;
            }
            if (_customCapture is null)
                canceled = capture;
        }

        var pressed = canceled is null && _pressed is { } node &&
            (_customCapture?.Node == node || TryGetVisibleBox(node, out var visible) && visible.IsEnabled) ? node : null;
        var canceledGesture = canceled is null ? default : _pointerGesture;
        if (canceled is not null)
            _pointerGesture = default;
        if (canceled is not null || (_pressed is not null && pressed is null))
        {
            _pointerDispatchVersion++;
            _pointerInteractionVersion++;
        }
        ulong dispatch = _pointerDispatchVersion;
        UpdatePointerTargets(hit, pressed);
        if (dispatch == _pointerDispatchVersion)
            UpdatePointerTooltip(pointerMoved: false);
        NotifyPointer(canceled, ElementPointerEventKind.Canceled, false, (x, y));
        canceledGesture.Cancel(this);
        RevalidateDropAfterLayout();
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

    // Conservative bounds in paint order. Keep the exact clip, predicate and blocking rules below.
    private const int HitBlockSize = 32;
    private (float Left, float Top, float Right, float Bottom)[] _hitBlocks = [];
    private int _indexedCount = -1;

    private void InvalidateInputGeometry()
    {
        InvalidateNavigation();
        _indexedCount = -1;
        _coverageDirty = true;
    }

    private void BuildHitBlocks(ReadOnlySpan<LayoutBox> boxes, ReadOnlySpan<int> order)
    {
        int count = (boxes.Length + HitBlockSize - 1) / HitBlockSize;
        if (_hitBlocks.Length < count)
            _hitBlocks = new (float, float, float, float)[count];
        for (int i = 0; i < boxes.Length; i += HitBlockSize)
        {
            var first = boxes[order.IsEmpty ? i : order[i]].ProjectedBounds;
            float left = first.X, top = first.Y, right = first.Right, bottom = first.Bottom;
            int end = Math.Min(i + HitBlockSize, boxes.Length);
            for (int j = i + 1; j < end; j++)
            {
                var b = boxes[order.IsEmpty ? j : order[j]].ProjectedBounds;
                left = Math.Min(left, b.X);
                top = Math.Min(top, b.Y);
                right = Math.Max(right, b.Right);
                bottom = Math.Max(bottom, b.Bottom);
            }
            _hitBlocks[i / HitBlockSize] = (left, top, right, bottom);
        }
        _indexedCount = boxes.Length;
    }

    private LayoutBox? HitTest(float x, float y, bool forCursor = false)
    {
        int index = HitIndex(x, y, forCursor);
        return index >= 0 ? _boxes[index] : null;
    }

    private int HitIndex(float x, float y, bool forCursor = false, bool includeTooltips = false, bool forDrop = false)
    {
        if (!_viewport.Contains(x, y)) return -1;
        var boxes = Boxes;
        var order = ProjectedOrder;
        // A single pointer refresh during scroll should not build a spatial index.
        bool indexed = boxes.Length >= 128 && _indexedCount != -1;
        if (indexed && _indexedCount != boxes.Length) BuildHitBlocks(boxes, order);
        if (_indexedCount == -1) _indexedCount = 0;
        int opaquePlaneAbove = -1, opaqueFlatAbove = -1;
        for (int i = boxes.Length - 1; i >= 0; i--)
        {
            if (indexed && (i == boxes.Length - 1 || (i + 1) % HitBlockSize == 0))
            {
                var block = _hitBlocks[i / HitBlockSize];
                if (x < block.Left || x >= block.Right || y < block.Top || y >= block.Bottom)
                {
                    i -= i % HitBlockSize;
                    continue;
                }
            }
            int index = order.IsEmpty ? i : order[i];
            ref readonly var box = ref boxes[index];
            if (!ContainsPoint(box, x, y) || box.IsHidden || !IsInPopupScope(box)) continue;
            var node = box.Node;
            if (box.GpuCard is not null && !HardwareCardsEnabled)
            {
                if (node == box.GpuCard) return -1;
                continue;
            }
            bool cursorTarget = forCursor && (node.TextBox is not null || (box.IsEnabled && node.Cursor is not null));
            bool candidate = cursorTarget || (forDrop && node.DropTarget is not null) || node.PointerHandler is not null || node.HasGestures || node.Click is not null || node.CanFlip ||
                 node.Style.HoverBackground is not null || node.Style.HoverToken is not null ||
                 (node.IsScrollContainer && IsFocusable(box)) || node.Style.HoverScale != 1 ||
                 node.Style.HoverElevation > 0 || node.IsButton || (includeTooltips && node.TooltipText is not null);
            if (candidate)
            {
                long version = LayoutVersion; ulong dispatch = _pointerDispatchVersion;
                bool customHit = node.ContainsPoint?.Invoke(LocalPoint(box,x,y)) ?? true;
                if (version != LayoutVersion || dispatch != _pointerDispatchVersion) return -1;
                if (customHit)
                {
                    // A parent's own painted descendants are not foreign covers.
                    int last = i + box.LastDescendantIndex - index;
                    return box.IsEnabled && opaquePlaneAbove <= last &&
                        (!(node.HasProjection || forDrop) || opaqueFlatAbove <= last) ? index : -1;
                }
            }
            // Preserve 2D's pass-through behavior between ordinary siblings,
            // but don't hit a projected target through a certified opaque surface.
            if ((_hasPlanes || forDrop) && (node.HasProjection ? opaquePlaneAbove < 0 : opaqueFlatAbove < 0) &&
                IsOpaquePlaneOccluder(box,index,x,y))
            {
                if (node.HasProjection)
                {
                    if (opaquePlaneAbove < 0) opaquePlaneAbove = i;
                }
                else if (opaqueFlatAbove < 0) opaqueFlatAbove = i;
            }
        }

        return -1;
    }

    private bool IsOpaquePlaneOccluder(in LayoutBox box, int sourceIndex, float x, float y)
    {
        return CertifiesOpaquePlaneCover(box, sourceIndex) &&
            (box.Node.UsesCubePicking ? box.Node.ContainsProjected(x,y) :
                box.Node.HasProjection || RenderNode.Inside(box.Bounds,box.Node.Style.Corners,x,y));
    }

    private bool CertifiesOpaquePlaneCover(in LayoutBox box, int sourceIndex)
    {
        var node = box.Node;
        if (box.IsHidden || !node.IsPlaneVisible || box.IsPassiveTopLayer ||
            box.EffectiveOpacity != 1 || node.Paint is not null ||
            (box.GpuCard is not null && !HardwareCardsEnabled) || !node.Transform.IsIdentity) return false;
        var style = node.Style;
        if (style.HoverScale != 1 || style.PressedScale != 1 ||
            (style.HoverToken is { } ht ? Palette[ht] : style.HoverBackground) is { Alpha: < 255 } ||
            (style.PressedToken is { } pt ? Palette[pt] : style.PressedBackground) is { Alpha: < 255 }) return false;
        // A blur can turn opaque fill at the source edge translucent.
        for (var group=box.GroupScope; group is not null; group=group.Parent)
            if (group.Owner.GroupPaint!.Blur>0) return false;
        // A dynamic gradient or custom paint cannot certify opacity cheaply.
        // A fully opaque backdrop tint is also a certified painted occluder.
        // The compact theme material is opaque only in system high contrast.
        bool opaqueBackdrop = style.ThemedGlass ? Palette.IsHighContrast : style.Backdrop.Tint.Alpha == 255;
        bool opaque = opaqueBackdrop || (style.GradientFill is { } gradient
            ? !gradient.HasTokens && gradient.Stops.IsOpaque
            : style.Gradient is { } linear ? linear.Start.Alpha == 255 && linear.End.Alpha == 255
            : (!box.IsEnabled && node.IsButton ? Palette[ThemeColor.Button] :
                style.BackgroundToken is { } bt ? Palette[bt] : style.Background).Alpha == 255);
        if (!opaque) return false;
        // EffectiveOpacity covers fixed layout opacity. A paint-time opacity
        // on any ancestor can also make previously opaque pixels translucent.
        // Conservatively decline such covers without invoking callbacks.
        // Projected scenes precompute this flag. Flat scroll overlays also
        // use the certificate and must check any dynamic opacity ancestors.
        if (_hasDynamicOpacityGroups || !_hasPlanes)
            for (int i = sourceIndex - 1; i >= 0; i--)
                if (_boxes[i].LastDescendantIndex >= sourceIndex &&
                    _boxes[i].Node.Paint is { Opacity: not null } or { OpacityMotion: not null })
                    return false;
        return true;
    }

    private static bool ContainsPoint(in LayoutBox box, float x, float y) =>
        !box.Node.IsPlaneVisible || (box.GroupScope is { } scope && !scope.Contains(x,y)) ? false : box.Node.UsesCubePicking
            ? HitsCube(box.Node.Geometry!, x, y) ||
                box.Node.KeepsCubePlatePicking && box.Node.ContainsProjected(x,y) :
        box.Node.HasProjection ? box.Node.ContainsProjected(x, y) :
        box.Bounds.Contains(x, y) && (box.ClipBounds is not { } clip || clip.Contains(x, y)) &&
        (box.Node.Layout.CircleDiameter is null || RenderNode.Inside(box.Bounds, box.Node.Style.Corners, x, y));

    private static bool HitsCube(PlaneState cube, float x, float y)
    {
        if (!cube.Clipped.Contains(x, y) || cube.Layers is null) return false;
        // The reverse paint-order pass tests descendants first. A face control
        // keeps its input, and empty corners of the layout box pass through.
        foreach (var side in cube.Layers)
            if (side.Node.Plane is { FaceDistance: > 0 } && side.Node.ContainsProjected(x, y))
                return true;
        return false;
    }

    private static ElementPointerPosition LocalPoint(in LayoutBox box, float x, float y)
    {
        var bounds = box.Bounds;
        if (box.Node.HasProjection && !box.Node.TryUnproject(x, y, out x, out y))
            return new(0, 0, bounds.Width, bounds.Height);
        return new(Position((double)x - bounds.X), Position((double)y - bounds.Y), bounds.Width, bounds.Height);
    }
}
