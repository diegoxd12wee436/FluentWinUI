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

        UpdatePointerState(hit, _pressed);
        return true;
    }

    public bool LeavePointer()
    {
        bool changed = _hovered is not null;
        UpdatePointerState(null, _pressed);
        _pointerPosition = null;
        return changed;
    }

    public bool PressPointer(float x, float y)
    {
        _pointerPosition = (x, y);
        var hit = HitTest(x, y);
        UpdatePointerState(hit, hit);
        return hit is not null;
    }

    public Action? ReleasePointer(float x, float y)
    {
        _pointerPosition = (x, y);
        var hit = HitTest(x, y);
        var pressed = _pressed;
        UpdatePointerState(hit, null);
        return pressed == hit ? pressed?.Click : null;
    }

    public bool CancelPointer()
    {
        bool changed = _pressed is not null || _hovered is not null;
        UpdatePointerState(null, null);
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
            var node = box.Node;
            if (box.Bounds.Contains(x, y) && (box.ClipBounds?.Contains(x, y) ?? true) &&
                (node.Click is not null || node.Style.HoverBackground is not null || node.Style.HoverScale != 1))
            {
                return box.Node;
            }
        }

        return null;
    }
}
