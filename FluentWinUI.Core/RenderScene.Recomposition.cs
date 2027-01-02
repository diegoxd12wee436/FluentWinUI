namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    /// <summary>Replaces the composition while retaining state for compatible nodes with the same sibling ID.</summary>
    /// <remarks>Copies the supplied roots, leaving the source scene reusable. Explicitly shared State,
    /// editor and scroll objects remain shared. Call Arrange after replacement. Open popups and
    /// active pointer gestures are dismissed; reentrant composition requests run after the transaction.</remarks>
    public void ReplaceComposition(RenderScene composition)
    {
        ArgumentNullException.ThrowIfNull(composition);
        if (ReferenceEquals(this, composition))
            return;

        // The source is reusable, even if it already has an arranged view.
        // Copy mutable mounted state without cloning immutable styles or explicit
        // user-owned State/editor/scroll handles.
        var roots = new List<RenderNode>(composition._roots.Count);
        foreach (var node in composition._roots) roots.Add(node.CopyForMount());
        ChangeComposition(() => ReplaceCompositionCore(roots));
    }

    private void ReplaceCompositionCore(List<RenderNode> roots)
    {
        var focus = _popups.Count == 0 ? Focused : _popups[0].PreviousFocus;
        RenderNode? nextFocus = null;
        Dictionary<RenderNode, VirtualListState>? nextVirtualLists = null;
        MatchChildren(_roots, roots);
        bool wasAttached = !_bindingsDetached;
        SetActionsAttachedCore(false);

        bool pointerInScene = _pointerInScene && _pressed is null && _customCapture is null;
        CancelPointer();
        _pointerInScene = pointerInScene;
        ClearFocus();
        DismissTooltip();
        FinishAnimations();
        bool hadPopups = IsPopupOpen;
        _popups.Clear();
        _virtualLists.Clear();
        if (nextVirtualLists is not null)
            foreach (var (node, state) in nextVirtualLists)
                _virtualLists.Add(node, state);
        RenderNode.InvalidateChildIndex(_roots);
        _roots.Clear();
        _roots.AddRange(roots);
        SetActionsAttachedCore(wasAttached);
        InvalidateInputGeometry();
        // Mounted composition changes invalidate the old arranged/retained frame
        // even if the caller has not arranged the new roots yet.
        LayoutVersion++;
        _regionSafe = null;
        _boxes.Clear();
        // Arrange-time caches own their node keys. Release the old composition
        // now, even when an unmounted scene is never arranged again.
        _visibility.Clear();
        _widthVisibility.Clear();
        _responsiveLayouts.Clear();
        _planes.Clear();
        _groupScopes = null;
        HasCompositingGroups = false;
        FlattenedEditorCompositions = 0;
        _focusAfterFlip = null;
        _orderLayers = false;
        _planesAnimating = _hasPlanes = false;
        _scrollViewports.Clear();
        _scrollbarPaintOrder.Clear();
        _disabledNodes.Clear();
        _nextDisabledNodes.Clear();
        Focused = nextFocus;

        if (hadPopups)
            PopupChanged?.Invoke(this, EventArgs.Empty);

        void MatchChildren(IReadOnlyList<RenderNode> previous, IReadOnlyList<RenderNode> next)
        {
            // Leaves and unchanged sibling order need no lookup table.
            int first = 0;
            while (first < previous.Count && first < next.Count && previous[first].Id == next[first].Id)
            {
                MatchNode(previous[first], next[first]);
                first++;
            }
            if (first == previous.Count || first == next.Count)
                return;

            var byId = new Dictionary<string, RenderNode>(previous.Count - first, StringComparer.Ordinal);
            for (int i = first; i < previous.Count; i++)
                byId.Add(previous[i].Id, previous[i]);
            for (int i = first; i < next.Count; i++)
            {
                var node = next[i];
                if (byId.TryGetValue(node.Id, out var old))
                    MatchNode(old, node);
            }
        }

        void MatchNode(RenderNode old, RenderNode node)
        {
            if (old.Id != node.Id || old.Control?.Kind != node.Control?.Kind || old.IsButton != node.IsButton ||
                old.IsCard != node.IsCard || (old.TextBox is null) != (node.TextBox is null) ||
                old.IsRadioGroup != node.IsRadioGroup || old.IsTabGroup != node.IsTabGroup ||
                (old.VirtualList is null) != (node.VirtualList is null) ||
                (old.ScrollPosition is null) != (node.ScrollPosition is null))
                return;

            if (old == focus)
                nextFocus = node;
            if (old.ScrollAxis == node.ScrollAxis && old.ScrollPosition is { } oldScroll && node.ScrollPosition is { } scroll)
                scroll.Offset = oldScroll.Offset;
            if (old.TextBox is { } oldText && node.TextBox is { } text)
                text.RestoreText(oldText.Text);
            if (old.ChoiceSelection is { } oldGroup && node.ChoiceSelection is { } group)
            {
                int index = Array.FindIndex(group.Options, option => option.Id == oldGroup.Selected.Id);
                if (index >= 0)
                    group.Select(index);
            }
            if (old.Control is { ChoiceSelection: null, IsProgressIndicator: false } oldControl &&
                node.Control is { ChoiceSelection: null } control)
            {
                if (control.DropdownItems is { } labels)
                {
                    int oldIndex = (int)oldControl.Value;
                    int index = oldIndex < labels.Length && labels[oldIndex] == oldControl.SelectedLabel
                        ? oldIndex : Array.IndexOf(labels, oldControl.SelectedLabel);
                    if (index >= 0)
                        control.SetValue(index);
                }
                else if (control.Kind != ControlKind.Checkbox || oldControl.IsChecked is not null || control.IsThreeState)
                    control.SetValue(oldControl.Value);
            }

            if (node.VirtualList is { } list && _virtualLists.TryGetValue(old, out var oldState))
            {
                var state = new VirtualListState();
                state.Position.Offset = oldState.Position.Offset;
                if (list.IsGrid && old.VirtualList is { IsGrid: true } oldList && oldState.GridColumns > 0)
                {
                    state.GridColumns = oldState.GridColumns;
                    state.GridPitch = oldState.GridPitch;
                    int anchor = oldState.AnchorIndex(oldList.ItemCount);
                    if (list.Indices is { } keyed && oldState.Rows.TryGetValue(anchor, out var oldTile) &&
                        keyed.TryGetValue(oldTile.Id, out int mapped)) anchor = mapped;
                    state.GridAnchor = anchor;
                }
                foreach (var (oldIndex, oldRow) in oldState.Rows)
                {
                    int index = oldIndex;
                    if (list.Indices is { } indices && !indices.TryGetValue(oldRow.Id, out index))
                        continue;
                    if (index >= list.ItemCount)
                        continue;
                    var row = list.CreateRow(index);
                    state.AddRow(index, row, list.ValidateRowIds);
                    if (old.VirtualList?.ItemHeight == list.ItemHeight &&
                        oldState.Measures?.TryGetValue(oldIndex, out var m) == true &&
                        row.IsVirtualTextRow && row.Plane is null &&
                        // The fast row layout skips cursor/tooltip registration.
                        row.Cursor is null && row.TooltipText is null && oldRow.Text == row.Text &&
                        oldRow.IntrinsicText == row.IntrinsicText &&
                        oldRow.Layout == row.Layout && oldRow.Style == row.Style && oldRow.IsButton == row.IsButton)
                        (state.Measures ??= [])[index] = m;
                    MatchNode(oldRow, row);
                }
                (nextVirtualLists ??= []).Add(node, state);
            }
            MatchChildren(old.Children, node.Children);
        }
    }
}
