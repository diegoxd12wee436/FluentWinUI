namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private HashSet<RenderNode> _disabledNodes = [];
    private HashSet<RenderNode> _nextDisabledNodes = [];
    private bool _hasEnabledRules, _evaluatingEnabled;
    internal long EnabledVersion { get; private set; }

    /// <summary>Signals a change in the effective enabled state of the arranged elements.</summary>
    public event EventHandler? EnabledStateChanged;

    public bool IsEnabled(RenderNode node) => !_disabledNodes.Contains(node);

    /// <summary>Reevaluates enabled predicates without changing geometry. Returns whether anything changed.</summary>
    public bool RefreshEnabled()
    {
        // A predicate can request a new composition while the current enabled
        // scan holds box indices. Reuse the layout transaction (not teardown):
        // finish sampling before applying such requests in FIFO order.
        if (_evaluatingEnabled || (!_hasEnabledRules && _disabledNodes.Count == 0)) return false;
        bool ownsTransaction = !SceneChangeInProgress;
        bool wasArranging = _arrangingLayout;
        _arrangingLayout = true;
        bool changed;
        try
        {
            changed = UpdateEnabledStates();
            if (changed) ApplyEnabledChanges(refreshPointer: true);
        }
        catch
        {
            if (ownsTransaction)
            {
                _pendingCompositionChanges?.Clear();
                _pendingScrollProgress?.Clear();
            }
            throw;
        }
        finally { _arrangingLayout = wasArranging; }
        if (ownsTransaction) DrainSceneChanges();
        return changed;
    }

    private bool UpdateEnabledStates()
    {
        if (!_hasEnabledRules && _disabledNodes.Count == 0)
            return false;

        _evaluatingEnabled = true;
        try
        {
            _nextDisabledNodes.Clear();
            int disabledThrough = -1;
            for (int i = 0; i < _boxes.Count; i++)
            {
                var box = _boxes[i];
                if (i > disabledThrough && (!box.Node.Layout.IsEnabled || box.Node.Layout.ResolveEnabled?.Invoke() == false))
                    disabledThrough = box.LastDescendantIndex;

                bool enabled = i > disabledThrough;
                if (!enabled)
                    _nextDisabledNodes.Add(box.Node);
                if (box.IsEnabled != enabled)
                    _boxes[i] = box with { IsEnabled = enabled };
            }

            bool changed = !_disabledNodes.SetEquals(_nextDisabledNodes);
            if (changed) EnabledVersion++;
            (_disabledNodes, _nextDisabledNodes) = (_nextDisabledNodes, _disabledNodes);
            return changed;
        }
        catch
        {
            // A user predicate may throw midway through sampling. Preserve
            // the previously published enabled map and keep box flags in sync.
            for (int i = 0; i < _boxes.Count; i++)
            {
                var box = _boxes[i];
                bool enabled = !_disabledNodes.Contains(box.Node);
                if (box.IsEnabled != enabled)
                    _boxes[i] = box with { IsEnabled = enabled };
            }
            throw;
        }
        finally
        {
            _nextDisabledNodes.Clear();
            _evaluatingEnabled = false;
        }
    }

    private void ApplyEnabledChanges(bool refreshPointer)
    {
        InvalidateNavigation();
        if (ActiveDropdown is { } dropdown && !IsEnabled(dropdown.Owner))
            CollapseDropdown(dropdown.Owner);
        if (Focused is { } focused && !IsEnabled(focused))
            ClearFocus();
        else if (refreshPointer && _hasPlanes)
            RevalidatePlaneFocus();
        if (_ripple is { } ripple && !IsEnabled(ripple.Node))
            _ripple = null;
        if (refreshPointer && (_pointerInScene || _customCapture is not null || _pressed is not null || _drop is not null))
            RefreshPointerAfterLayout();
        foreach (var node in _disabledNodes)
            _transitions.Remove(node);
        EnabledStateChanged?.Invoke(this, EventArgs.Empty);
    }
}
