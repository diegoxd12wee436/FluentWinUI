using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Fixed slots by paint order. A key match alone never authorizes reuse:
    // the caller can repaint the same surface between any two draws.
    private readonly BlurSlot[] _backdrops = [new(), new(), new()];
    private readonly BlurSlot _pageBackdrop = new();
    private readonly SKPixmap _backdropPixels = new();
    private int _backdropSlot;
    private bool _rootCanvas;
    private int _hostBackdropSlots;
    private bool _hostPageBackdropUsed;

    private void BeginBackdropFrame()
    {
        _hostBackdropSlots = 0;
        _hostPageBackdropUsed = false;
    }

    private void EndBackdropFrame() => TrimBackdropSlots(_hostBackdropSlots, !_hostPageBackdropUsed);

    private void TrimBackdropSlots(int used, bool trimPage)
    {
        for (int i = used; i < _backdrops.Length; i++)
            _backdrops[i].Dispose();
        if (trimPage) _pageBackdrop.Dispose();
    }

    private readonly record struct BlurKey(SKRect Rect, ElementCornerRadii Corners, float Sigma,
        SKMatrix Matrix, SKRectI Clip, SKRectI Input, SKRectI Output, SKColorType ColorType);

    private sealed class BlurSlot : IDisposable
    {
        public BlurKey Key;
        public SKBitmap? Input;
        public SKBitmap? Output;
        public SKImage? Image;
        public bool Valid;
        public int RetryAfter;
        public int StableHits;

        public void Dispose()
        {
            Valid = false;
            RetryAfter = 0;
            StableHits = 0;
            Key = default;
            Image?.Dispose();
            Image = null;
            Input?.Dispose();
            Output?.Dispose();
            Input = Output = null;
        }
    }

    private bool TryDrawCachedBlur(SKCanvas canvas, SKRect rect, ElementCornerRadii corners,
        float sigma, SKImageFilter filter, bool page)
    {
        // PeekPixels exposes the root, never a nested opacity layer. Never read back a GPU.
        if (!_rootCanvas || _opacityLayers.Count != 0 || (!page && _backdropSlot >= _backdrops.Length) ||
            !canvas.IsClipRect || canvas.Surface is not { } surface || !surface.PeekPixels(_backdropPixels))
            return false;

        var pixels = _backdropPixels;
        var matrix = canvas.TotalMatrix;
        if (pixels.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) ||
            pixels.AlphaType != SKAlphaType.Premul || pixels.ColorSpace is not null ||
            matrix.SkewX != 0 || matrix.SkewY != 0 || matrix.Persp0 != 0 || matrix.Persp1 != 0 ||
            matrix.Persp2 != 1 || matrix.ScaleX <= 0 || matrix.ScaleY <= 0)
            return false;

        var clip = canvas.DeviceClipBounds;
        var bounds = matrix.MapRect(rect);
        var output = SKRectI.Intersect(new SKRectI((int)MathF.Floor(bounds.Left), (int)MathF.Floor(bounds.Top),
            (int)MathF.Ceiling(bounds.Right), (int)MathF.Ceiling(bounds.Bottom)), clip);
        if (output.IsEmpty)
            return false;

        // Include samples outside the output clip and extra room for Skia's resampling.
        float margin = sigma * Math.Max(matrix.ScaleX, matrix.ScaleY) * 6 + 8;
        if (!float.IsFinite(margin) || margin > 4096)
            return false;
        var input = output;
        input.Inflate((int)Math.Ceiling(margin), (int)Math.Ceiling(margin));
        input = SKRectI.Intersect(input, pixels.Rect);
        // Budget both the mutable output and the immutable image used on hits.
        if ((long)input.Width * input.Height + 2L * output.Width * output.Height > 1024 * 1024)
            return false; // At most 4 MiB of pixels per slot.

        var slot = page ? _pageBackdrop : _backdrops[_backdropSlot++];
        if (_particleHostFrame)
        {
            if (page) _hostPageBackdropUsed = true;
            else _hostBackdropSlots = Math.Max(_hostBackdropSlots, _backdropSlot);
        }
        var key = new BlurKey(rect, corners, sigma, matrix, clip, input, output, pixels.ColorType);
        if (slot.Key != key)
        {
            // Wait for stable geometry before allocating during resize or animation.
            slot.Dispose();
            slot.Key = key;
            return false;
        }

        // The filter is still drawn every frame. Avoid taking new snapshots
        // while the background is moving, then probe for stability again.
        if (slot.RetryAfter > 0)
        {
            slot.RetryAfter--;
            return false;
        }
        var source = slot.Input ??= new SKBitmap(input.Width, input.Height, pixels.ColorType, SKAlphaType.Premul);
        if (slot.Valid && Matches(pixels, input, source))
        {
            int saved = canvas.Save();
            try
            {
                canvas.ResetMatrix();
                // Preserve the reusable scratch bitmap while the background is changing.
                // Only a stable backdrop promotes its output to a shared immutable image.
                var outputPixels = slot.Output!;
                if (slot.Image is null)
                {
                    slot.Image = SKImage.FromBitmap(outputPixels);
                    slot.StableHits = 1;
                }
                else if (!outputPixels.IsImmutable && ++slot.StableHits >= 4)
                {
                    outputPixels.SetImmutable();
                    var shared = SKImage.FromBitmap(outputPixels);
                    slot.Image.Dispose();
                    slot.Image = shared;
                }
                canvas.DrawImage(slot.Image, output.Left, output.Top, new SKSamplingOptions(), _replaceBackdrop);
            }
            finally
            {
                canvas.RestoreToCount(saved);
            }
            return true;
        }

        if (slot.Valid)
        {
            bool moving = slot.Image is null;
            slot.Valid = false;
            slot.Image?.Dispose();
            slot.Image = null;
            if (slot.Output?.IsImmutable == true)
            {
                slot.Output.Dispose();
                slot.Output = null;
            }
            if (moving)
            {
                slot.RetryAfter = 3;
                return false;
            }
        }
        if (!pixels.ReadPixels(source.Info, source.GetPixels(), source.RowBytes, input.Left, input.Top))
            return false;
        var result = slot.Output ??= new SKBitmap(output.Width, output.Height, pixels.ColorType, SKAlphaType.Premul);
        DrawBlur(canvas, rect, corners, filter);
        if (surface.PeekPixels(pixels) &&
            pixels.ReadPixels(result.Info, result.GetPixels(), result.RowBytes, output.Left, output.Top))
        {
            result.NotifyPixelsChanged();
            slot.Valid = true;
        }
        return true;
    }

    private static bool Matches(SKPixmap pixels, SKRectI area, SKBitmap source)
    {
        var current = pixels.GetPixelSpan();
        var previous = source.GetPixelSpan();
        int length = area.Width * 4;
        if (area.Left == 0 && length == pixels.RowBytes && length == source.RowBytes)
            return current.Slice(area.Top * length, area.Height * length).SequenceEqual(previous);
        for (int y = 0; y < area.Height; y++)
        {
            int start = (area.Top + y) * pixels.RowBytes + area.Left * 4;
            if (!current.Slice(start, length).SequenceEqual(previous.Slice(y * source.RowBytes, length)))
                return false;
        }
        return true;
    }
}
