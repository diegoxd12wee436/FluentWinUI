namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private HashSet<RenderNode> _disabledNodes = [];
    private HashSet<RenderNode> _nextDisabledNodes = [];
    private bool _hasEnabledRules;
    internal long EnabledVersion { get; private set; }

    /// <summary>Signals a change in the effective enabled state of the arranged elements.</summary>
    public event EventHandler? EnabledStateChanged;

    public bool IsEnabled(RenderNode node) => !_disabledNodes.Contains(node);

    /// <summary>Reevaluates enabled predicates without changing geometry. Returns whether anything changed.</summary>
    public bool RefreshEnabled()
    {
        if (!UpdateEnabledStates())
            return false;

        ApplyEnabledChanges(refreshPointer: true);
        return true;
    }

    private bool UpdateEnabledStates()
    {
        if (!_hasEnabledRules && _disabledNodes.Count == 0)
            return false;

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
        _nextDisabledNodes.Clear();
        return changed;
    }

    private void ApplyEnabledChanges(bool refreshPointer)
    {
        InvalidateNavigation();
        if (ActiveDropdown is { } dropdown && !IsEnabled(dropdown.Owner))
            DismissPopup();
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
