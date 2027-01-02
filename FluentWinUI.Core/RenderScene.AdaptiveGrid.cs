namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private void ReflowVirtualGrid(VirtualListState state, VirtualListDefinition definition,
        VirtualGridMetrics metrics, UiRect area, UiRect visible)
    {
        if (state.GridColumns > 0 && (state.GridColumns != metrics.Columns ||
            state.GridPitch != metrics.RowPitch || state.GridAnchor.HasValue))
        {
            int anchor = state.GridAnchor ?? state.AnchorIndex(definition.ItemCount);
            anchor = Math.Clamp(anchor, 0, Math.Max(0, definition.ItemCount - 1));
            double inset = Math.Min(state.Position.Offset % state.GridPitch, metrics.RowPitch - 1);
            double offset = (anchor / metrics.Columns) * metrics.RowPitch + inset;
            // If the focused tile would disappear after reflow, reveal it using
            // the existing focus identity rather than creating another focus path.
            if (Focused is { } focused)
                foreach (var (index, row) in state.Rows)
                {
                    if (!ContainsFocusedTile(row, focused)) continue;
                    double rowTop = (index / metrics.Columns) * metrics.RowPitch;
                    double rowBottom = rowTop + definition.ItemHeight;
                    double clipTop = (double)visible.Y - area.Y;
                    double clipEnd = (double)visible.Bottom - area.Y;
                    if (rowBottom > offset + clipEnd) offset = rowBottom - clipEnd;
                    if (rowTop < offset + clipTop) offset = rowTop - clipTop;
                    break;
                }
            state.Position.Offset = Math.Max(0, offset);
        }
        state.GridColumns = metrics.Columns;
        state.GridPitch = metrics.RowPitch;
        state.GridAnchor = null;
    }

    private bool ContainsFocusedTile(RenderNode root, RenderNode focused)
    {
        if (root == focused) return true;
        foreach (var child in root.Children)
            if (ContainsFocusedTile(child, focused)) return true;
        if (_virtualLists.TryGetValue(root, out var nested))
            foreach (var child in nested.Rows.Values)
                if (ContainsFocusedTile(child, focused)) return true;
        return false;
    }
}
