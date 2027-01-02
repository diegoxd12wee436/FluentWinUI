using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct VirtualScrollViewport(RenderNode Node, UiRect Bounds, double Offset, double MaximumOffset)
{
    public ScrollAxis Axis => Node?.ScrollAxis ?? ScrollAxis.Vertical;
    public int OwnerBoxIndex { get; init; }
    public int PaintAfterBoxIndex { get; init; }
    internal long GeometryGeneration { get; init; }
    public UiRect TrackBounds
    {
        get
        {
            if (Axis == ScrollAxis.Horizontal)
            {
                float height = Math.Min(12, Bounds.Height);
                return new(Bounds.X + 2, Bounds.Bottom - height, Math.Max(0, Bounds.Width - 4), height);
            }
            float width = Math.Min(12, Bounds.Width);
            return new(Bounds.Right - width, Bounds.Y + 2, width, Math.Max(0, Bounds.Height - 4));
        }
    }

    public UiRect ThumbBounds
    {
        get
        {
            var track = TrackBounds;
            bool horizontal = Axis == ScrollAxis.Horizontal;
            float length = horizontal ? track.Width : track.Height;
            if (MaximumOffset <= 0 || length <= 0) return track;
            float view = horizontal ? Bounds.Width : Bounds.Height;
            float size = Math.Clamp((float)(length * (view / (view + MaximumOffset))), Math.Min(20, length), length);
            float travel = (float)(Math.Clamp(Offset / MaximumOffset, 0, 1) * (length - size));
            return horizontal ? track with { X = track.X + travel, Width = size }
                : track with { Y = track.Y + travel, Height = size };
        }
    }
}

public sealed partial class RenderScene
{
    private const int OverscanRows = 1;
    private long _scrollGeometryGeneration;
    private readonly Dictionary<RenderNode, VirtualListState> _virtualLists = [];
    private readonly List<VirtualScrollViewport> _scrollViewports = [];
    private readonly List<VirtualScrollViewport> _scrollbarPaintOrder = [];

    public ReadOnlySpan<VirtualScrollViewport> ScrollViewports => CollectionsMarshal.AsSpan(_scrollViewports);
    public ReadOnlySpan<VirtualScrollViewport> ScrollbarPaintOrder => CollectionsMarshal.AsSpan(_scrollbarPaintOrder);

    /// <summary>Scrolls the topmost viewport under the pointer, or an ancestor at its limit.</summary>
    public bool ScrollBy(float x, float y, double delta) => ScrollBy(x, y, delta, ScrollAxis.Vertical);

    /// <summary>Routes an axis-specific wheel delta to the innermost eligible ancestor.</summary>
    public bool ScrollBy(float x, float y, double delta, ScrollAxis axis)
    {
        if (_changingComposition || !double.IsFinite(delta))
            return false;

        ulong dispatch = _pointerDispatchVersion;
        DismissTooltip();
        if (dispatch != _pointerDispatchVersion) return false;
        for (int i = _scrollViewports.Count - 1; i >= 0; i--)
        {
            var viewport = _scrollViewports[i];
            if (!CanScrollAt(viewport, x, y))
                continue;

            if (TryScrollChain(i, delta, byPage: false, out _, axis))
            {
                // ScrollTo can cancel capture and invoke synchronous handlers.
                // A newer pointer dispatch must keep its own coordinates.
                if (_pointerDispatchVersion == dispatch + 1)
                    RememberPointer(x, y);
                return true;
            }
            return false;
        }

        return false;
    }

    /// <summary>Scrolls a captured viewport or passes the gesture to a containing viewport.</summary>
    public bool ScrollFrom(RenderNode node, double delta, out RenderNode? scrolled)
    {
        ArgumentNullException.ThrowIfNull(node);
        int index = FindScrollViewport(node);
        if (index >= 0 && double.IsFinite(delta) && IsEnabled(node) && IsInPopupScope(_boxes[_scrollViewports[index].OwnerBoxIndex]))
            return TryScrollChain(index, delta, byPage: false, out scrolled, node.ScrollAxis);
        scrolled = null;
        return false;
    }

