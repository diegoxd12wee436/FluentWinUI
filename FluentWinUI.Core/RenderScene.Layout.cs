using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public bool Contains(float x, float y) =>
        x >= X && x < X + Width && y >= Y && y < Y + Height;
}

public readonly record struct LayoutBox(RenderNode Node, UiRect Bounds, float ContentHeight);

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
        _viewport = new(0, 0, width, height);
        _boxes.Clear();
        ArrangeChildren(_roots, Padding, Padding, Math.Max(0, width - 2 * Padding), textMeasurer);
        if (_pointerPosition is { } position)
            UpdatePointerState(HitTest(position.X, position.Y), _pressed);
    }

    private float ArrangeChildren(IReadOnlyList<RenderNode> nodes, float x, float y, float width,
        ITextMeasurer? textMeasurer)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            // A group reserves its place before its children so its background paints behind them.
            int index = _boxes.Count;
            _boxes.Add(default);
            float minimumHeight = node.IsButton ? 44 : node.Text.Length > 0 ? 32 : 0;
            var text = MeasureLabel(node, textMeasurer);
            float rowHeight = Math.Max(minimumHeight, text.Height + (node.IsButton ? 12 : 0));
            float bottom = ArrangeChildren(node.Children, x, y + rowHeight, width, textMeasurer);
            float height = bottom - y;
            float nodeWidth = node.IsButton && node.Children.Length == 0
                ? Math.Min(Math.Max(160, text.Width + 24), width)
                : width;
            _boxes[index] = new LayoutBox(node, new UiRect(x, y, nodeWidth, height), rowHeight);
            y = bottom + Gap;
        }

        return nodes.Count == 0 ? y : y - Gap;
    }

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
