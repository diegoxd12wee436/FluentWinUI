using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    // SKXamlCanvas can supply a fresh buffer on each callback. For local updates
    // own the bitmap so unchanged pixels survive without a full-frame copy.
    private Image? _persistentRaster;
    private WriteableBitmap? _bitmap;
    private UnmanagedMemoryStream? _pixels;
    private SKSurface? _bitmapSurface;
    private bool _cannotMapBitmap;

    private unsafe bool TryPaintPersistentRaster()
    {
        int width = (int)Math.Ceiling(_layoutWidth * _rasterizationScale);
        int height = (int)Math.Ceiling(_layoutHeight * _rasterizationScale);
        if (_cannotMapBitmap || width <= 0 || height <= 0 || (long)width * height > 4096 * 2160)
            return false;

        if (_bitmap is null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
        {
            var bitmap = new WriteableBitmap(width, height);
            var stream = bitmap.PixelBuffer.AsStream();
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (stream is not UnmanagedMemoryStream pixels || !pixels.CanWrite || pixels.Position != 0 ||
                pixels.Length < info.BytesSize ||
                SKSurface.Create(info, (nint)pixels.PositionPointer, info.RowBytes) is not { } surface)
            {
                stream.Dispose();
                _cannotMapBitmap = true;
                return false;
            }

            DetachTarget();
            _bitmap = bitmap;
            _pixels = pixels;
            _bitmapSurface = surface;
            _persistentRaster = new Image { Source = bitmap, IsHitTestVisible = false, Stretch = Stretch.Fill };
            Children.Add(_persistentRaster);
        }
        try
        {
            if (!PaintScene(_bitmapSurface!.Canvas, FluentRenderBackend.Raster, SKColors.Transparent,
                width / _layoutWidth, height / _layoutHeight))
                return true; // Target teardown or backend change waits until this frame exits.
        }
        catch (Exception error)
        {
            ReportRenderingFailure(error);
            return true; // Keep the existing target; a drawing error is not a mapping failure.
        }
#if FLUENT_WINUI_TEST_HOST
        long submit = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
        _bitmap.Invalidate();
#if FLUENT_WINUI_TEST_HOST
        SubmitTicks += System.Diagnostics.Stopwatch.GetTimestamp() - submit;
#endif
        return true;
    }

    private void DetachPersistentRaster()
    {
        if (_persistentRaster is null) return;
        Children.Remove(_persistentRaster);
        _persistentRaster = null;
        // The surface borrows the stream's memory. Release it before the buffer.
        _bitmapSurface?.Dispose();
        _bitmapSurface = null;
        _pixels?.Dispose();
        _pixels = null;
        _bitmap = null;
    }
}