    // Touch deltas are different for each plane in a nested scroll chain.
    internal bool ScrollDragFrom(RenderNode node, float fromX, float fromY, float x, float y, out RenderNode? scrolled, ScrollAxis? lockedAxis = null)
    {
        int index = FindScrollViewport(node);
        if (index >= 0 && IsEnabled(node) && IsAvailable(node) &&
            IsInPopupScope(_boxes[_scrollViewports[index].OwnerBoxIndex]))
            return TryScrollChain(index, 0, false, out scrolled, lockedAxis, (fromX, fromY, x, y));
        scrolled = null;
        return false;
    }

    /// <summary>Moves a page in the innermost viewport containing keyboard focus.</summary>
    public bool ScrollFocusedPage(bool forward)
    {
        if (_changingComposition || Focused is not { } previousFocus)
            return false;
        SetFocusIndicatorVisible(true);
        ulong expected = _pointerInteractionVersion + 1;
        for (int boxIndex = 0; boxIndex < _boxes.Count; boxIndex++)
        {
            if (_boxes[boxIndex].Node != previousFocus)
                continue;
            for (int i = _scrollViewports.Count - 1; i >= 0; i--)
            {
                var viewport = _scrollViewports[i];
                if (boxIndex < viewport.OwnerBoxIndex || boxIndex > viewport.PaintAfterBoxIndex)
                    continue;
                if (!TryScrollChain(i, forward ? 1 : -1, byPage: true, out var scrolled, viewport.Axis))
                    return false;
                // A cancellation handler may have mounted another page or
                // started a new interaction. Never focus its stale scroll owner.
                if (_pointerInteractionVersion == expected && Focused == previousFocus && scrolled is not null)
                    FocusNodeCore(scrolled);
                return true;
            }
            break;
        }
        return false;
    }

    public bool TryGetScrollViewport(RenderNode node, out VirtualScrollViewport viewport)
    {
        int index = FindScrollViewport(node);
        if (index >= 0 && IsAvailable(node) && IsInPopupScope(_boxes[_scrollViewports[index].OwnerBoxIndex]))
        {
            viewport = _scrollViewports[index];
            return true;
        }
        viewport = default;
        return false;
    }

    private int FindScrollViewport(RenderNode node)
    {
        for (int i = _scrollViewports.Count - 1; i >= 0; i--)
            if (_scrollViewports[i].Node == node)
                return i;
        return -1;
    }

    private bool TryScrollChain(int index, double delta, bool byPage, out RenderNode? scrolled,
        ScrollAxis? axis, (float FromX, float FromY, float X, float Y)? touch = null)
    {
        var start = _scrollViewports[index];
        for (int i = index; i >= 0; i--)
        {
            var viewport = _scrollViewports[i];
            if (viewport.OwnerBoxIndex > start.OwnerBoxIndex || viewport.PaintAfterBoxIndex < start.PaintAfterBoxIndex)
                continue;

            bool horizontal = viewport.Axis == ScrollAxis.Horizontal;
            if (axis.HasValue && viewport.Axis != axis.Value) continue;
            double distance = byPage ? delta * (horizontal ? viewport.Bounds.Width : viewport.Bounds.Height) : delta;
            if (touch is { } drag)
            {
                if (!viewport.Node.TryUnproject(drag.FromX, drag.FromY, out float fromX, out float fromY) ||
                    !viewport.Node.TryUnproject(drag.X, drag.Y, out float toX, out float toY)) continue;
                double dx = (double)fromX - toX, dy = (double)fromY - toY;
                if (!axis.HasValue && horizontal != (Math.Abs(dx) > Math.Abs(dy))) continue;
                distance = horizontal ? dx : dy;
            }
            if (GetScrollPosition(viewport.Node) is { } position &&
                ScrollTo(viewport.Node, position.Offset + distance))
            {
                scrolled = viewport.Node;
                return true;
            }
        }
        scrolled = null;
        return false;
    }

