using FluentWinUI.Skia;
using Microsoft.UI.Dispatching;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private readonly DispatcherQueueHandler _drawQueuedFrame;
    private SkiaRenderer? _renderer;
    private float _layoutWidth;
    private float _layoutHeight;
    private bool _layoutDirty = true;
    private bool _frameQueued;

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
}
