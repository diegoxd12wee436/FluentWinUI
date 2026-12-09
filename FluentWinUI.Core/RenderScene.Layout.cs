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
}

public sealed partial class RenderScene
{
    private const float Padding = 24;
    private const float Gap = 8;
    private readonly List<LayoutBox> _boxes = [];
    private UiRect _viewport;

    public ReadOnlySpan<LayoutBox> Boxes => CollectionsMarshal.AsSpan(_boxes);

    public void Arrange(float width, float height) => Arrange(width, height, null);

    public void Arrange(float width, float height, ITextMeasurer? textMeasurer)
    {
        width = float.IsFinite(width) ? Math.Max(0, width) : 0;
        height = float.IsFinite(height) ? Math.Max(0, height) : 0;
        _viewport = new(0, 0, width, height);
        _boxes.Clear();
        ArrangeVertical(_roots, new(Padding, Padding, Math.Max(0, width - 2 * Padding), 0), Gap,
            textMeasurer, null);
        if (_pointerPosition is { } position)
            UpdatePointerState(HitTest(position.X, position.Y), _pressed);
    }

    private UiRect ArrangeNode(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer,
        UiRect? clip, bool fillWidth)
    {
        // A parent paints before its children even though its auto height depends on them.
        int index = _boxes.Count;
        _boxes.Add(default);
        var layout = node.Layout;
        var padding = layout.Padding;
        var text = MeasureLabel(node, textMeasurer);
        float desiredWidth = node.IsButton && node.Children.Length == 0 && !fillWidth
            ? Math.Max(160, Coordinate((double)text.Width + 24 + padding.Left + padding.Right))
            : slot.Width;
        float width = Math.Min(layout.Width ?? desiredWidth, slot.Width);
        float innerX = Coordinate((double)slot.X + padding.Left);
        float innerY = Coordinate((double)slot.Y + padding.Top);
        float innerWidth = Coordinate((double)width - padding.Left - padding.Right);

        float minimumHeight = node.IsButton ? 44 : node.Text.Length > 0 ? 32 : 0;
        float labelHeight = Math.Max(minimumHeight, Coordinate(text.Height + (node.IsButton ? 12d : 0)));
        if (layout.Height is float heightLimit)
            labelHeight = Math.Min(labelHeight, Coordinate((double)heightLimit - padding.Top - padding.Bottom));

        float childY = Coordinate((double)innerY + labelHeight);
        float childHeight = 0;
        if (node.Children.Length > 0)
        {
            var childArea = new UiRect(innerX, childY, innerWidth, 0);
            var childClip = clip;
            if (layout.Width is not null || layout.Height is not null)
            {
                float contentBottom = layout.Height is float fixedHeight
                    ? Coordinate((double)slot.Y + fixedHeight - padding.Bottom)
                    : _viewport.Bottom;
                childClip = (clip ?? _viewport).Intersect(childArea with { Height = Math.Max(0, contentBottom - childY) });
            }

            childHeight = layout.Mode switch
            {
                LayoutMode.Horizontal => ArrangeHorizontal(node.Children, childArea, layout.Gap, textMeasurer, childClip),
                LayoutMode.Grid => ArrangeGrid(node.Children, childArea, layout, textMeasurer, childClip),
                LayoutMode.Overlay => ArrangeOverlay(node.Children, childArea, textMeasurer, childClip),
                _ => ArrangeVertical(node.Children, childArea, layout.Gap, textMeasurer, childClip)
            };
        }

        float height = layout.Height ?? Coordinate((double)padding.Top + labelHeight + childHeight + padding.Bottom);
        var bounds = new UiRect(slot.X, slot.Y, width, height);
        _boxes[index] = new LayoutBox(node, bounds, labelHeight)
        {
            ContentBounds = new UiRect(innerX, innerY, innerWidth, labelHeight),
            ClipBounds = clip
        };
        return bounds;
    }

    private float ArrangeVertical(IReadOnlyList<RenderNode> nodes, UiRect area, float gap,
        ITextMeasurer? textMeasurer, UiRect? clip)
    {
        float bottom = area.Y;
        for (int i = 0; i < nodes.Count; i++)
        {
            float y = i == 0 ? bottom : Coordinate((double)bottom + gap);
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
            var bounds = ArrangeNode(node, new(Coordinate(x), area.Y, (float)slotWidth, 0),
                textMeasurer, clip, fillWidth: true);
            height = Math.Max(height, bounds.Height);
            x += slotWidth + gap;
            remaining -= slotWidth;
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
                y = Coordinate((double)y + rowHeight + gap);
                rowHeight = 0;
            }

            float x = Coordinate(area.X + column * ((double)columnWidth + gap));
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
