using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct VirtualScrollViewport(RenderNode Node, UiRect Bounds, double Offset, double MaximumOffset)
{
    public int PaintAfterBoxIndex { get; init; }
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
    private readonly Dictionary<RenderNode, VirtualListState> _virtualLists = [];
    private readonly List<VirtualScrollViewport> _scrollViewports = [];
    private readonly List<VirtualScrollViewport> _scrollbarPaintOrder = [];

    public ReadOnlySpan<VirtualScrollViewport> ScrollViewports => CollectionsMarshal.AsSpan(_scrollViewports);
    public ReadOnlySpan<VirtualScrollViewport> ScrollbarPaintOrder => CollectionsMarshal.AsSpan(_scrollbarPaintOrder);

    /// <summary>Moves the topmost visible list under the given coordinates. Arrange again after a change.</summary>
    public bool ScrollBy(float x, float y, double delta)
    {
        if (!double.IsFinite(delta))
            return false;

        for (int i = _scrollViewports.Count - 1; i >= 0; i--)
        {
            var viewport = _scrollViewports[i];
            if (!CanScrollAt(viewport, x, y))
                continue;

            if (!ScrollTo(viewport.Node, _virtualLists[viewport.Node].Offset + delta))
                return false;

            RememberPointer(x, y);
            return true;
        }

        return false;
    }

    public bool CanScrollAt(VirtualScrollViewport viewport, float x, float y)
    {
        if (!viewport.Bounds.Contains(x, y) || !IsAvailable(viewport.Node))
            return false;

        for (int i = viewport.PaintAfterBoxIndex + 1; i < _boxes.Count; i++)
        {
            var box = _boxes[i];
            if (!box.IsHidden && box.Bounds.Contains(x, y) && (box.ClipBounds is not { } clip || clip.Contains(x, y)) &&
                (box.Node.Click is not null || CoversScrollViewport(box.Node.Style)))
                return false;
        }
        return true;
    }

    private static bool CoversScrollViewport(ElementStyle style) => style.GradientFill is { } gradient
        ? gradient.Stops.IsOpaque
        : style.Background.Alpha == 255 || style.Gradient is { Start.Alpha: 255, End.Alpha: 255 };

    /// <summary>Sets the list's scroll offset in DIPs. Arrange again after a change.</summary>
    public bool ScrollTo(RenderNode list, double offset)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (double.IsNaN(offset) || !IsAvailable(list) || !_virtualLists.TryGetValue(list, out var state))
            return false;

        offset = Math.Clamp(offset, 0, state.MaximumOffset);
        if (state.Offset == offset)
            return false;

        state.Offset = offset;
        UpdatePointerState(_hovered, null);
        return true;
    }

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
        state.MaximumOffset = Math.Max(0, definition.Extent - viewportEnd);
        state.Offset = Math.Min(state.Offset, state.MaximumOffset);
        if (!shown)
        {
            RemoveVirtualRows(state, 0, 0);
            return;
        }

        int viewportIndex = _scrollViewports.Count;
        _scrollViewports.Add(default);
        double first = Math.Floor((state.Offset + visible.Y - area.Y) / definition.ItemHeight);
        double pastLast = Math.Ceiling((state.Offset + (double)visible.Bottom - area.Y) / definition.ItemHeight);
        int start = (int)Math.Clamp(first - OverscanRows, 0, definition.ItemCount);
        int end = (int)Math.Clamp(pastLast + OverscanRows, start, definition.ItemCount);
        RemoveVirtualRows(state, start, end);
        for (int i = start; i < end; i++)
        {
            if (!state.Rows.TryGetValue(i, out var row))
            {
                var item = definition.CreateItem(i) ??
                    throw new InvalidOperationException($"The virtual list '{node.Id}' returned a null row at index {i}.");
                row = item.CreateNode();
                state.Rows.Add(i, row);
            }

            float y = Position((double)area.Y + (double)i * definition.ItemHeight - state.Offset);
            var rowArea = new UiRect(area.X, y, area.Width, definition.ItemHeight);
            // Rows retain their own paint footprint within a slot, including any explicit smaller height.
            var layout = row.Layout;
            double height = layout.Height ?? definition.ItemHeight;
            if (layout.MinimumHeight > 0 || layout.MaximumHeight is not null)
            {
                double margin = (double)layout.Margin.Top + layout.Margin.Bottom;
                height = layout.ConstrainHeight(layout.Height ?? (definition.ItemHeight - margin)) + margin;
            }
            bool aligns = layout.VerticalAlignment is not null;
            ArrangeNode(row, rowArea, textMeasurer, visible.Intersect(rowArea), fillWidth: true,
                rowHeight: aligns ? null : (float)Math.Min(height, definition.ItemHeight),
                alignmentHeight: aligns ? definition.ItemHeight : null, containerWidth: area.Width);
        }

        var viewport = new VirtualScrollViewport(node, visible, state.Offset, state.MaximumOffset)
        {
            PaintAfterBoxIndex = _boxes.Count - 1
        };
        _scrollViewports[viewportIndex] = viewport;
        _scrollbarPaintOrder.Add(viewport);
    }

    private void RemoveVirtualRows(VirtualListState state, int start, int end)
    {
        foreach (var (index, row) in state.Rows)
        {
            if (index >= start && index < end)
                continue;

            state.Rows.Remove(index);
            ForgetVirtualSubtree(row);
        }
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
                ForgetVirtualSubtree(row);
        }

        foreach (var child in node.Children)
            ForgetVirtualSubtree(child);
    }

    private sealed class VirtualListState
    {
        internal readonly Dictionary<int, RenderNode> Rows = [];
        internal double Offset;
        internal double MaximumOffset;
    }
}
