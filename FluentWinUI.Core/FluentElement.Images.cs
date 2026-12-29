namespace FluentWinUI.Core;

public enum ImageFit { Cover, Contain, Stretch }

public readonly record struct ElementImage(string Path, ImageFit Fit);
internal readonly record struct ElementIcon(ElementImage Source, float Size, float Gap);

public partial class FluentElement
{
    private ElementImage? _image;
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
        return this;
    }
}
