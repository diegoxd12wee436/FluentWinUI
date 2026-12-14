namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    /// <summary>Runs the focused element's handler, if it registered the key.</summary>
    public bool HandleKey(FluentKey key, bool repeat = false)
    {
        if (Focused is not { KeyHandlers: { } handlers } node || !IsEnabled(node) || !handlers.TryGetValue(key, out var action))
            return false;
        if (!repeat || key is not (FluentKey.Enter or FluentKey.Space or FluentKey.Escape))
            action();
        return true;
    }

    public bool MoveFocus(bool reverse)
    {
        var stops = new List<TabStop>();
        var groups = new HashSet<ChoiceSelection>();
        var currentGroup = Focused?.Control?.ChoiceSelection;
        TabStop? current = null;
        int step = reverse ? -1 : 1;
        for (int i = 0; i < _boxes.Count; i++)
        {
            var box = _boxes[i];
            if (!IsFocusable(box))
                continue;

            int index = GetTabIndex(box.Node);
            var group = box.Node.Control?.ChoiceSelection;
            var stop = new TabStop(box.Node, Math.Max(0, index), i);
            if (box.Node == Focused && current is null)
                current = stop;
            if (index < 0 || (group is not null && !groups.Add(group)))
                continue;

            if (group is not null)
            {
                if (group == currentGroup)
                    current = stop;
                if (group.Selected != box.Node && GetTabIndex(group.Selected) >= 0 && TryGetInteractiveBox(group.Selected, out _))
                    stop = stop with { Node = group.Selected };
            }
            stops.Add(stop);
        }

        stops.Sort(static (first, second) => first.CompareOrder(second));
        int edge = reverse ? stops.Count - 1 : 0;
        for (int i = edge; i >= 0 && i < stops.Count; i += step)
        {
            if (current is { } origin && step * stops[i].CompareOrder(origin) <= 0)
                continue;
            Focused = stops[i].Node;
            return true;
        }

        if (!IsPopupOpen)
            return false;
        if (stops.Count > 0)
            Focused = stops[edge].Node;
        return true;
    }

    /// <summary>Moves to the visible focus stop in the arrow direction, preferring the same row or column.</summary>
    public bool MoveFocus(FluentKey direction)
    {
        if (direction is not (FluentKey.Left or FluentKey.Right or FluentKey.Up or FluentKey.Down) ||
            Focused is not { } focused)
            return false;
        int originIndex = _boxes.FindIndex(box => box.Node == focused);
        if (originIndex < 0)
            return false;

        bool horizontal = direction is FluentKey.Left or FluentKey.Right;
        int sign = direction is FluentKey.Left or FluentKey.Up ? -1 : 1;
        var origin = FocusBounds(_boxes[originIndex]);
        RenderNode? nearest = null;
        bool nearestInLine = false;
        double nearestDistance = double.PositiveInfinity;
        foreach (var box in _boxes)
        {
            if (box.Node == focused || !IsFocusable(box) || GetTabIndex(box.Node) < 0)
                continue;

            var group = box.Node.Control?.ChoiceSelection;
            if (group is not null && group.Selected != box.Node && TryGetInteractiveBox(group.Selected, out _))
                continue;

            var candidate = FocusBounds(box);
            double dx = (double)candidate.X + candidate.Width / 2 - origin.X - origin.Width / 2;
            double dy = (double)candidate.Y + candidate.Height / 2 - origin.Y - origin.Height / 2;
            if (sign * (horizontal ? dx : dy) <= .01)
                continue;

            bool inLine = horizontal ? candidate.Y < origin.Bottom && candidate.Bottom > origin.Y
                : candidate.X < origin.Right && candidate.Right > origin.X;
            double distance = horizontal ? dx * dx + 4 * dy * dy : dy * dy + 4 * dx * dx;
            if ((!nearestInLine && inLine) || (nearestInLine == inLine && distance < nearestDistance))
            {
                nearest = box.Node;
                nearestInLine = inLine;
                nearestDistance = distance;
            }
        }

        if (nearest is null)
            return false;
        Focused = nearest;
        return true;
    }

    private UiRect FocusBounds(LayoutBox box) => (box.Node.TextBox is null ? box.Bounds : box.ContentBounds)
        .Intersect(box.ClipBounds ?? _viewport).Intersect(_viewport);

    private static int GetTabIndex(RenderNode node) => node.ResolveTabIndex?.Invoke() ?? node.TabIndex;

    private readonly record struct TabStop(RenderNode Node, int Index, int LayoutOrder)
    {
        public int CompareOrder(TabStop other) => Index != other.Index ? Index.CompareTo(other.Index) : LayoutOrder.CompareTo(other.LayoutOrder);
    }
}
