namespace FluentWinUI.Core;

public partial class FluentElement
{
    private TextStyle _typography = new();
    private TextAlignment _textAlignment;

    public FluentElement Font(double size, TextWeight? weight = null)
    {
        float points = FluentNumber.Positive(size, nameof(size));
        if (weight.HasValue && !Enum.IsDefined(weight.Value))
            throw new ArgumentOutOfRangeException(nameof(weight));
        _typography = _typography with { Size = points, Weight = weight ?? _typography.Weight };
        return this;
    }

    public FluentElement Wrap(bool enabled = true) => WrapText(enabled);
    public FluentElement Ellipsis(bool enabled = true) => TextEllipsis(enabled);

    public FluentElement Font(string family, double? size = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (size is double value)
            FontSize(value);

        _typography = _typography with { Family = family, FontPath = null, FaceIndex = 0 };
        return this;
    }

    /// <summary>Loads a font file. Relative paths are resolved from the application directory.</summary>
    public FluentElement FontFile(string path, double? size = null, int faceIndex = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfNegative(faceIndex);
        string fullPath = Path.GetFullPath(path, AppContext.BaseDirectory);
        if (size is double value)
            FontSize(value);

        _typography = _typography with { FontPath = fullPath, FaceIndex = faceIndex };
        return this;
    }

    public FluentElement FontSize(double size)
    {
        _typography = _typography with { Size = FluentNumber.Positive(size, nameof(size)) };
        return this;
    }

    public FluentElement FontWeight(TextWeight weight)
    {
        if (!Enum.IsDefined(weight))
            throw new ArgumentOutOfRangeException(nameof(weight));

        _typography = _typography with { Weight = weight };
        return this;
    }

    public FluentElement Bold(bool enabled = true) =>
        FontWeight(enabled ? TextWeight.Bold : TextWeight.Normal);

    public FluentElement Italic(bool enabled = true)
    {
        _typography = _typography with { Italic = enabled };
        return this;
    }

    public FluentElement LineHeight(double? height)
    {
        float? lineHeight = height is double value ? FluentNumber.Positive(value, nameof(height)) : null;
        _typography = _typography with { LineHeight = lineHeight };
        return this;
    }

    public FluentElement LetterSpacing(double spacing)
    {
        _typography = _typography with { LetterSpacing = FluentNumber.Finite(spacing, nameof(spacing)) };
        return this;
    }

    public FluentElement WrapText(bool enabled = true)
    {
        _typography = _typography with { Wrap = enabled };
        return this;
    }

    public FluentElement TextEllipsis(bool enabled = true)
    {
        _typography = _typography with { Ellipsis = enabled };
        return this;
    }

    public FluentElement TextAlign(TextAlignment alignment)
    {
        if (!Enum.IsDefined(alignment))
            throw new ArgumentOutOfRangeException(nameof(alignment));

        _textAlignment = alignment;
        return this;
    }
}
