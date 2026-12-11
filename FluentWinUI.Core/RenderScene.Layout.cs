using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public float Right => Math.Min(float.MaxValue, X + Width);
    public float Bottom => Math.Min(float.MaxValue, Y + Height);

    public bool Contains(float x, float y) =>
        x >= X && x < Right && y >= Y && y < Bottom;

    internal UiRect Intersect(UiRect other)
    {
        float left = Math.Max(X, other.X);
        float top = Math.Max(Y, other.Y);
        return new(left, top, Math.Max(0, Math.Min(Right, other.Right) - left),
            Math.Max(0, Math.Min(Bottom, other.Bottom) - top));
    }
}

public readonly record struct LayoutBox(RenderNode Node, UiRect Bounds, float ContentHeight)
{
    public UiRect ContentBounds { get; init; } = new(Bounds.X, Bounds.Y, Bounds.Width, ContentHeight);
    public UiRect? ClipBounds { get; init; }
    public RenderNode? GpuCard { get; init; }
}

public sealed partial class RenderScene
{
    private const float Padding = 24;
    private const float Gap = 8;
    private readonly List<LayoutBox> _boxes = [];
    private UiRect _viewport;

    public ReadOnlySpan<LayoutBox> Boxes => CollectionsMarshal.AsSpan(_boxes);

    public bool HasVisibleGpuCard()
    {
        foreach (ref readonly var box in Boxes)
        {
            if (!box.Node.IsCard)
                continue;
            var bounds = box.Bounds.Intersect(_viewport);
            if (box.ClipBounds is { } clip)
                bounds = bounds.Intersect(clip);
            if (bounds.Width > 0 && bounds.Height > 0)
                return true;
        }
        return false;
    }

    public void Arrange(float width, float height) => Arrange(width, height, null);

    public void Arrange(float width, float height, ITextMeasurer? textMeasurer) =>
        Arrange(width, height, textMeasurer, fillBackground: false);

    public void ArrangeBackground(float width, float height, ITextMeasurer? textMeasurer) =>
        Arrange(width, height, textMeasurer, fillBackground: true);

    private void Arrange(float width, float height, ITextMeasurer? textMeasurer, bool fillBackground)
    {
        width = float.IsFinite(width) ? Math.Max(0, width) : 0;
        height = float.IsFinite(height) ? Math.Max(0, height) : 0;
        _viewport = new(0, 0, width, height);
        _boxes.Clear();
        _scrollViewports.Clear();
        _scrollbarPaintOrder.Clear();
        if (fillBackground && _roots.Count == 1)
            ArrangeNode(_roots[0], _viewport, textMeasurer, _viewport, fillWidth: true, height);
        else
            ArrangeVertical(_roots, new(Padding, Padding, Math.Max(0, width - 2 * Padding), 0), Gap,
                textMeasurer, null);
        if (_pointerInScene || _customCapture is not null)
            RefreshPointerAfterLayout();
    }

