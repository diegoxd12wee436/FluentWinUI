using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private const long RowPixelBudget = 4 * 1024 * 1024;
    private LruCache<RowKey, SKImage>? _rowPixels;
    public int ReusedRows { get; private set; }
    private byte[] _rowBackdrop = [];

    private readonly record struct RowKey(ElementStyle Style, bool IsButton, string Text, FluentPalette Palette,
        SKColorType Format, float ScaleX, float ScaleY, float PhaseX, float PhaseY,
        float Width, float Height, float ContentHeight, int PixelsX, int PixelsY);

    private bool TryDrawRetainedRow(SKCanvas canvas, RenderScene scene, in LayoutBox box, TimeSpan elapsed)
    {
        // Never read a GPU or a saved layer. A clipped edge row is painted normally.
        var b = box.Bounds;
        var node = box.Node;
        if (!_rootCanvas || _opacityLayers.Count != 0 || !box.IsEnabled || box.ClipBounds != b ||
            box.ContentBounds.X != b.X || box.ContentBounds.Y != b.Y || box.ContentBounds.Width != b.Width ||
            box.GpuCard is not null || scene.HasActiveAnimations || scene.Focused == node ||
            scene.Hovered == node || scene.Pressed == node || !canvas.IsClipRect ||
            canvas.Surface is not { } surface || !surface.PeekPixels(_backdropPixels))
            return false;
        var pixels = _backdropPixels;
        var matrix = canvas.TotalMatrix;
        if (pixels.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            pixels.AlphaType != SKAlphaType.Premul || pixels.ColorSpace is not null ||
            matrix.SkewX != 0 || matrix.SkewY != 0 || matrix.Persp0 != 0 || matrix.Persp1 != 0 ||
            matrix.Persp2 != 1 || matrix.ScaleX <= 0 || matrix.ScaleY <= 0)
            return false;

        var rect = SKRect.Create(b.X, b.Y, b.Width, b.Height);
        var device = matrix.MapRect(rect);
        if (!canvas.DeviceClipBounds.Contains(SKRectI.Ceiling(device, true)))
            return false;
        int saved = canvas.Save();
        try
        {
            canvas.ClipRect(rect);
            var area = canvas.DeviceClipBounds;
            if (area.IsEmpty || 4L * area.Width * area.Height > RowPixelBudget / 8)
                return false;

            // Plain panels and the vertical edges of a focus ring repeat a scanline.
            // Check every byte, including under the rounded corners, before using Src.
            var data = pixels.GetPixelSpan();
            var first = data.Slice(area.Top * pixels.RowBytes + area.Left * 4, area.Width * 4);
            for (int y = area.Top + 1; y < area.Bottom; y++)
                if (!data.Slice(y * pixels.RowBytes + area.Left * 4, first.Length).SequenceEqual(first))
                    return false;
            if (!first.SequenceEqual(_rowBackdrop))
            {
                _rowPixels?.Clear();
                if (_rowBackdrop.Length != first.Length)
                    _rowBackdrop = new byte[first.Length];
                first.CopyTo(_rowBackdrop);
            }
            // Cache only the eligible static row's visual inputs, never its
            // mounted identity. Equivalent recompositions can reuse pixels
            // without reusing old actions, focus, or automation state.
            var key = new RowKey(node.Style, node.IsButton, node.Text, scene.Palette, pixels.ColorType, matrix.ScaleX, matrix.ScaleY,
                device.Left - area.Left, device.Top - area.Top, b.Width, b.Height, box.ContentHeight,
                area.Width, area.Height);
            _rowPixels ??= new(64, static image => image.Dispose(), maxWeight: RowPixelBudget,
                getWeight: static image => 4L * image.Width * image.Height);
            if (_rowPixels.TryGetValue(key, out var image))
            {
                canvas.ResetMatrix();
                canvas.DrawImage(image, area.Left, area.Top, new SKSamplingOptions(), _replaceBackdrop);
                ReusedRows++;
            }
            else
            {
                DrawBox(canvas, box, scene, node.ResolvePaintStyle(scene.Palette), elapsed);
                if (surface.Snapshot(area) is { } snapshot)
                    _rowPixels.Add(key, snapshot);
            }
            return true;
        }
        finally
        {
            canvas.RestoreToCount(saved);
        }
    }
}