    /// <summary>Tests an arranged scroll viewport. A snapshot from a previous layout is no longer current.</summary>
    public bool CanScrollAt(VirtualScrollViewport viewport, float x, float y)
    {
        if (viewport.GeometryGeneration != _scrollGeometryGeneration ||
            (uint)viewport.OwnerBoxIndex >= (uint)_boxes.Count ||
            (uint)viewport.PaintAfterBoxIndex >= (uint)_boxes.Count ||
            viewport.PaintAfterBoxIndex < viewport.OwnerBoxIndex ||
            _boxes[viewport.OwnerBoxIndex].Node != viewport.Node ||
            (_boxes[viewport.OwnerBoxIndex].GroupScope is { } group && !group.Contains(x,y)) ||
            !viewport.Node.TryUnproject(x, y, out float planeX, out float planeY) ||
            !viewport.Bounds.Contains(planeX, planeY) ||
            (viewport.Node.Geometry is not null && !viewport.Node.ContainsProjected(x, y)) ||
            !IsEnabled(viewport.Node) || !IsAvailable(viewport.Node) ||
            !IsInPopupScope(_boxes[viewport.OwnerBoxIndex]))
            return false;

        var order = ProjectedOrder;
        // A reordered subtree remains contiguous in paint order, but its last child can change.
        int after = viewport.PaintAfterBoxIndex;
        if (!order.IsEmpty)
            after = order.IndexOf(viewport.OwnerBoxIndex) + viewport.PaintAfterBoxIndex - viewport.OwnerBoxIndex;
        for (int i = after + 1; i < _boxes.Count; i++)
        {
            int sourceIndex = order.IsEmpty ? i : order[i];
            var box = _boxes[sourceIndex];
            if (!box.IsPassiveTopLayer && !box.IsHidden && IsInPopupScope(box) && ContainsPoint(box, x, y) &&
                (box.Node.Click is not null || box.Node.CanFlip || IsOpaquePlaneOccluder(box, sourceIndex, x, y)))
                return false;
        }
        return true;
    }

    /// <summary>Sets a viewport's scroll offset in DIPs. Arrange again after a change.</summary>
    public bool ScrollTo(RenderNode list, double offset)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (_changingComposition || double.IsNaN(offset) || !IsEnabled(list) || !IsAvailable(list))
            return false;

        if (GetScrollPosition(list) is not { } position)
            return false;

        offset = Math.Clamp(offset, 0, position.MaximumOffset);
        if (position.Offset == offset)
            return false;

