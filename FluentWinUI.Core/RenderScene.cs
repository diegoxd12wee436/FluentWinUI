using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public bool Contains(float x, float y) =>
        x >= X && x < X + Width && y >= Y && y < Y + Height;
}

public readonly record struct LayoutBox(RenderNode Node, UiRect Bounds, float ContentHeight);

public sealed class RenderScene : IFluentParent
{
    private const float Padding = 24;
    private const float Gap = 8;
    private readonly List<RenderNode> _roots = [];
    private readonly List<LayoutBox> _boxes = [];
    private UiRect _viewport;
    private RenderNode? _hovered;
    private RenderNode? _pressed;
    private (float X, float Y)? _pointerPosition;

    public ReadOnlySpan<LayoutBox> Boxes => CollectionsMarshal.AsSpan(_boxes);
    public RenderNode? Hovered => _hovered;
    public RenderNode? Pressed => _pressed;

    public void Add(RenderNode node) => RenderNode.AddChild(_roots, node);

    public void Arrange(float width, float height)
    {
        _viewport = new(0, 0, width, height);
        _boxes.Clear();
        ArrangeChildren(_roots, Padding, Padding, Math.Max(0, width - 2 * Padding));
        if (_pointerPosition is { } position)
            _hovered = HitTest(position.X, position.Y);
    }

    public bool MovePointer(float x, float y)
    {
        _pointerPosition = (x, y);
        var hit = HitTest(x, y);
        if (hit == _hovered)
            return false;

        _hovered = hit;
        return true;
    }

    public bool LeavePointer()
    {
        bool changed = _hovered is not null;
        _hovered = null;
        _pointerPosition = null;
        return changed;
    }

    public bool PressPointer(float x, float y)
    {
        MovePointer(x, y);
        _pressed = _hovered;
        return _pressed is not null;
    }

    public Action? ReleasePointer(float x, float y)
    {
        MovePointer(x, y);
        var pressed = _pressed;
        _pressed = null;
        return pressed == _hovered ? pressed?.Click : null;
    }

    public bool CancelPointer()
    {
        bool changed = _pressed is not null || _hovered is not null;
        _pressed = null;
        _hovered = null;
        _pointerPosition = null;
        return changed;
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

    private RenderNode? HitTest(float x, float y)
    {
        if (!_viewport.Contains(x, y))
            return null;

        for (int i = _boxes.Count - 1; i >= 0; i--)
        {
            var box = _boxes[i];
            if (box.Bounds.Contains(x, y) && (box.Node.Click is not null || box.Node.Style.HoverBackground is not null))
                return box.Node;
        }

        return null;
    }
}
