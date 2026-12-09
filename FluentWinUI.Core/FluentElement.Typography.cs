namespace FluentWinUI.Core;

public sealed partial class FluentElement
{
    private TextStyle _typography = new();
    private TextAlignment _textAlignment;

    public FluentElement Font(string family, float? size = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (size is float value)
            FontSize(value);

        _typography = _typography with { Family = family, FontPath = null, FaceIndex = 0 };
        return this;
    }

    /// <summary>Loads a font file. Relative paths are resolved from the application directory.</summary>
    public FluentElement FontFile(string path, float? size = null, int faceIndex = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfNegative(faceIndex);
        string fullPath = Path.GetFullPath(path, AppContext.BaseDirectory);
        if (size is float value)
            FontSize(value);

        _typography = _typography with { FontPath = fullPath, FaceIndex = faceIndex };
        return this;
    }

    public FluentElement FontSize(float size)
    {
        RequirePositiveFinite(size, nameof(size));
        _typography = _typography with { Size = size };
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

    public FluentElement LineHeight(float? height)
    {
        if (height is float value)
            RequirePositiveFinite(value, nameof(height));

        _typography = _typography with { LineHeight = height };
        return this;
    }

    public FluentElement LetterSpacing(float spacing)
    {
        if (!float.IsFinite(spacing))
            throw new ArgumentOutOfRangeException(nameof(spacing));

        _typography = _typography with { LetterSpacing = spacing };
        return this;
    }

    public FluentElement TextAlign(TextAlignment alignment)
    {
        if (!Enum.IsDefined(alignment))
            throw new ArgumentOutOfRangeException(nameof(alignment));

        _textAlignment = alignment;
        return this;
    }

    private static void RequirePositiveFinite(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(name);
    }
}
