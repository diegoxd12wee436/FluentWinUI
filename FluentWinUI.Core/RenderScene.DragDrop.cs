namespace FluentWinUI.Core;

/// <summary>A lightweight presentation sample, in scene DIPs. It does not participate in hit testing.</summary>
public readonly record struct DragDropPreview(string Label, float X, float Y, bool Accepted);

public sealed partial class RenderScene
{
    private readonly record struct DropSession(RenderNode Source, ulong Token, bool Keyboard,
        float X, float Y, RenderNode? Target);
    private DropSession? _drop;
    private bool _evaluatingDrop;

    public bool IsDragging => _drop is not null;
    public RenderNode? DraggedNode => _drop?.Source;
    public RenderNode? AcceptedDropTarget => _drop?.Target;
    public DragDropPreview? DragPreview => _pointerInScene && _drop is { Keyboard: false, Source.DragSource.Preview: { Length: > 0 } label } d
        ? new(label, d.X, d.Y, d.Target is not null) : null;

    // PointerGesture owns recognition and the capture/release/cancel route. This state
    // owns the data exchange only. Token checks make a stale gesture harmless.
    private bool OwnsDrop(RenderNode node, ulong token) =>
        _drop is { Keyboard: false } current && current.Token == token && current.Source == node;

    private bool CanContinueDrop(RenderNode source)
    {
        // Keeping an ordinary scrolled-off source is safe: it is still mounted.
        // Evicted virtual rows, disabled/hidden nodes and closed popup scope are not.
        if (_bindingsDetached || !IsEnabled(source)) return false;
        int index = IndexOfNode(source);
        return index >= 0 && IsAvailable(_boxes[index]) && IsInPopupScope(_boxes[index]);
    }

    private bool BeginPointerDrop(RenderNode source, ulong token, float x, float y)
    {
        if (OwnsDrop(source, token)) return true;
        if (_drop is not null || token != _pointerInteractionVersion || !CanContinueDrop(source))
            return false;
        _drop = new(source, token, false, x, y, null);
        return true;
    }

    private void CancelDropSession(RenderNode? expected = null, ulong? token = null)
    {
        if (_drop is not { } current || expected is not null && current.Source != expected ||
            token.HasValue && current.Token != token.Value) return;
        _drop = null; // End ownership before user code; callback may mount or start another interaction.
        if (current.Keyboard && CanContinueDrop(current.Source)) FocusNodeCore(current.Source);
        current.Source.DragSource!.Cancel?.Invoke();
    }

    private RenderNode? FindDropAt(float x, float y, RenderNode source)
    {
        int index = HitIndex(x, y, forDrop: true);
        if (index < 0) return null;
        // A text/button inside a drop container is not a separate destination.
        // The deepest registered destination alone owns acceptance and rejection.
        for (int i = index; i >= 0; i--)
        {
            var box = _boxes[i];
            if (box.LastDescendantIndex < index || box.Node.DropTarget is null) continue;
            if (box.Node == source || !box.IsEnabled || !ContainsPoint(box, x, y) || !IsInPopupScope(box)) return null;
            if (i != index && box.Node.ContainsPoint is { } predicate && !predicate(LocalPoint(box,x,y))) return null;
            return box.Node;
        }
        return null;
    }

    private bool AcceptsDrop(RenderNode? target, in DropSession session, ulong dispatch, ulong interaction, long layout)
    {
        if (target?.DropTarget is not { } binding || target == session.Source) return false;
        // Predicates can run application code. Never use a descriptor or stale
        // LayoutBox after callbacks replacing the composition or starting input.
        if (_evaluatingDrop) return false;
        _evaluatingDrop = true;
        bool accepted;
        try { accepted = binding.Accepts(session.Source.DragSource!); }
        finally { _evaluatingDrop = false; }
        return accepted && dispatch == _pointerDispatchVersion && interaction == _pointerInteractionVersion &&
            layout == LayoutVersion && _drop == session && IsEnabled(target) && IsAvailable(target);
    }

