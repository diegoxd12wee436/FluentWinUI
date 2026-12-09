using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface : SKXamlCanvas, IFluentParent
{
    private readonly RenderScene _scene = new();
    private readonly DispatcherQueueHandler _drawQueuedFrame;
    private SkiaRenderer? _renderer;
    private float _layoutWidth;
    private float _layoutHeight;
    private bool _layoutDirty = true;
    private bool _frameQueued;
    private uint? _activePointer;

    public FluentSurface()
    {
        _drawQueuedFrame = DrawQueuedFrame;
        PaintSurface += PaintScene;
        PointerEntered += MovePointer;
        PointerMoved += MovePointer;
        PointerExited += LeavePointer;
        PointerPressed += PressPointer;
        PointerReleased += ReleasePointer;
        PointerCanceled += CancelPointer;
        PointerCaptureLost += CancelPointer;
        Loaded += (_, _) =>
        {
            _renderer ??= new SkiaRenderer();
            RequestFrame();
        };
        Unloaded += (_, _) =>
        {
            _activePointer = null;
            _scene.CancelPointer();
            _renderer?.Dispose();
            _renderer = null;
        };
    }

    public void Add(RenderNode node)
    {
        _scene.Add(node);
        _layoutDirty = true;
        RequestFrame();
    }

    private void RequestFrame()
    {
        if (_renderer is null || _frameQueued)
            return;

        _frameQueued = DispatcherQueue.TryEnqueue(_drawQueuedFrame);
    }

    private void DrawQueuedFrame()
    {
        _frameQueued = false;
        if (_renderer is not null)
            Invalidate();
    }

    private void PaintScene(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        if (_renderer is null)
            return;

        ArrangeScene();
        float scale = (float)(XamlRoot?.RasterizationScale ?? 1);
        canvas.Save();
        canvas.Scale(scale);
        _renderer.Draw(canvas, _scene);
        canvas.Restore();
    }

    private void ArrangeScene()
    {
        float width = (float)ActualWidth;
        float height = (float)ActualHeight;
        if (_layoutDirty || _layoutWidth != width || _layoutHeight != height)
        {
            _scene.Arrange(width, height);
            _layoutWidth = width;
            _layoutHeight = height;
            _layoutDirty = false;
        }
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

        ArrangeScene();
        if (_scene.MovePointer((float)point.Position.X, (float)point.Position.Y))
            RequestFrame();
    }

    private void LeavePointer(object sender, PointerRoutedEventArgs e)
    {
        if ((_activePointer is null || _activePointer == e.Pointer.PointerId) && _scene.LeavePointer())
            RequestFrame();
    }

    private void PressPointer(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        if (_activePointer is not null || (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse &&
            point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed))
        {
            return;
        }

        ArrangeScene();
        var previous = _scene.Hovered;
        if (!_scene.PressPointer((float)point.Position.X, (float)point.Position.Y))
        {
            if (previous != _scene.Hovered)
                RequestFrame();
            return;
        }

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
        var click = _scene.ReleasePointer((float)position.X, (float)position.Y);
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
        if (_scene.CancelPointer())
            RequestFrame();
    }
}
