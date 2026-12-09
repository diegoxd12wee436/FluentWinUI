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

    public void Arrange(float width, float height)
    {
        _viewport = new(0, 0, width, height);
        _boxes.Clear();
        ArrangeChildren(_roots, Padding, Padding, Math.Max(0, width - 2 * Padding));
        if (_pointerPosition is { } position)
            UpdatePointerState(HitTest(position.X, position.Y), _pressed);
    }

    private float ArrangeChildren(IReadOnlyList<RenderNode> nodes, float x, float y, float width)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            // A group reserves its place before its children so its background paints behind them.
            int index = _boxes.Count;
            _boxes.Add(default);
            float rowHeight = node.IsButton ? 44 : node.Text.Length > 0 ? 32 : 0;
            float bottom = ArrangeChildren(node.Children, x, y + rowHeight, width);
            float height = bottom - y;
            float nodeWidth = node.IsButton && node.Children.Length == 0 ? Math.Min(160, width) : width;
            _boxes[index] = new LayoutBox(node, new UiRect(x, y, nodeWidth, height), rowHeight);
            y = bottom + Gap;
        }

        return nodes.Count == 0 ? y : y - Gap;
    }
}
