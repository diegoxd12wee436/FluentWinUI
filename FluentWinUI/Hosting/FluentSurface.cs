using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp.Views.Windows;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface : SKXamlCanvas, IFluentParent
{
    private readonly RenderScene _scene = new();

    public FluentSurface()
    {
        _drawQueuedFrame = DrawQueuedFrame;
        PaintSurface += PaintScene;
        RegisterPointerHandlers();
        Loaded += (_, _) =>
        {
            _renderer ??= new SkiaRenderer();
            _layoutDirty = true;
            RequestFrame();
        };
        Unloaded += (_, _) =>
        {
            _activePointer = null;
            _scene.CancelPointer();
            _scene.FinishAnimations();
            ListenForAnimationFrames(false);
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
}
