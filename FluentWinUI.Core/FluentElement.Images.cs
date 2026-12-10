namespace FluentWinUI.Core;

public enum ImageFit { Cover, Contain, Stretch }

public readonly record struct ElementImage(string Path, ImageFit Fit);

public sealed partial class FluentElement
{
    private ElementImage? _image;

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
