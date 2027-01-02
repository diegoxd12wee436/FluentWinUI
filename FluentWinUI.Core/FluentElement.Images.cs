namespace FluentWinUI.Core;

public enum ImageFit { Cover, Contain, Stretch }

public readonly record struct ElementImage(string Path, ImageFit Fit);
internal readonly record struct ImageRegion(int X, int Y, int Width, int Height);
internal readonly record struct ImageBorders(int Left, int Top, int Right, int Bottom, float PixelsPerDip);
internal sealed record ImageSections(ImageRegion? Region = null, ImageBorders? Borders = null);
internal readonly record struct ElementIcon(ElementImage Source, float Size, float Gap);

public partial class FluentElement
{
    private ElementImage? _image;
    private ImageSections? _imageSections;
    private ElementIcon? _icon;

    /// <summary>Places a local SVG or raster image to the left of the label. Size and gap are in DIPs.</summary>
    public FluentElement Icon(string path, double size = 16, double gap = 8)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _icon = new(new ElementImage(Path.GetFullPath(path, AppContext.BaseDirectory), ImageFit.Contain),
            FluentNumber.Positive(size, nameof(size)), FluentNumber.NonNegative(gap, nameof(gap)));
        return this;
    }

    public FluentElement Image(string path, ImageFit fit = ImageFit.Cover) => ImageFile(path, fit);

    /// <summary>Displays a local image. Resolve relative paths from the application directory.</summary>
    public FluentElement ImageFile(string path, ImageFit fit = ImageFit.Cover)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Enum.IsDefined(fit))
            throw new ArgumentOutOfRangeException(nameof(fit));

        _image = new ElementImage(Path.GetFullPath(path, AppContext.BaseDirectory), fit);
        _imageSections = null;
        return this;
    }

    /// <summary>Use a rectangular sprite in the current raster image. Coordinates are original source pixels.</summary>
    public FluentElement Atlas(int x, int y, int width, int height)
    {
        if (_image is null) throw new InvalidOperationException("Call Image before Atlas.");
        if (x < 0 || y < 0 || width <= 0 || height <= 0 ||
            (long)x + width > int.MaxValue || (long)y + height > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width), "The sprite rectangle must be positive and representable.");
        _imageSections = new(new(x, y, width, height), _imageSections?.Borders);
        return this;
    }

    /// <summary>Keep the same corner thickness on every side while stretching the image's middle.</summary>
    public FluentElement NineSlice(int border, double pixelsPerDip = 1) =>
        NineSlice(border, border, border, border, pixelsPerDip);

    /// <summary>Keep each corner proportional, with independent border sizes in source pixels.
    /// Use pixelsPerDip: 2 for an asset drawn at twice its intended logical resolution. Stretches to fill.</summary>
    public FluentElement NineSlice(int left, int top, int right, int bottom, double pixelsPerDip = 1)
    {
        if (_image is null) throw new InvalidOperationException("Call Image before NineSlice.");
        if (left < 0 || top < 0 || right < 0 || bottom < 0)
            throw new ArgumentOutOfRangeException(nameof(left), "Borders cannot be negative.");
        float density = FluentNumber.Positive(pixelsPerDip, nameof(pixelsPerDip));
        _imageSections = new(_imageSections?.Region, new(left, top, right, bottom, density));
        return this;
    }
}
