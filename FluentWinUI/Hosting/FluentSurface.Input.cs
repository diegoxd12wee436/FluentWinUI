using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private uint? _activePointer;

    private void RegisterPointerHandlers()
    {
        PointerEntered += MovePointer;
        PointerMoved += MovePointer;
        PointerExited += LeavePointer;
        PointerPressed += PressPointer;
        PointerReleased += ReleasePointer;
        PointerCanceled += CancelPointer;
        PointerCaptureLost += CancelPointer;
        PointerWheelChanged += ScrollWheel;
    }

    private void MovePointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer is uint active && active != e.Pointer.PointerId)
            return;

        var point = e.GetCurrentPoint(this);
        if (_activePointer is not null && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased)
        {
            CompletePointer(e, point);
            return;
        }

        if (UpdateScrollGesture(e, (float)point.Position.X, (float)point.Position.Y))
            return;

        ArrangeScene();
        if (_scene.MovePointer((float)point.Position.X, (float)point.Position.Y,
            supportsTooltips: e.Pointer.PointerDeviceType != PointerDeviceType.Touch))
            RequestFrame();
    }

    private void LeavePointer(object sender, PointerRoutedEventArgs e)
    {
        if ((_activePointer is null || _activePointer == e.Pointer.PointerId) && _scene.LeavePointer())
            RequestFrame();
    }

    private void PressPointer(object sender, PointerRoutedEventArgs e)
    {
        if (IsEditorSource(e.OriginalSource))
        {
            _scene.DismissTooltip();
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (_activePointer is not null || (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed))
        {
            return;
        }

        ArrangeScene();
        if (BeginScrollGesture(e, point))
            return;

        var previous = _scene.Hovered;
        if (!_scene.PressPointer((float)point.Position.X, (float)point.Position.Y))
        {
            if (previous != _scene.Hovered)
                RequestFrame();
            return;
        }

        if (_scene.Focused is not null)
            Focus(Microsoft.UI.Xaml.FocusState.Pointer);
        if (CapturePointer(e.Pointer))
        {
            _activePointer = e.Pointer.PointerId;
            e.Handled = true;
        }
        else
        {
            _scene.CancelPointer();
        }

        RequestFrame();
    }

    private void ReleasePointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer != e.Pointer.PointerId)
            return;
        var point = e.GetCurrentPoint(this);
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased)
        {
            CancelPointer(sender, e);
            return;
        }

        CompletePointer(e, point);
    }

    private void CompletePointer(PointerRoutedEventArgs e, PointerPoint point)
    {
        ArrangeScene();
        var position = point.Position;
        var click = _scrollGesture is { Dragging: true }
            ? null
            : _scene.ReleasePointer((float)position.X, (float)position.Y);
        _scrollGesture = null;
        _activePointer = null;
        ReleasePointerCapture(e.Pointer);
        e.Handled = true;
        RequestFrame();
        click?.Invoke();
    }

    private void CancelPointer(object sender, PointerRoutedEventArgs e)
    {
        if (_activePointer != e.Pointer.PointerId)
            return;

        _activePointer = null;
        _scrollGesture = null;
        if (_scene.CancelPointer())
            RequestFrame();
    }
}
