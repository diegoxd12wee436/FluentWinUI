using FluentWinUI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private const double WheelDeltaPerNotch = 120;
    private const double DipsPerWheelNotch = 96;
    private const float TouchDragThreshold = 4;
    private ScrollGesture? _scrollGesture;

#if FLUENT_WINUI_TEST_HOST
    internal RenderScene ProbeScene => _scene;

    internal void ScrollProbeTo(double offset)
    {
        ArrangeScene();
        ScrollTo(_scene.ScrollViewports[0].Node, offset);
    }
#endif

    private void ScrollWheel(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        var properties = point.Properties;
        if (properties.IsHorizontalMouseWheel || properties.MouseWheelDelta == 0)
            return;

        ArrangeScene();
        double delta = -properties.MouseWheelDelta / WheelDeltaPerNotch * DipsPerWheelNotch;
        if (_scene.ScrollBy((float)point.Position.X, (float)point.Position.Y, delta))
        {
            _layoutDirty = true;
            e.Handled = true;
            RequestFrame();
        }
    }

    private bool BeginScrollGesture(PointerRoutedEventArgs e, PointerPoint point)
    {
        float x = (float)point.Position.X;
        float y = (float)point.Position.Y;
        bool touch = e.Pointer.PointerDeviceType == PointerDeviceType.Touch;
        var viewports = touch ? _scene.ScrollViewports : _scene.ScrollbarPaintOrder;
        for (int i = viewports.Length - 1; i >= 0; i--)
        {
            var viewport = viewports[i];
            if (viewport.MaximumOffset <= 0 ||
                !viewport.Node.TryUnproject(x, y, out float planeX, out float planeY) ||
                (!touch && (viewport.TrackBounds.Width < 6 || !viewport.TrackBounds.Contains(planeX, planeY))) ||
                !_scene.CanScrollAt(viewport, x, y))
                continue;
            if (!CapturePointer(e.Pointer))
                return false;

            float grabOffset = 0;
            if (touch)
            {
                _scene.PressPointer(x, y, supportsHover: false);
            }
            else
            {
                _scene.CancelPointer();
                _scene.SetFocusIndicatorVisible(false);
                if (_scene.FocusNodeCore(viewport.Node))
                    Focus(Microsoft.UI.Xaml.FocusState.Pointer);
                var thumb = viewport.ThumbBounds;
                grabOffset = thumb.Contains(planeX, planeY) ? planeY - thumb.Y : thumb.Height / 2;
                ScrollThumbTo(viewport, planeY, grabOffset);
            }

            _scrollGesture = new ScrollGesture(viewport.Node, touch, x, y, grabOffset, Dragging: !touch);
            _activePointer = e.Pointer.PointerId;
            e.Handled = true;
            RequestFrame();
            return true;
        }

        return false;
    }

    private bool UpdateScrollGesture(PointerRoutedEventArgs e, float x, float y)
    {
        if (_scrollGesture is not { } gesture)
            return false;

        ArrangeScene();
        if (gesture is { Touch: true, Dragging: false } && _scene.RoutesTouchToGesture(x, y))
            return false;

        if (_scene.TryGetScrollViewport(gesture.List, out var viewport) &&
            gesture.List.TryUnproject(x, y, out _, out float planeY))
        {
            if (!gesture.Touch)
            {
                ScrollThumbTo(viewport, planeY, gesture.ThumbGrabOffset);
            }
            else if (gesture.Dragging ||
                (gesture.List.TryUnproject(gesture.LastX, gesture.LastY, out _, out float startY) &&
                 Math.Abs(planeY - startY) >= TouchDragThreshold))
            {
                if (!gesture.Dragging)
                {
                    _scene.CancelPointer();
                    RequestFrame();
                }
                if (_scene.ScrollDragFrom(viewport.Node, gesture.LastX, gesture.LastY, x, y, out var scrolled))
                {
                    _layoutDirty = true;
                    RequestFrame();
                    gesture = gesture with { List = scrolled! };
                }
                _scrollGesture = gesture with { Dragging = true, LastX = x, LastY = y };
            }

            e.Handled = true;
            return true;
        }

        _scene.CancelPointer();
        _scrollGesture = gesture with { Dragging = true };
        e.Handled = true;
        RequestFrame();
        return true;
    }

    private void ScrollThumbTo(VirtualScrollViewport viewport, float y, float grabOffset)
    {
        var track = viewport.TrackBounds;
        float travel = track.Height - viewport.ThumbBounds.Height;
        if (travel > 0)
            ScrollTo(viewport.Node, viewport.MaximumOffset * (y - track.Y - grabOffset) / travel);
    }

    private void ScrollTo(RenderNode list, double offset)
    {
        if (!_scene.ScrollTo(list, offset))
            return;

        _layoutDirty = true;
        RequestFrame();
    }

    private readonly record struct ScrollGesture(RenderNode List, bool Touch, float LastX, float LastY,
        float ThumbGrabOffset, bool Dragging);
}