    private UiRect ArrangeNode(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer,
        UiRect? clip, bool fillWidth, float? rowHeight = null)
    {
        // A parent paints before its children even though its auto height depends on them.
        int index = _boxes.Count;
        _boxes.Add(default);
        var layout = node.Layout;
        var padding = layout.Padding;
        var text = MeasureLabel(node, textMeasurer);
        var icon = node.Style.Icon;
        double iconWidth = icon is { } glyph ? (double)glyph.Size + (node.Text.Length == 0 ? 0 : glyph.Gap) : 0;
        float desiredWidth = node.IsButton && node.Children.Length == 0 && !fillWidth
            ? Math.Max(160, Coordinate((double)text.Width + iconWidth + 24 + padding.Left + padding.Right))
            : slot.Width;
        float width = Math.Min(layout.Width ?? desiredWidth, slot.Width);
        float innerX = Position((double)slot.X + padding.Left);
        float innerY = Position((double)slot.Y + padding.Top);
        float innerWidth = Coordinate((double)width - padding.Left - padding.Right);

        float minimumHeight = node.TextBox is { } editor ? editor.AcceptsReturn ? 104 : 64
            : node.IsButton ? 44 : node.Text.Length > 0 ? 32 : 0;
        float labelHeight = Math.Max(minimumHeight, Coordinate(text.Height + (node.IsButton ? 12d : 0)));
        if (icon is { } labelIcon)
            labelHeight = Math.Max(labelHeight, labelIcon.Size);
        float? fixedHeight = rowHeight ?? layout.Height;
        if (fixedHeight is float heightLimit)
        {
            float available = Coordinate((double)heightLimit - padding.Top - padding.Bottom);
            labelHeight = node.TextBox is null ? Math.Min(labelHeight, available) : available;
        }

        float childY = Position((double)innerY + labelHeight);
        float childHeight = 0;
        if (node.VirtualList is { } virtualList)
        {
            double available = fixedHeight is float listHeight
                ? (double)listHeight - padding.Top - padding.Bottom - labelHeight
                : Math.Min(virtualList.Extent, (double)(clip ?? _viewport).Bottom - childY - padding.Bottom);
            childHeight = Coordinate(available);
            ArrangeVirtualRows(node, virtualList, new(innerX, childY, innerWidth, childHeight), textMeasurer, clip);
        }
        else if (node.Children.Length > 0)
        {
            var childArea = new UiRect(innerX, childY, innerWidth, 0);
            var childClip = clip;
            if (layout.Width is not null || fixedHeight is not null || layout.Mode == LayoutMode.CenteredStrip)
            {
                float contentBottom = fixedHeight is float explicitHeight
                    ? Position((double)slot.Y + explicitHeight - padding.Bottom)
                    : _viewport.Bottom;
                childClip = (clip ?? _viewport).Intersect(childArea with { Height = Math.Max(0, contentBottom - childY) });
            }

            childHeight = layout.Mode switch
            {
                LayoutMode.Horizontal => ArrangeHorizontal(node.Children, childArea, layout.Gap, textMeasurer, childClip),
                LayoutMode.CenteredStrip => ArrangeCenteredStrip(node.Children, childArea, layout, textMeasurer, childClip),
                LayoutMode.Grid => ArrangeGrid(node.Children, childArea, layout, textMeasurer, childClip),
                LayoutMode.Overlay => ArrangeOverlay(node.Children, childArea, textMeasurer, childClip),
                _ => ArrangeVertical(node.Children, childArea, layout.Gap, textMeasurer, childClip)
            };
        }

        float height = fixedHeight ?? Coordinate((double)padding.Top + labelHeight + childHeight + padding.Bottom);
        var bounds = new UiRect(slot.X, slot.Y, width, height);
        _boxes[index] = new LayoutBox(node, bounds, labelHeight)
        {
            ContentBounds = new UiRect(innerX, innerY, innerWidth, labelHeight),
            ClipBounds = clip
        };
        if (node.IsCard)
        {
            for (int i = index; i < _boxes.Count; i++)
                _boxes[i] = _boxes[i] with { GpuCard = node };
        }
        return bounds;
    }

    private float ArrangeVertical(IReadOnlyList<RenderNode> nodes, UiRect area, float gap,
        ITextMeasurer? textMeasurer, UiRect? clip)
    {
        float bottom = area.Y;
        for (int i = 0; i < nodes.Count; i++)
        {
            float y = i == 0 ? bottom : Position((double)bottom + gap);
            bottom = ArrangeNode(nodes[i], area with { Y = y }, textMeasurer, clip, fillWidth: false).Bottom;
        }

        return bottom - area.Y;
    }