    private bool MoveDrop(RenderNode source, ulong token, float x, float y)
    {
        if (_evaluatingDrop) return true;
        if (!BeginPointerDrop(source, token, x, y)) return false;
        if (_drop is not { } old) return false;
        var updated = old with { X = x, Y = y, Target = null };
        _drop = updated;
        ulong dispatch = _pointerDispatchVersion, interaction = _pointerInteractionVersion;
        long layout = LayoutVersion;
        try
        {
            var target = FindDropAt(x, y, source);
            if (dispatch != _pointerDispatchVersion || interaction != _pointerInteractionVersion ||
                layout != LayoutVersion || _drop != updated) return true;
            bool accepted = AcceptsDrop(target, updated, dispatch, interaction, layout);
            if (dispatch == _pointerDispatchVersion && interaction == _pointerInteractionVersion &&
                layout == LayoutVersion && _drop == updated)
                _drop = updated with { Target = accepted ? target : null };
            return old != _drop;
        }
        catch (Exception error)
        {
            // Ending only the payload would leave PointerGesture recognized;
            // its next move could silently recreate a drag after a failed predicate.
            if (OwnsDrop(source, token))
            {
                try { CancelPointer(); }
                catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
            }
            throw;
        }
    }

    private void FinishPointerDrop(RenderNode source, ulong token, float x, float y, ulong interaction)
    {
        // Release can be the first sample past the threshold. Do not create
        // a second gesture or fire any click in that case.
        if (!OwnsDrop(source, token))
        {
            if (_drop is not null || !CanContinueDrop(source) || interaction != _pointerInteractionVersion) return;
            _drop = new(source, token, false, x, y, null);
        }
        FinishDrop(source, token, x, y, keyboard: false);
    }

    private void FinishDrop(RenderNode source, ulong token, float x, float y, bool keyboard)
    {
        if (_drop is not { } session || session.Source != source || session.Token != token) return;
        ulong dispatch = _pointerDispatchVersion, interaction = _pointerInteractionVersion;
        long layout = LayoutVersion;
        RenderNode? destination = null;
        bool commit = false;
        try
        {
            if (CanContinueDrop(source))
            {
                destination = keyboard ? Focused : FindDropAt(x, y, source);
                commit = dispatch == _pointerDispatchVersion && interaction == _pointerInteractionVersion &&
                    layout == LayoutVersion && _drop == session &&
                    (!keyboard || (destination is not null && TryGetVisibleBox(destination, out var box) && box.IsEnabled)) &&
                    AcceptsDrop(destination, session, dispatch, interaction, layout) &&
                    (!keyboard || Focused == destination);
            }
        }
        catch (Exception error)
        {
            if (_drop == session)
            {
                try { CancelDropSession(source, token); }
                catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
            }
            throw;
        }
        if (_drop != session) return;
        if (!commit) { CancelDropSession(source, token); return; }
        _drop = null;
        destination!.DropTarget!.Drop(source.DragSource!);
    }

    private void RevalidateDropAfterLayout()
    {
        if (_drop is not { } current) return;
        if (!CanContinueDrop(current.Source))
            CancelDropSession(current.Source, current.Token);
        else if (!_evaluatingDrop && !current.Keyboard && _customCapture?.Node == current.Source)
            MoveDrop(current.Source, current.Token, current.X, current.Y);
    }

    // No second navigation system: Tab and arrows move the existing focus.
    // Space picks up the focused source, Enter/Space commits on the current
    // focused destination; rejected keyboard drops cancel without activating it.
    private bool HandleDragDropKey(FluentKey key, bool repeat)
    {
        if (key == FluentKey.Escape && _drop is not null)
        {
            if (_drop.Value.Keyboard) CancelDropSession();
            else CancelPointer();
            return true;
        }
        if (key is not (FluentKey.Space or FluentKey.Enter)) return false;
        if (_drop is { } current)
        {
            if (current.Keyboard && !repeat) FinishDrop(current.Source, current.Token, 0, 0, keyboard: true);
            return true;
        }
        if (key != FluentKey.Space || _pressed is not null || _customCapture is not null ||
            Focused is not { DragSource: not null } source || !FocusNodeCore(source) ||
            Focused != source || !CanContinueDrop(source))
            return false;
        SetFocusIndicatorVisible(true);
        if (!repeat) _drop = new(source, ++_pointerInteractionVersion, true, 0, 0, null);
        return true;
    }
}
