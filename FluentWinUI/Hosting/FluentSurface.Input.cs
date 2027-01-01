using FluentWinUI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private uint? _activePointer;
    private readonly Dictionary<CursorKind, InputSystemCursor> _systemCursors = [];
    private bool _cursorUpdateQueued;

    private void QueuePointerCursorUpdate(CursorKind? _)
    {
        // Apply the scene cursor after WinUI finishes routing the pointer event.
        if (!_cursorUpdateQueued)
            _cursorUpdateQueued = DispatcherQueue.TryEnqueue(UpdatePointerCursor);
    }

    private void UpdatePointerCursor()
    {
        _cursorUpdateQueued = false;
        var kind = _scene.PointerCursor;
        if (!IsLoaded || kind is null)
        {
            ProtectedCursor = null;
            return;
        }

        if (!_systemCursors.TryGetValue(kind.Value, out var cursor))
        {
            cursor = InputSystemCursor.Create(kind.Value switch
            {
                CursorKind.Arrow => InputSystemCursorShape.Arrow,
                CursorKind.Hand => InputSystemCursorShape.Hand,
                CursorKind.IBeam => InputSystemCursorShape.IBeam,
                CursorKind.Crosshair => InputSystemCursorShape.Cross,
                CursorKind.ResizeEW => InputSystemCursorShape.SizeWestEast,
                CursorKind.ResizeNS => InputSystemCursorShape.SizeNorthSouth,
                CursorKind.ResizeNE_SW => InputSystemCursorShape.SizeNortheastSouthwest,
                CursorKind.ResizeNW_SE => InputSystemCursorShape.SizeNorthwestSoutheast,
                CursorKind.Move => InputSystemCursorShape.SizeAll,
                CursorKind.Wait => InputSystemCursorShape.Wait,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            });
            _systemCursors.Add(kind.Value, cursor);
        }
        ProtectedCursor = cursor;
    }

    private void ClearPointerCursors()
    {
        ProtectedCursor = null;
        foreach (var cursor in _systemCursors.Values)
            cursor.Dispose();
        _systemCursors.Clear();
    }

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
            RequestPaintFrame();
    }

    private void LeavePointer(object sender, PointerRoutedEventArgs e)
    {
        if ((_activePointer is null || _activePointer == e.Pointer.PointerId) && _scene.LeavePointer())
            RequestPaintFrame();
    }

    private void PressPointer(object sender, PointerRoutedEventArgs e)
    {
        if (IsEditorSource(e.OriginalSource))
        {
            if (_scene.SetFocusIndicatorVisible(false)) RequestPaintFrame();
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
        var previousVisibleFocus = _scene.VisibleFocus;
        if (!_scene.PressPointer((float)point.Position.X, (float)point.Position.Y,
            supportsHover: e.Pointer.PointerDeviceType != PointerDeviceType.Touch))
        {
            if (previous != _scene.Hovered || previousVisibleFocus != _scene.VisibleFocus)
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
