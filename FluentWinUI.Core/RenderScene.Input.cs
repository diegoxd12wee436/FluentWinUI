namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private RenderNode? _hovered;
    private RenderNode? _pressed;
    private (float X, float Y)? _pointerPosition;

    public RenderNode? Hovered => _hovered;
    public RenderNode? Pressed => _pressed;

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
