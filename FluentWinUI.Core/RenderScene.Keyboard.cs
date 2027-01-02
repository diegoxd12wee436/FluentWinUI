namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    /// <summary>Handles Enter and Space after custom key handlers, suppressing automatic repeats.</summary>
    public bool ActivateFocused(FluentKey key, bool repeat = false)
    {
        if (HandleDragDropKey(key, repeat)) return true;
        if (key is not (FluentKey.Enter or FluentKey.Space) || Focused is not { } node) return false;
        SetFocusIndicatorVisible(true);
        return repeat || Activate(node);
    }

    /// <summary>Runs the focused element's handler, if it registered the key.</summary>
    public bool HandleKey(FluentKey key, bool repeat = false)
    {
        if (HandleDragDropKey(key, repeat)) return true;
        if (Focused is { CanDragRotate: true } cube &&
            key is FluentKey.Left or FluentKey.Right or FluentKey.Up or FluentKey.Down or FluentKey.Home &&
            cube.KeyHandlers?.ContainsKey(key) != true)
        {
            if (!FocusNodeCore(cube)) return false;
            SetFocusIndicatorVisible(true);
            TurnCube(cube.Geometry!, key);
            return true;
        }
        if (Focused is not { KeyHandlers: { } handlers } node || !node.IsPlaneVisible ||
            !IsEnabled(node) || !handlers.TryGetValue(key, out var action))
            return false;
        // A retained logical target may have no current arranged box yet,
        // or may now be clipped/covered. Match keyboard activation eligibility.
        if (!FocusNodeCore(node)) return false;
        SetFocusIndicatorVisible(true);
        if (!repeat || key is not (FluentKey.Enter or FluentKey.Space or FluentKey.Escape))
            action();
        return true;
    }

    // The sorted order is stable only for static tab indices without choice groups.
    private readonly List<TabStop> _stops = [];
    private HashSet<ChoiceSelection>? _groups;
    private bool _stableOrder, _resolvingTabIndex;
    private ulong _navigationVersion;
    private int _lastStop = -1;
    private readonly List<(int Index, UiRect Bounds)> _spatial = [];

    private void InvalidateNavigation()
    {
        _navigationVersion++;
        _stableOrder = false;
        _stops.Clear();
        _groups?.Clear();
        _spatial.Clear();
        _lastStop = -1;
    }

    public bool MoveFocus(bool reverse)
    {
        if (_resolvingTabIndex) return false;
        SetFocusIndicatorVisible(true);
        return MoveFocusCore(reverse);
    }

    private bool MoveFocusCore(bool reverse)
    {
        if (_resolvingTabIndex) return false;
        int step = reverse ? -1 : 1;
        if (_stableOrder && !IsPopupOpen && _lastStop >= 0 && _stops[_lastStop].Node == Focused)
            return SelectStop(_lastStop + step);

        TabStop? current = null;
        if (!_stableOrder || IsPopupOpen)
        {
            if (!BuildStops(out current)) return false;
        }
        else if (Focused is { } focused)
        {
            int i = IndexOfNode(focused);
            if (i >= 0 && IsFocusable(_boxes[i]))
                current = new(focused, Math.Max(0, focused.TabIndex), i);
        }

        int edge = reverse ? _stops.Count - 1 : 0;
        for (int i = edge; i >= 0 && i < _stops.Count; i += step)
            if (current is null || step * _stops[i].CompareOrder(current.Value) > 0)
                return SelectStop(i);

        if (!IsPopupOpen) return false;
        if (_stops.Count != 0) SelectStop(edge);
        return true;
    }

    private bool SelectStop(int index)
    {
        if ((uint)index >= (uint)_stops.Count) return false;
        _lastStop = index;
        Focused = _stops[index].Node;
        return true;
    }

    private bool BuildStops(out TabStop? current)
    {
        _stableOrder = false;
        _stops.Clear();
        _groups?.Clear();
        _lastStop = -1;
        bool stable = !IsPopupOpen, ordered = true;
        var currentGroup = Focused?.Control?.ChoiceSelection;
        current = null;
        var boxes = Boxes;
        for (int i = 0; i < boxes.Length; i++)
        {
            ref readonly var box = ref boxes[i];
            if (!TryGetFocusBounds(box, out _)) continue;
            var node = box.Node;
            if (!TryGetTabIndex(node, out int index)) return false;
            var group = node.Control?.ChoiceSelection;
            stable &= node.ResolveTabIndex is null && group is null;
            var stop = new TabStop(node, Math.Max(0, index), i);
            if (node == Focused && current is null)
                current = stop;
            if (index < 0) continue;
            if (group is not null)
            {
                if (!(_groups ??= []).Add(group)) continue;
                if (group == currentGroup)
                    current = stop;
                if (group.Selected != node)
                {
                    var selected = group.Selected;
                    if (!TryGetTabIndex(selected, out int selectedIndex)) return false;
                    if (group.Selected != selected)
                    {
                        InvalidateNavigation();
                        return false;
                    }
                    if (selectedIndex >= 0 && TryGetInteractiveBox(selected, out _))
                        stop = stop with { Node = selected };
                }
            }
            if (_stops.Count > 0 && index < _stops[^1].Index)
                ordered = false;
            _stops.Add(stop);
        }
        _groups?.Clear();
        if (!ordered) _stops.Sort(static (a, b) => a.CompareOrder(b));
        _stableOrder = stable;
        return true;
    }

    private int IndexOfNode(RenderNode node)
    {
        var boxes = Boxes;
        for (int i = 0; i < boxes.Length; i++)
            if (boxes[i].Node == node) return i;
        return -1;
    }

    /// <summary>Moves to the visible focus stop in the arrow direction, preferring the same row or column.</summary>
    public bool MoveFocus(FluentKey direction)
    {
        if (_resolvingTabIndex || direction is not (FluentKey.Left or FluentKey.Right or FluentKey.Up or FluentKey.Down) ||
            Focused is not { } focused)
            return false;
        SetFocusIndicatorVisible(true);
        int originIndex = IndexOfNode(focused);
        if (originIndex < 0)
            return false;

        bool horizontal = direction is FluentKey.Left or FluentKey.Right;
        int sign = direction is FluentKey.Left or FluentKey.Up ? -1 : 1;
        var origin = FocusBounds(_boxes[originIndex]);
        RenderNode? nearest = null;
        bool nearestInLine = false;
        double nearestDistance = double.PositiveInfinity;
        var boxes = Boxes;
        if (_spatial.Count == 0 || IsPopupOpen)
        {
            _spatial.Clear();
            for (int i = 0; i < boxes.Length; i++)
                if (TryGetFocusBounds(boxes[i], out var bounds))
                    _spatial.Add((i, bounds));
        }
        foreach (var (index, candidate) in _spatial)
        {
            var node = boxes[index].Node;
            if (node == focused) continue;
            if (!TryGetTabIndex(node, out int tabIndex)) return false;
            if (tabIndex < 0) continue;
            // The viewport remains a Tab/Page stop, not a competing spatial tile.
            if (node.VirtualList is { IsGrid: true } && index < originIndex &&
                boxes[index].LastDescendantIndex >= originIndex) continue;
            var group = node.Control?.ChoiceSelection;
            if (group is not null && group.Selected != node && TryGetInteractiveBox(group.Selected, out _))
                continue;

            double dx = (double)candidate.X + candidate.Width / 2 - origin.X - origin.Width / 2;
            double dy = (double)candidate.Y + candidate.Height / 2 - origin.Y - origin.Height / 2;
            if (sign * (horizontal ? dx : dy) <= .01)
                continue;

            bool inLine = horizontal ? candidate.Y < origin.Bottom && candidate.Bottom > origin.Y
                : candidate.X < origin.Right && candidate.Right > origin.X;
            double distance = horizontal ? dx * dx + 4 * dy * dy : dy * dy + 4 * dx * dx;
            if ((!nearestInLine && inLine) || (nearestInLine == inLine && distance < nearestDistance))
            {
                nearest = node;
                nearestInLine = inLine;
                nearestDistance = distance;
            }
        }

        if (IsPopupOpen) _spatial.Clear();
        if (nearest is null)
            return false;
        Focused = nearest;
        return true;
    }

    private UiRect FocusBounds(in LayoutBox box) =>
        VisibleBounds(box, box.Node.TextBox is null ? box.Bounds : box.ContentBounds);

    private bool TryGetTabIndex(RenderNode node, out int index)
    {
        if (node.ResolveTabIndex is not { } resolve)
        {
            index = node.TabIndex;
            return true;
        }

        // Dynamic getters execute user code. A newer layout, enabled state or
        // explicit focus must win over any previously sampled stop/geometry.
        ulong version = _navigationVersion;
        var focus = Focused;
        _resolvingTabIndex = true;
        try { index = resolve(); }
        catch { InvalidateNavigation(); throw; }
        finally { _resolvingTabIndex = false; }
        if (version == _navigationVersion && focus == Focused) return true;
        InvalidateNavigation();
        return false;
    }

    private readonly record struct TabStop(RenderNode Node, int Index, int LayoutOrder)
    {
        public int CompareOrder(TabStop other) => Index != other.Index ? Index.CompareTo(other.Index) : LayoutOrder.CompareTo(other.LayoutOrder);
    }
}
