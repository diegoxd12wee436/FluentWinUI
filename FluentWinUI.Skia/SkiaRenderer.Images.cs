using System.Diagnostics;
using FluentWinUI.Core;
using SkiaSharp;
using Svg.Skia;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private const long ImageCacheBudget = 32L * 1024 * 1024;
    private const long MaximumImageFileBytes = 64L * 1024 * 1024;
    private const long MaximumSourcePixels = 100_000_000;
    private const int MaximumCachedImages = 256;
    private const int MaximumCachedRequests = 768;
    private const int MaximumTargetPixels = 4096;
    private const int ResolutionIncrement = 128;
    private static readonly SKSamplingOptions ImageSampling = new(SKFilterMode.Linear);
    private readonly Dictionary<ImageKey, LinkedListNode<CachedImage>> _imageCache = [];
    private readonly Dictionary<ImageRequest, ImageKey> _imageRequests = [];
    private readonly LinkedList<CachedImage> _imageUseOrder = new();
    private readonly LruCache<string, bool> _unavailableImages = new(256, comparer:
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public long RasterImageCacheBytes { get; private set; }

    private bool DrawImage(SKCanvas canvas, SKRect rect, SKRect deviceRect, ElementStyle style, float press)
    {
        if (style.Image is not { } source || canvas.QuickReject(rect) || _unavailableImages.TryGetValue(source.Path, out _))
            return false;

        if (!float.IsFinite(deviceRect.Width) || !float.IsFinite(deviceRect.Height) ||
            deviceRect.Width <= 0 || deviceRect.Height <= 0)
        {
            return false;
        }

        var request = new ImageRequest(source.Path, source.Fit, ResolutionBucket(deviceRect.Width),
            ResolutionBucket(deviceRect.Height));
        var cached = GetImage(request);
        if (cached is not { } entry)
            return false;

        var image = entry.Image;
        bool transpose = IsTransposed(entry.Origin);
        var target = FitImage(rect, source.Fit, transpose ? image.Height : image.Width,
            transpose ? image.Width : image.Height);

        canvas.Save();
        if (style.Radius > 0)
        {
            _roundedClip.SetRect(rect, style.Radius, style.Radius);
            canvas.ClipRoundRect(_roundedClip, SKClipOperation.Intersect, antialias: true);
        }
        else
        {
            canvas.ClipRect(rect);
        }

        if (entry.Origin == SKEncodedOrigin.TopLeft)
        {
            canvas.DrawImage(image, target, ImageSampling);
        }
        else
        {
            canvas.Save();
            canvas.Translate(target.Left, target.Top);
            canvas.Scale(target.Width, target.Height);
            canvas.Concat(ExifTransform(entry.Origin));
            canvas.DrawImage(image, SKRect.Create(0, 0, 1, 1), ImageSampling);
            canvas.Restore();
        }

        DrawFill(canvas, target, 0, new SKColor(0, 0, 0, (byte)(38 * Math.Clamp(press, 0, 1))));
        canvas.Restore();
        return true;
    }

    private CachedImage? GetImage(ImageRequest request)
    {
        if (_imageRequests.TryGetValue(request, out var key) && FindCachedImage(key) is { } cached)
            return cached;

        CachedImage? image;
        try
        {
            image = DecodeImage(request);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Xml.XmlException or FormatException)
        {
            image = null;
        }

        if (image is not { } entry)
        {
            _unavailableImages.Add(request.Path, true);
            Trace.TraceWarning("FluentWinUI could not decode image '{0}' within the image resource limits.", request.Path);
            return null;
        }

        if (_imageRequests.Count >= MaximumCachedRequests)
            _imageRequests.Clear();
        _imageRequests[request] = entry.Key;
        return entry;
    }

    private CachedImage? FindCachedImage(ImageKey key)
    {
        if (!_imageCache.TryGetValue(key, out var node))
            return null;

        if (_imageUseOrder.First != node)
        {
            _imageUseOrder.Remove(node);
            _imageUseOrder.AddFirst(node);
        }

        return node.Value;
    }

    private CachedImage? DecodeImage(ImageRequest request)
    {
        var file = new FileInfo(request.Path);
        if (!file.Exists || file.Length > MaximumImageFileBytes)
            return null;
        if (Path.GetExtension(request.Path).Equals(".svg", StringComparison.OrdinalIgnoreCase))
            return DecodeSvg(request);

        using var codec = SKCodec.Create(request.Path);
        if (codec is null)
            return null;

        var source = codec.Info;
        if (source.Width <= 0 || source.Height <= 0 || (long)source.Width * source.Height > MaximumSourcePixels)
            return null;

        var origin = codec.EncodedOrigin;
        var (decode, retain) = GetImageDimensions(codec, source, request, origin);
        if (decode.Width <= 0 || decode.Height <= 0 || ImageBytes(decode) > ImageCacheBudget)
            return null;

        var key = new ImageKey(request.Path, retain.Width, retain.Height);
        if (FindCachedImage(key) is { } cached)
            return cached;

        ReserveImage(ImageBytes(retain));

        var output = new SKImageInfo(decode.Width, decode.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(output) ||
            codec.GetPixels(output, bitmap.GetPixels(), bitmap.RowBytes, SKCodecOptions.Default) != SKCodecResult.Success)
        {
            return null;
        }

        using var resized = retain == decode ? null : bitmap.Resize(retain, ImageSampling);
        if (retain != decode && resized is null)
            return null;

        return CacheImage(key, resized ?? bitmap, origin);
    }

    private CachedImage? DecodeSvg(ImageRequest request)
    {
        using var stream = File.OpenRead(request.Path);
        using var svg = new SKSvg();
        if (svg.Load(stream) is not { } picture)
            return null;
        var bounds = picture.CullRect;
        if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height) || bounds.Width <= 0 || bounds.Height <= 0)
            return null;

        double scale = Math.Min(request.Width / (double)bounds.Width, request.Height / (double)bounds.Height);
        int width = Math.Max(1, (int)Math.Round(bounds.Width * scale));
        int height = Math.Max(1, (int)Math.Round(bounds.Height * scale));
        long bytes = ImageBytes(new SKSizeI(width, height));
        if (bytes > ImageCacheBudget)
        {
            double budgetScale = Math.Sqrt((double)ImageCacheBudget / bytes);
            width = Math.Max(1, (int)(width * budgetScale));
            height = Math.Max(1, (int)(height * budgetScale));
            bytes = ImageBytes(new SKSizeI(width, height));
        }

        var key = new ImageKey(request.Path, width, height);
        if (FindCachedImage(key) is { } cached)
            return cached;
        ReserveImage(bytes);

        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul)))
            return null;
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            float scaleX = width / bounds.Width;
            float scaleY = height / bounds.Height;
            if (!float.IsFinite(bounds.Left) || !float.IsFinite(bounds.Top) ||
                !float.IsFinite(scaleX) || !float.IsFinite(scaleY))
                return null;
            canvas.Scale(scaleX, scaleY);
            canvas.Translate(-bounds.Left, -bounds.Top);
            canvas.DrawPicture(picture);
        }
        return CacheImage(key, bitmap, SKEncodedOrigin.TopLeft);
    }

    private void ReserveImage(long bytes)
    {
        while (_imageUseOrder.Last is { } lru &&
            (RasterImageCacheBytes + bytes > ImageCacheBudget || _imageCache.Count >= MaximumCachedImages))
        {
            _imageUseOrder.RemoveLast();
            _imageCache.Remove(lru.Value.Key);
            RasterImageCacheBytes -= lru.Value.Bytes;
            lru.Value.Image.Dispose();
        }
    }

    private CachedImage? CacheImage(ImageKey key, SKBitmap pixels, SKEncodedOrigin origin)
    {
        // An immutable bitmap can share its pixels with the raster image.
        pixels.SetImmutable();
        var image = SKImage.FromBitmap(pixels);
        if (image is null)
            return null;

        var entry = new CachedImage(key, image, origin, (long)pixels.Width * pixels.Height * 4);
        _imageCache.Add(key, _imageUseOrder.AddFirst(entry));
        RasterImageCacheBytes += entry.Bytes;
        return entry;
    }

    private static (SKSizeI Decode, SKSizeI Retain) GetImageDimensions(SKCodec codec, SKImageInfo source,
        ImageRequest request,
        SKEncodedOrigin origin)
    {
        bool transpose = IsTransposed(origin);
        float x = (float)request.Width / (transpose ? source.Height : source.Width);
        float y = (float)request.Height / (transpose ? source.Width : source.Height);
        float targetScale = request.Fit == ImageFit.Contain ? Math.Min(x, y) : Math.Max(x, y);
        float budgetScale = (float)Math.Sqrt((double)ImageCacheBudget / (4d * source.Width * source.Height));
        float scale = Math.Min(1, Math.Min(targetScale, budgetScale));
        var decode = codec.GetScaledDimensions(scale);
        // Codecs such as JPEG may round up to a native scale step. Try smaller sizes before rejecting it.
        for (int i = 0; i < 4 && ImageBytes(decode) > ImageCacheBudget; i++)
            decode = codec.GetScaledDimensions(scale *= .5f);

        var target = request.Fit == ImageFit.Stretch
            ? new SKSizeI(transpose ? request.Height : request.Width, transpose ? request.Width : request.Height)
            : new SKSizeI(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)));
        // PNG and some other formats decode at full size even for a small destination.
        return (decode, new SKSizeI(Math.Min(decode.Width, target.Width), Math.Min(decode.Height, target.Height)));
    }

    private static long ImageBytes(SKSizeI size) => (long)size.Width * size.Height * 4;

    private static SKRect FitImage(SKRect rect, ImageFit fit, int width, int height)
    {
        if (fit == ImageFit.Stretch)
            return rect;

        float x = rect.Width / width;
        float y = rect.Height / height;
        float scale = fit == ImageFit.Cover ? Math.Max(x, y) : Math.Min(x, y);
        float targetWidth = width * scale;
        float targetHeight = height * scale;
        return SKRect.Create(rect.MidX - targetWidth / 2, rect.MidY - targetHeight / 2, targetWidth, targetHeight);
    }

    private static int ResolutionBucket(float value) =>
        (int)Math.Ceiling(Math.Min(value, MaximumTargetPixels) / ResolutionIncrement) * ResolutionIncrement;

    private static bool IsTransposed(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or
            SKEncodedOrigin.LeftBottom;

    private static SKMatrix ExifTransform(SKEncodedOrigin origin) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, 1, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, 1, 0, -1, 1, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, 1, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, 1, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, 1, -1, 0, 1, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, 1, 0, 0, 1),
        _ => SKMatrix.Identity
    };

    private void DisposeImages()
    {
        foreach (var entry in _imageUseOrder)
            entry.Image.Dispose();

        _imageUseOrder.Clear();
        _imageCache.Clear();
        _imageRequests.Clear();
        _unavailableImages.Clear();
        RasterImageCacheBytes = 0;
    }

    private readonly record struct ImageRequest(string Path, ImageFit Fit, int Width, int Height);
    private readonly record struct ImageKey(string Path, int Width, int Height);
    private readonly record struct CachedImage(ImageKey Key, SKImage Image, SKEncodedOrigin Origin, long Bytes);
}
