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
    private readonly SemaphoreSlim _preloads = new(2);
    private bool _imagesDisposed;
    private long _imageGeneration;
    private static readonly StringComparer ImagePathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private const int SvgBudget = 2 * 1024 * 1024;
    private readonly LruCache<(string Path, long Stamp, long Length), SvgSource> _vectors =
        new(16, static s => s.Owner.Dispose(), maxWeight: SvgBudget, getWeight: static s => s.Weight);
    private sealed record SvgSource(SKSvg Owner, SKPicture Picture, long Weight);
    private readonly LruCache<string, bool> _unavailableImages = new(256, comparer: ImagePathComparer);

    private LruCache<string, bool>? _unavailableExactImages;

    public long RasterImageCacheBytes { get; private set; }
    public long EstimatedSvgCacheBytes => _vectors.Weight;

    /// <summary>Releases least recently used decoded pixels up to the requested budget.
    /// Images used during the grace period stay resident, even above the target.</summary>
    public void TrimImageCache(long targetBytes, TimeSpan minimumIdle)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(targetBytes);
        if (minimumIdle < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(minimumIdle));
        lock (_imageCache)
        {
            long now = Environment.TickCount64;
            while (RasterImageCacheBytes > targetBytes && _imageUseOrder.Last is { } lru &&
                now - lru.Value.LastUse >= minimumIdle.TotalMilliseconds)
                EvictImage(lru.Value);
        }
    }

    /// <summary>Forget a changed local image, including failed decodes and SVG recordings.
    /// In-flight preloads may return false and should be retried after invalidation.</summary>
    public void InvalidateImage(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        path = Path.GetFullPath(path, AppContext.BaseDirectory);
        lock (_imageCache)
        {
            ObjectDisposedException.ThrowIf(_imagesDisposed, this);
            _imageGeneration++;
            for (var node = _imageUseOrder.First; node is not null;)
            {
                var next = node.Next;
                if (ImagePathComparer.Equals(node.Value.Key.Path, path)) EvictImage(node.Value);
                node = next;
            }
            foreach (var request in _imageRequests.Keys)
                if (ImagePathComparer.Equals(request.Path, path)) _imageRequests.Remove(request);
            _vectors.RemoveWhere(key => ImagePathComparer.Equals(key.Path, path));
            _unavailableImages.RemoveWhere(key => ImagePathComparer.Equals(key, path));
            _unavailableExactImages?.RemoveWhere(key => ImagePathComparer.Equals(key, path));
            // Force the next retained frame to repaint without disposing a
            // GPU surface outside its current graphics context.
            _retainedScene = null;
        }
    }

    /// <summary>Decode a local image before drawing it. Supply destination dimensions
    /// in physical pixels. Cancellation discards the result of an in-flight native decode.</summary>
    public async Task<bool> PreloadImageAsync(string path, float pixelWidth, float pixelHeight,
        ImageFit fit = ImageFit.Cover, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!float.IsFinite(pixelWidth) || pixelWidth <= 0) throw new ArgumentOutOfRangeException(nameof(pixelWidth));
        if (!float.IsFinite(pixelHeight) || pixelHeight <= 0) throw new ArgumentOutOfRangeException(nameof(pixelHeight));
        if (!Enum.IsDefined(fit)) throw new ArgumentOutOfRangeException(nameof(fit));
        var request = new ImageRequest(Path.GetFullPath(path, AppContext.BaseDirectory), fit,
            ResolutionBucket(pixelWidth), ResolutionBucket(pixelHeight));
        await _preloads.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            long generation;
            lock (_imageCache)
            {
                ObjectDisposedException.ThrowIf(_imagesDisposed, this);
                generation = _imageGeneration;
                if (_imageRequests.TryGetValue(request, out var key) && FindCachedImage(key).HasValue)
                    return true;
            }
            // Workers own their codecs and pixels. They never touch a canvas or GPU context of the host.
            var image = await Task.Run(() => TryDecode(request, null), cancellationToken).ConfigureAwait(false);
            lock (_imageCache)
            {
                if (cancellationToken.IsCancellationRequested || _imagesDisposed || generation != _imageGeneration)
                {
                    image?.Image.Dispose();
                    cancellationToken.ThrowIfCancellationRequested();
                    return false;
                }
                if (image is not { } entry) return false;
                Publish(request, entry);
                return true;
            }
        }
        finally { _preloads.Release(); }
    }

    private bool DrawImage(SKCanvas canvas, SKRect rect, SKRect deviceRect, ElementStyle style, float press)
    {
        if (style.Image is not { } source || canvas.QuickReject(rect))
            return false;

        if (!float.IsFinite(deviceRect.Width) || !float.IsFinite(deviceRect.Height) ||
            deviceRect.Width <= 0 || deviceRect.Height <= 0)
        {
            return false;
        }

        // Source-coordinate images must never go through the ordinary resizing/bucketing path:
        // all sprites and frames share the same full-resolution raster entry regardless of destination.
        var request = style.ImageSections is not null
            ? new ImageRequest(source.Path, ImageFit.Stretch, 0, 0)
            : new ImageRequest(source.Path, source.Fit, ResolutionBucket(deviceRect.Width),
                ResolutionBucket(deviceRect.Height));
        // A completed preload can publish from a worker. Keep the native image
        // alive through submission, including while the LRU is under pressure.
        lock (_imageCache)
        {
            if (GetImage(request) is not { } entry) return false;
            if (style.ImageSections is { } sections)
                return DrawImageSections(canvas, rect, style, press, source.Fit, sections, entry.Image);
            DrawCachedImage(canvas, rect, style, press, source, entry);
            return true;
        }
    }

    private void DrawCachedImage(SKCanvas canvas, SKRect rect, ElementStyle style, float press,
        ElementImage source, CachedImage entry)
    {
        var image = entry.Image;
        bool transpose = IsTransposed(entry.Origin);
        // Sampling resolution is an implementation detail, not the aspect ratio
        // of the authored image. Keep Contain/Cover stable across DPI/resolution buckets.
        var target = FitImage(rect, source.Fit, transpose ? entry.FitHeight : entry.FitWidth,
            transpose ? entry.FitWidth : entry.FitHeight);
        if (source.Fit != ImageFit.Stretch && (!float.IsFinite(target.Left) || !float.IsFinite(target.Top) ||
            !float.IsFinite(target.Right) || !float.IsFinite(target.Bottom) ||
            !float.IsFinite(target.Width) || !float.IsFinite(target.Height) || target.IsEmpty))
        {
            // Degenerate, unrepresentable SVG proportions should not introduce
            // invalid matrices or crashes. Preserve the previous bounded bitmap fit.
            target = FitImage(rect, source.Fit, transpose ? image.Height : image.Width,
                transpose ? image.Width : image.Height);
        }

        // Common square thumbnails that already fit within pixel-aligned bounds
        // cannot paint outside the element. Avoid a redundant canvas clip and save.
        bool clip = !CanSkipImageClip(canvas, rect, target, style.Corners);
        int saved = clip ? canvas.Save() : 0;
        try
        {
            if (clip) ClipOutline(canvas, rect, style.Corners);
            if (entry.Origin == SKEncodedOrigin.TopLeft)
            {
                canvas.DrawImage(image, target, ImageSampling);
            }
            else
            {
                int orientationSaved = canvas.Save();
                try
                {
                    canvas.Translate(target.Left, target.Top);
                    canvas.Scale(target.Width, target.Height);
                    canvas.Concat(ExifTransform(entry.Origin));
                    canvas.DrawImage(image, SKRect.Create(0, 0, 1, 1), ImageSampling);
                }
                finally { canvas.RestoreToCount(orientationSaved); }
            }
            if (press > 0)
                DrawFill(canvas, target, 0, new SKColor(0, 0, 0, (byte)(38 * Math.Clamp(press, 0, 1))));
        }
        finally
        {
            if (clip) canvas.RestoreToCount(saved);
        }
    }

    private static bool CanSkipImageClip(SKCanvas canvas, SKRect rect, SKRect target, ElementCornerRadii corners)
    {
        if (!corners.IsSquare || target.Left < rect.Left || target.Top < rect.Top ||
            target.Right > rect.Right || target.Bottom > rect.Bottom)
            return false;

        var matrix = canvas.TotalMatrix;
        if (matrix.SkewX != 0 || matrix.SkewY != 0 || matrix.Persp0 != 0 || matrix.Persp1 != 0 ||
            matrix.Persp2 != 1 || matrix.ScaleX <= 0 || matrix.ScaleY <= 0)
            return false;

        var device = matrix.MapRect(rect);
        return Integral(device.Left) && Integral(device.Top) && Integral(device.Right) && Integral(device.Bottom);

        static bool Integral(float pixel) => float.IsFinite(pixel) && pixel == MathF.Floor(pixel);
    }

    private CachedImage? GetImage(ImageRequest request)
    {
        if (_imageRequests.TryGetValue(request, out var key) && FindCachedImage(key) is { } cached)
            return cached;
        // Exact atlas decoding has stricter limits than the ordinary thumbnail path.
        // Do not blacklist a usable normal image merely because it cannot be an atlas.
        var failures = request.ExactPixels
            ? (_unavailableExactImages ??= new(64, comparer: ImagePathComparer))
            : _unavailableImages;
        if (failures.TryGetValue(request.Path, out _)) return null;

        if (TryDecode(request, this) is not { } entry)
        {
            failures.Add(request.Path, true);
            Trace.TraceWarning("FluentWinUI could not decode image '{0}' within the image resource limits.", request.Path);
            return null;
        }

        return Publish(request, entry);
    }

    private CachedImage Publish(ImageRequest request, CachedImage entry)
    {
        if (FindCachedImage(entry.Key) is { } existing)
        {
            if (!ReferenceEquals(existing.Image, entry.Image)) entry.Image.Dispose();
            entry = existing;
        }
        else
            Insert(entry);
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

        node.Value = node.Value with { LastUse = Environment.TickCount64 };
        return node.Value;
    }

    private static CachedImage? TryDecode(ImageRequest request, SkiaRenderer? owner)
    {
        try { return DecodeImage(request, owner); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException or FormatException)
        {
            return null;
        }
    }

    private static CachedImage? DecodeImage(ImageRequest request, SkiaRenderer? owner)
    {
        var file = new FileInfo(request.Path);
        if (!file.Exists || file.Length > MaximumImageFileBytes)
            return null;
        if (Path.GetExtension(request.Path).Equals(".svg", StringComparison.OrdinalIgnoreCase))
            return request.ExactPixels ? null : DecodeSvg(request, file, owner);

        using var codec = SKCodec.Create(request.Path);
        if (codec is null)
            return null;

        var source = codec.Info;
        if (source.Width <= 0 || source.Height <= 0 || (long)source.Width * source.Height > MaximumSourcePixels)
            return null;

        var origin = codec.EncodedOrigin;
        if (request.ExactPixels && (origin != SKEncodedOrigin.TopLeft ||
            source.Width > MaximumTargetPixels || source.Height > MaximumTargetPixels ||
            (long)source.Width * source.Height * 4 > ImageCacheBudget))
            return null;
        var sourceSize = new SKSizeI(source.Width, source.Height);
        var (decode, retain) = request.ExactPixels ? (sourceSize, sourceSize) : GetImageDimensions(codec, source, request, origin);
        if (decode.Width <= 0 || decode.Height <= 0 || ImageBytes(decode) > ImageCacheBudget)
            return null;

        var key = new ImageKey(request.Path, retain.Width, retain.Height);
        if (owner?.FindCachedImage(key) is { } cached)
            return cached;

        var original = new ImageKey(request.Path, decode.Width, decode.Height);
        bool png = owner is not null && codec.EncodedFormat == SKEncodedImageFormat.Png &&
            retain != decode && decode.Width == source.Width && decode.Height == source.Height;
        if (png && owner!.FindCachedImage(original) is { } full)
        {
            using var input = full.Image.PeekPixels();
            using var smaller = new SKBitmap(new SKImageInfo(retain.Width, retain.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            using var outputPixels = smaller.PeekPixels();
            if (input is not null && input.ScalePixels(outputPixels, ImageSampling))
                return MakeImage(key, smaller, origin, source.Width, source.Height);
        }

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

        // Keep the source only after a second resolution is requested. Never
        // evict a working thumbnail just to store a speculative source.
        if (png && ImageBytes(decode) <= 1280 * 1024 && owner!._imageCache.Count < MaximumCachedImages - 1 &&
            owner.RasterImageCacheBytes + ImageBytes(decode) + ImageBytes(retain) <= ImageCacheBudget &&
            owner.HasOtherSize(request.Path) && !owner._imageCache.ContainsKey(original) &&
            MakeImage(original, bitmap, origin, source.Width, source.Height) is { } sourceImage)
            owner.Insert(sourceImage);
        return MakeImage(key, resized ?? bitmap, origin, source.Width, source.Height);
    }

    private bool HasOtherSize(string path)
    {
        foreach (var key in _imageCache.Keys)
            if (key.Path == path) return true;
        return false;
    }

    private static CachedImage? DecodeSvg(ImageRequest request, FileInfo file, SkiaRenderer? owner)
    {
        var key = (request.Path, file.LastWriteTimeUtc.Ticks, file.Length);
        if (owner is not null && owner._vectors.TryGetValue(key, out var vector))
            return RasterizeSvg(request, vector.Picture, owner);
        using var stream = file.OpenRead();
        var svg = new SKSvg();
        bool retained = false;
        try
        {
            if (svg.Load(stream) is not { } picture) return null;
            var result = RasterizeSvg(request, picture, owner);
            long weight = file.Length + (long)picture.ApproximateBytesUsed;
            if (result.HasValue && owner is not null && weight is > 0 and <= SvgBudget)
            {
                owner._vectors.Add(key, new(svg, picture, weight));
                retained = true;
            }
            return result;
        }
        finally
        {
            if (!retained) svg.Dispose();
        }
    }

    private static CachedImage? RasterizeSvg(ImageRequest request, SKPicture picture, SkiaRenderer? owner)
    {
        var bounds = picture.CullRect;
        if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height) || bounds.Width <= 0 || bounds.Height <= 0)
            return null;

        double fitX = request.Width / (double)bounds.Width;
        double fitY = request.Height / (double)bounds.Height;
        double scale = request.Fit == ImageFit.Cover ? Math.Max(fitX, fitY) : Math.Min(fitX, fitY);
        double targetWidth = request.Fit == ImageFit.Stretch ? request.Width : bounds.Width * scale;
        double targetHeight = request.Fit == ImageFit.Stretch ? request.Height : bounds.Height * scale;
        // Bound both dimensions and total bytes in double before narrowing to
        // integers. Very wide SVGs cannot allocate an unbounded cover bitmap.
        double budgetScale = Math.Min(1, Math.Min(MaximumTargetPixels / Math.Max(targetWidth, targetHeight),
            Math.Sqrt(ImageCacheBudget / (4d * targetWidth * targetHeight))));
        int width = Math.Max(1, (int)Math.Floor(targetWidth * budgetScale));
        int height = Math.Max(1, (int)Math.Floor(targetHeight * budgetScale));

        var key = new ImageKey(request.Path, width, height);
        if (owner?.FindCachedImage(key) is { } cached)
            return cached;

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
        return MakeImage(key, bitmap, SKEncodedOrigin.TopLeft, bounds.Width, bounds.Height);
    }

    private void ReserveImage(long bytes)
    {
        while (_imageUseOrder.Last is { } lru &&
            (RasterImageCacheBytes + bytes > ImageCacheBudget || _imageCache.Count >= MaximumCachedImages))
            EvictImage(lru.Value);
    }

    private void EvictImage(CachedImage image)
    {
        if (!_imageCache.Remove(image.Key, out var node)) return;
        _imageUseOrder.Remove(node);
        RasterImageCacheBytes -= image.Bytes;
        image.Image.Dispose();
    }

    private static CachedImage? MakeImage(ImageKey key, SKBitmap pixels, SKEncodedOrigin origin,
        float naturalWidth, float naturalHeight)
    {
        // An immutable bitmap can share its pixels with the raster image.
        pixels.SetImmutable();
        var image = SKImage.FromBitmap(pixels);
        if (image is null)
            return null;

        // Preserve the legacy arithmetic when the decoded aspect is already
        // exact. Otherwise remember the natural size rather than rounding it again.
        bool sameAspect = (double)naturalWidth * pixels.Height == (double)naturalHeight * pixels.Width;
        return new CachedImage(key, image, origin,
            sameAspect ? pixels.Width : naturalWidth, sameAspect ? pixels.Height : naturalHeight,
            (long)pixels.Width * pixels.Height * 4);
    }

    private void Insert(CachedImage entry)
    {
        ReserveImage(entry.Bytes);
        entry = entry with { LastUse = Environment.TickCount64 };
        _imageCache.Add(entry.Key, _imageUseOrder.AddFirst(entry));
        RasterImageCacheBytes += entry.Bytes;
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

    private static SKRect FitImage(SKRect rect, ImageFit fit, float width, float height)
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
        lock (_imageCache)
        {
            _imagesDisposed = true;
            foreach (var entry in _imageUseOrder)
                entry.Image.Dispose();
            _vectors.Clear();
            _imageUseOrder.Clear();
            _imageCache.Clear();
            _imageRequests.Clear();
            _unavailableImages.Clear();
            _unavailableExactImages?.Clear();
            RasterImageCacheBytes = 0;
        }
    }

    private readonly record struct ImageRequest(string Path, ImageFit Fit, int Width, int Height)
    {
        internal bool ExactPixels => Width == 0 && Height == 0;
    }
    private readonly record struct ImageKey(string Path, int Width, int Height);
    private readonly record struct CachedImage(ImageKey Key, SKImage Image, SKEncodedOrigin Origin,
        float FitWidth, float FitHeight, long Bytes, long LastUse = 0);
}
