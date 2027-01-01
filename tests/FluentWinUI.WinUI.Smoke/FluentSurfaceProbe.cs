using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    internal TextBox ProbeEditor(FluentTextBox field) =>
        _textBoxes.Single(pair => pair.Key.TextBox == field).Value.Control;
    internal int ProbeEditorCount => _textBoxes.Count;
    internal void ProbeArrangeEditors() => ArrangeTextBoxes((float)ActualWidth, (float)ActualHeight);
    internal static void ProbeCheckPixels(SKCanvas canvas, RenderScene scene, SKColor clear)
    {
        var bounds = canvas.DeviceClipBounds;
        var info = new SKImageInfo(bounds.Width, bounds.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var local = new SKBitmap(info);
        using var full = new SKBitmap(info);
        var surface = canvas.Surface ?? throw new InvalidOperationException("Missing target surface.");
        if (!surface.ReadPixels(info, local.GetPixels(), info.RowBytes, 0, 0))
            throw new InvalidOperationException("Incremental readback failed.");
        using var reference = new SkiaRenderer();
        canvas.Clear(clear);
        reference.Draw(canvas, scene);
        if (!surface.ReadPixels(info, full.GetPixels(), info.RowBytes, 0, 0) ||
            !local.GetPixelSpan().SequenceEqual(full.GetPixelSpan()))
            throw new InvalidOperationException("Incremental target differs from full redraw.");
    }

}