    private float ArrangeHorizontal(RenderNode[] nodes, UiRect area, float gap,
        ITextMeasurer? textMeasurer, UiRect? clip)
    {
        double remaining = Math.Max(0, area.Width - (double)gap * (nodes.Length - 1));
        double fixedWidth = 0;
        int automaticCount = 0;
        foreach (var node in nodes)
        {
            if (node.Layout.Width is float width)
                fixedWidth += width;
            else
                automaticCount++;
        }

        double automaticWidth = automaticCount == 0 ? 0 : Math.Max(0, remaining - fixedWidth) / automaticCount;
        double x = area.X;
        float height = 0;
        foreach (var node in nodes)
        {
            double slotWidth = Math.Min(remaining, node.Layout.Width ?? automaticWidth);
            var bounds = ArrangeNode(node, new(Position(x), area.Y, (float)slotWidth, 0),
                textMeasurer, clip, fillWidth: true);
            height = Math.Max(height, bounds.Height);
            x += slotWidth + gap;
            remaining -= slotWidth;
        }

        return height;
    }

    private float ArrangeCenteredStrip(RenderNode[] nodes, UiRect area, ElementLayout layout,
        ITextMeasurer? textMeasurer, UiRect? clip)
    {
        int middle = nodes.Length / 2;
        int selected = Math.Clamp(layout.Strip.Selection(), 0, nodes.Length - 1);
        int first = (selected - middle + nodes.Length) % nodes.Length;
        float width = area.Width * layout.Strip.ItemWidthRatio;
        double centerX = area.X + (area.Width - width) / 2d;
        double offset = layout.Strip.Offset?.Invoke() ?? 0;
        if (double.IsFinite(offset))
            centerX += Math.Clamp(offset, -area.Width, area.Width);
        double stride = (double)width + layout.Gap;
        float height = 0;

        for (int i = 0; i < nodes.Length; i++)
        {
            float x = Position(centerX + (i - middle) * stride);
            var bounds = ArrangeNode(nodes[(first + i) % nodes.Length], new(x, area.Y, width, 0),
                textMeasurer, clip, fillWidth: true);
            height = Math.Max(height, bounds.Height);
        }

        return height;
    }

    private float ArrangeGrid(RenderNode[] nodes, UiRect area, ElementLayout layout,
        ITextMeasurer? textMeasurer, UiRect? clip)
    {
        float gap = layout.Gap;
        double fit = Math.Floor((area.Width + (double)gap) / (layout.MinColumnWidth + (double)gap));
        int columns = (int)Math.Clamp(fit, 1, nodes.Length);
        float columnWidth = Coordinate((area.Width - (columns - 1d) * gap) / columns);
        float rowHeight = 0;
        float y = area.Y;
        for (int i = 0; i < nodes.Length; i++)
        {
            int column = i % columns;
            if (i > 0 && column == 0)
            {
                y = Position((double)y + rowHeight + gap);
                rowHeight = 0;
            }

            float x = Position(area.X + column * ((double)columnWidth + gap));
            var bounds = ArrangeNode(nodes[i], new(x, y, columnWidth, 0), textMeasurer, clip, fillWidth: true);
            rowHeight = Math.Max(rowHeight, bounds.Height);
        }

        return Coordinate((double)y - area.Y + rowHeight);
    }

    private float ArrangeOverlay(RenderNode[] nodes, UiRect area, ITextMeasurer? textMeasurer, UiRect? clip)
    {
        float height = 0;
        foreach (var node in nodes)
            height = Math.Max(height, ArrangeNode(node, area, textMeasurer, clip, fillWidth: false).Height);

        return height;
    }

    private static float Coordinate(double value) => (float)Math.Clamp(value, 0, float.MaxValue);
    private static float Position(double value) => (float)Math.Clamp(value, -float.MaxValue, float.MaxValue);

    private static TextMeasurement MeasureLabel(RenderNode node, ITextMeasurer? textMeasurer)
    {
        if (node.Text.Length == 0)
            return default;

        var style = node.Style.Typography;
        if (textMeasurer is not null)
            return textMeasurer.MeasureText(node.Text, style);

        float height = 0;
        foreach (var _ in node.Text.AsSpan().EnumerateLines())
            height += style.LineHeight ?? style.Size * 1.2f;

        return new(0, height);
    }
}
