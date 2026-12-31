using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct VirtualScrollViewport(RenderNode Node, UiRect Bounds, double Offset, double MaximumOffset)
{
    public int OwnerBoxIndex { get; init; }
    public int PaintAfterBoxIndex { get; init; }
    internal long GeometryGeneration { get; init; }
    public UiRect TrackBounds
    {
        get
        {
            float width = Math.Min(12, Bounds.Width);
            return new(Bounds.Right - width, Bounds.Y + 2, width, Math.Max(0, Bounds.Height - 4));
        }
    }

    public UiRect ThumbBounds
    {
        get
        {
            var track = TrackBounds;
            if (MaximumOffset <= 0 || track.Height <= 0)
                return track;

            double fraction = Bounds.Height / (Bounds.Height + MaximumOffset);
            float height = Math.Clamp((float)(track.Height * fraction), Math.Min(20, track.Height), track.Height);
            float y = track.Y + (float)(Math.Clamp(Offset / MaximumOffset, 0, 1) * (track.Height - height));
            return track with { Y = y, Height = height };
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
    public bool ScrollBy(float x, float y, double delta)
    {
        if (!double.IsFinite(delta))
            return false;

        DismissTooltip();
        for (int i = _scrollViewports.Count - 1; i >= 0; i--)
        {
            var viewport = _scrollViewports[i];
            if (!CanScrollAt(viewport, x, y))
                continue;

            if (TryScrollChain(i, delta, byPage: false, out _))
            {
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
            return TryScrollChain(index, delta, byPage: false, out scrolled);
        scrolled = null;
        return false;
    }

    /// <summary>Moves a page in the innermost viewport containing keyboard focus.</summary>
    public bool ScrollFocusedPage(bool forward)
    {
        if (Focused is null)
            return false;
        for (int boxIndex = 0; boxIndex < _boxes.Count; boxIndex++)
        {
            if (_boxes[boxIndex].Node != Focused)
                continue;
            for (int i = _scrollViewports.Count - 1; i >= 0; i--)
            {
                var viewport = _scrollViewports[i];
                if (boxIndex < viewport.OwnerBoxIndex || boxIndex > viewport.PaintAfterBoxIndex)
                    continue;
                if (!TryScrollChain(i, forward ? 1 : -1, byPage: true, out var scrolled))
                    return false;
                Focused = scrolled;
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

    private bool TryScrollChain(int index, double delta, bool byPage, out RenderNode? scrolled)
    {
        var start = _scrollViewports[index];
        for (int i = index; i >= 0; i--)
        {
            var viewport = _scrollViewports[i];
            if (viewport.OwnerBoxIndex > start.OwnerBoxIndex || viewport.PaintAfterBoxIndex < start.PaintAfterBoxIndex)
                continue;

            double distance = byPage ? delta * viewport.Bounds.Height : delta;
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
            !viewport.Bounds.Contains(x, y) || !IsEnabled(viewport.Node) || !IsAvailable(viewport.Node) ||
            !IsInPopupScope(_boxes[viewport.OwnerBoxIndex]))
            return false;

        for (int i = viewport.PaintAfterBoxIndex + 1; i < _boxes.Count; i++)
        {
            var box = _boxes[i];
            if (!box.IsPassiveTopLayer && !box.IsHidden && box.Bounds.Contains(x, y) &&
                (box.ClipBounds is not { } clip || clip.Contains(x, y)) &&
                (box.Node.Click is not null || box.EffectiveOpacity > 0 && CoversScrollViewport(box.Node.Style)))
                return false;
        }
        return true;
    }

    private static bool CoversScrollViewport(ElementStyle style) => style.GradientFill is { } gradient
        ? gradient.Stops.IsOpaque
        : style.Background.Alpha == 255 || style.Gradient is { Start.Alpha: 255, End.Alpha: 255 };

    /// <summary>Sets a viewport's scroll offset in DIPs. Arrange again after a change.</summary>
    public bool ScrollTo(RenderNode list, double offset)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (double.IsNaN(offset) || !IsEnabled(list) || !IsAvailable(list))
            return false;

        if (GetScrollPosition(list) is not { } position)
            return false;

        offset = Math.Clamp(offset, 0, position.MaximumOffset);
        if (position.Offset == offset)
            return false;

        position.Offset = offset;
        UpdatePointerState(_hovered, null);
        return true;
    }

    private ScrollPosition? GetScrollPosition(RenderNode node) =>
        node.ScrollPosition ?? (_virtualLists.TryGetValue(node, out var state) ? state.Position : null);

    private void ArrangeVirtualRows(RenderNode node, VirtualListDefinition definition, UiRect area,
        ITextMeasurer? textMeasurer, UiRect? ancestorClip)
    {
        if (!_virtualLists.TryGetValue(node, out var state))
        {
            state = new VirtualListState();
            _virtualLists.Add(node, state);
        }

        var visible = area.Intersect(ancestorClip ?? _viewport).Intersect(_viewport);
        bool shown = visible.Width > 0 && visible.Height > 0;
        double viewportEnd = shown ? (double)visible.Bottom - area.Y : area.Height;
        var position = state.Position;
        position.MaximumOffset = Math.Max(0, definition.Extent - viewportEnd);
        position.Offset = Math.Min(position.Offset, position.MaximumOffset);
        if (!shown)
        {
            RemoveVirtualRows(state, 0, 0);
            return;
        }

        int viewportIndex = _scrollViewports.Count;
        int ownerIndex = _boxes.Count - 1;
        _scrollViewports.Add(default);
        double first = Math.Floor((position.Offset + visible.Y - area.Y) / definition.ItemHeight);
        double pastLast = Math.Ceiling((position.Offset + (double)visible.Bottom - area.Y) / definition.ItemHeight);
        int start = (int)Math.Clamp(first - OverscanRows, 0, definition.ItemCount);
        int end = (int)Math.Clamp(pastLast + OverscanRows, start, definition.ItemCount);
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

            float y = Position((double)area.Y + (double)i * definition.ItemHeight - position.Offset);
            var rowArea = new UiRect(area.X, y, area.Width, definition.ItemHeight);
            var rowClip = visible.Intersect(rowArea);
            if (state.Measures is { } measures && measures.TryGetValue(i, out var cached) &&
                cached.Version == version && cached.Text == row.Text && cached.Width == area.Width &&
                ReferenceEquals(cached.Measurer, textMeasurer))
            {
                _boxes.Add(new LayoutBox(row, rowArea, cached.Height)
                {
                    LastDescendantIndex = _boxes.Count, ClipBounds = rowClip
                });
                continue;
            }
            // Rows retain their own paint footprint within a slot, including any explicit smaller height.
            var layout = row.Layout;
            double height = layout.Height ?? definition.ItemHeight;
            if (layout.MinimumHeight > 0 || layout.MaximumHeight is not null)
            {
                double margin = (double)layout.Margin.Top + layout.Margin.Bottom;
                height = layout.ConstrainHeight(layout.Height ?? (definition.ItemHeight - margin)) + margin;
            }
            bool aligns = layout.VerticalAlignment is not null;
            int before = _boxes.Count;
            ArrangeNode(row, rowArea, textMeasurer, rowClip, fillWidth: true,
                rowHeight: aligns ? null : (float)Math.Min(height, definition.ItemHeight),
                alignmentHeight: aligns ? definition.ItemHeight : null, containerWidth: area.Width);
            // A simple template occupies the whole slot and its content starts at the slot origin.
            if (version.HasValue && row.IsVirtualTextRow && row.Bindings is null && _boxes.Count == before + 1 && _boxes[before].Bounds == rowArea &&
                row.Cursor is null && row.TooltipText is null && layout.Padding == default &&
                layout.Margin == default && layout.Width is null && layout.HorizontalAlignment is null &&
                !aligns && layout.MaximumWidth is null && layout.Visibility == ElementVisibility.Visible &&
                layout.Opacity == 1 && layout.IsEnabled && layout.ResolveVisibility is null &&
                layout.WidthVisibility is null && layout.ResolveEnabled is null && layout.ResponsiveRules is null)
                (state.Measures ??= [])[i] = new(row.Text, area.Width, _boxes[before].ContentHeight, textMeasurer, version.Value);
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

        internal void AddRow(int index, RenderNode row, bool validateIds)
        {
            if (validateIds && !(RowIds ??= new(StringComparer.Ordinal)).Add(row.Id))
                throw new InvalidOperationException($"A virtual row named '{row.Id}' already exists in this list. Give each row a unique ID.");
            Rows.Add(index, row);
        }
    }
}