        position.Offset = offset;
        // A successful scroll invalidates a press, as before, but must also
        // terminate its raw capture and gesture through the same cancel path.
        if (_drop is { Keyboard: false })
        {
            // An active data drag survives wheel scrolling while its source remains mounted.
            // The next layout checks eviction and resolves the destination again.
            _pointerDispatchVersion++;
        }
        else if (_pressed is not null || _customCapture is not null || _pointerGesture.Active)
        {
            bool wasInScene = _pointerInScene;
            var (x, y) = _lastPointerPosition;
            ulong expected = _pointerDispatchVersion + 1;
            CancelPointer();
            // Arrange can re-hit the new content under a stationary pointer.
            // Do not overwrite a reentrant callback's more recent input.
            if (wasInScene && _pointerDispatchVersion == expected)
                RememberPointer(x, y);
        }
        else
        {
            // Release snapshots its capture before running callbacks. Even
            // without active fields, an effective scroll supersedes that
            // pending click or swipe. A no-op returned earlier and does not.
            _pointerDispatchVersion++;
            _pointerInteractionVersion++;
        }
        // User bindings can reenter. Publish only after capture/version bookkeeping.
        if (list.UsesSharedScrollPosition) position.PublishProgress();
        return true;
    }

    private ScrollPosition? GetScrollPosition(RenderNode node) =>
        node.ScrollPosition ?? (_virtualLists.TryGetValue(node, out var state) ? state.Position : null);

    private void ArrangeVirtualRows(RenderNode node, VirtualListDefinition definition, VirtualGridMetrics metrics, UiRect area,
        ITextMeasurer? textMeasurer, UiRect? ancestorClip)
    {
        if (!_virtualLists.TryGetValue(node, out var state))
        {
            state = new VirtualListState();
            _virtualLists.Add(node, state);
        }

        // Preserve the local slot until the owner and ancestor clips can be projected.
        var visible = _localScrollCoordinates ? area : area.Intersect(ancestorClip ?? _viewport).Intersect(_viewport);
        bool shown = visible.Width > 0 && visible.Height > 0;
        double viewportEnd = shown ? (double)visible.Bottom - area.Y : area.Height;
        var position = state.Position;
        if (definition.IsGrid && shown)
        {
            // Bound the possible visible window before remapping the retained
            // anchor. A rejected giant viewport cannot corrupt a valid scroll.
            double upperRows = Math.Ceiling(visible.Height / metrics.RowPitch) + 1 + 2 * OverscanRows;
            if (Math.Min(definition.ItemCount, upperRows * metrics.Columns) > GridCell.MaximumTracks)
                throw new InvalidOperationException($"VirtualGrid viewport needs more than {GridCell.MaximumTracks} tiles; increase tile size or constrain the viewport.");
            ReflowVirtualGrid(state, definition, metrics, area, visible);
        }
        position.MaximumOffset = Math.Max(0, metrics.Extent - viewportEnd);
        position.Offset = Math.Min(position.Offset, position.MaximumOffset);
        if (!shown)
        {
            RemoveVirtualRows(state, 0, 0);
            return;
        }

        int viewportIndex = _scrollViewports.Count;
        int ownerIndex = _boxes.Count - 1;
        _scrollViewports.Add(default);
        double first = Math.Floor((position.Offset + visible.Y - area.Y) / metrics.RowPitch);
        double pastLast = Math.Ceiling((position.Offset + (double)visible.Bottom - area.Y) / metrics.RowPitch);
        int start = metrics.Start(first - OverscanRows, definition.ItemCount);
        int end = Math.Max(start, metrics.Start(pastLast + OverscanRows, definition.ItemCount));
        RemoveVirtualRows(state, start, end);
        long? version = textMeasurer is null ? 0 : textMeasurer.MeasurementVersion;
        for (int i = start; i < end; i++)
        {
            if (!state.Rows.TryGetValue(i, out var row))
            {
                row = definition.CreateRow(i);
                state.AddRow(i, row, definition.ValidateRowIds);
                row.SetActionsAttached(!_bindingsDetached);
            }

            // Realized rows are not part of Children, so propagate the plane
            // explicitly before arranging/caching their geometry.
            row.InPlaneGroup |= node.InPlaneGroup;
            int rowIndex = definition.IsGrid ? i / metrics.Columns : i;
            float y = Position((double)area.Y + rowIndex * metrics.RowPitch - position.Offset);
            float x = definition.IsGrid
                ? Position((double)area.X + (i % metrics.Columns) * ((double)metrics.TileWidth + metrics.Gap))
                : area.X;
            var rowArea = new UiRect(x, y, metrics.TileWidth, definition.ItemHeight);
            var rowClip = visible.Intersect(rowArea);
            // Keep the slot clip on the opt-in projection state: 2D LayoutBox
            // stays unchanged in size and in the fast retained-row path.
            if (node.InPlaneGroup || definition.IsGrid && (row.Plane is not null || row.SharesChildDepth))
                (row.Geometry ??= new(row)).SlotClip = rowClip;
            if (row.Plane is null && state.Measures is { } measures && measures.TryGetValue(i, out var cached) &&
                cached.Version == version && cached.Text == row.Text && cached.Width == rowArea.Width &&
                ReferenceEquals(cached.Measurer, textMeasurer))
            {
                _boxes.Add(new LayoutBox(row, rowArea, cached.Height)
                {
                    LastDescendantIndex = _boxes.Count, ClipBounds = rowClip,
                    PopupRoot = _arrangingPopup,
                    IsPassiveTopLayer = _arrangingPopup is not null && _arrangingPopup == _tooltipContent
                });
                continue;
            }
            // Rows retain their own paint footprint within a slot, including any explicit smaller height.
            var layout = row.Layout;
            // ArrangeNode expects an OUTER slot and subtracts margins itself.
            // An explicit Height describes the painted box, not that outer slot.
            double outerHeight = definition.ItemHeight;
            if (layout.Height is { } requested)
            {
                double margin = (double)layout.Margin.Top + layout.Margin.Bottom;
                outerHeight = Math.Min(outerHeight, layout.ConstrainHeight(requested) + margin);
            }
            bool aligns = layout.VerticalAlignment is not null;
            int before = _boxes.Count;
            ArrangeNode(row, rowArea, textMeasurer, rowClip, fillWidth: true,
                rowHeight: aligns ? null : (float)outerHeight,
                alignmentHeight: aligns ? definition.ItemHeight : null, containerWidth: area.Width);
            // A simple template occupies the whole slot and its content starts at the slot origin.
            if (version.HasValue && row.Plane is null && row.IsVirtualTextRow && row.Bindings is null && _boxes.Count == before + 1 && _boxes[before].Bounds == rowArea &&
                row.Cursor is null && row.TooltipText is null && layout.Padding == default &&
                layout.Margin == default && layout.Width is null && layout.HorizontalAlignment is null &&
                !aligns && layout.MaximumWidth is null && layout.Visibility == ElementVisibility.Visible &&
                layout.Opacity == 1 && layout.IsEnabled && layout.ResolveVisibility is null &&
                layout.WidthVisibility is null && layout.ResolveEnabled is null && layout.ResponsiveRules is null)
                (state.Measures ??= [])[i] = new(row.Text, rowArea.Width, _boxes[before].ContentHeight, textMeasurer, version.Value);
        }

        RegisterScrollViewport(viewportIndex, new(node, visible, position.Offset, position.MaximumOffset)
        {
            OwnerBoxIndex = ownerIndex,
            PaintAfterBoxIndex = _boxes.Count - 1
        });
    }

    private void RegisterScrollViewport(int index, VirtualScrollViewport viewport)
    {
        viewport = viewport with { GeometryGeneration = _scrollGeometryGeneration };
        _scrollViewports[index] = viewport;
        _scrollbarPaintOrder.Add(viewport);
    }

    private void RemoveVirtualRows(VirtualListState state, int start, int end)
    {
        foreach (var (index, row) in state.Rows)
        {
            if (index >= start && index < end)
                continue;

            state.Rows.Remove(index);
            state.RowIds?.Remove(row.Id);
            state.Measures?.Remove(index);
            DetachSubtree(row);
        }
    }

    // A virtual row is not in its owner's Children array. Detach the complete
    // subtree, including realized rows of any nested lists.
    private void DetachSubtree(RenderNode node)
    {
        node.SetActionsAttached(false);
        ForgetVirtualSubtree(node);
    }

    private void ForgetVirtualSubtree(RenderNode node)
    {
        if (_hovered == node)
            _hovered = null;
        if (_pressed == node)
            _pressed = null;

        _transitions.Remove(node);
        _toggleAnimations.Remove(node);
        if (_ripple?.Node == node)
            _ripple = null;
        if (Focused == node)
            ClearFocus();
        if (_virtualLists.Remove(node, out var state))
        {
            foreach (var row in state.Rows.Values)
                DetachSubtree(row);
        }

        foreach (var child in node.Children)
            ForgetVirtualSubtree(child);
    }

    private sealed class VirtualListState
    {
        internal readonly record struct Measure(string Text, float Width, float Height, ITextMeasurer? Measurer, long Version);
        internal Dictionary<int, Measure>? Measures;
        internal readonly Dictionary<int, RenderNode> Rows = [];
        internal HashSet<string>? RowIds;
        internal readonly ScrollPosition Position = new();
        internal int GridColumns;
        internal double GridPitch;
        internal int? GridAnchor;
        internal int AnchorIndex(int itemCount) => GridColumns == 0 ? 0 :
            (int)Math.Clamp(Math.Floor(Position.Offset / GridPitch) * GridColumns, 0, Math.Max(0, itemCount - 1));

        internal void AddRow(int index, RenderNode row, bool validateIds)
        {
            if (validateIds && !(RowIds ??= new(StringComparer.Ordinal)).Add(row.Id))
                throw new InvalidOperationException($"A virtual row named '{row.Id}' already exists in this list. Give each row a unique ID.");
            Rows.Add(index, row);
        }
    }
}
