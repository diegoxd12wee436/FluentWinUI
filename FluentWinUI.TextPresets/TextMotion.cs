using FluentWinUI.Core;
namespace FluentWinUI.TextPresets;

public enum TextMotion
{
    Typewriter, MaskRise, ScrambleDecode, GradientFlow, WordStagger, BlurIn, LetterBounce,
    MarkerHighlight, NumberCountUp, RotatingWord, TrackingExpand, OutlineToFill, RgbGlitch,
    Wave, LetterFlip, SquiggleUnderline, Extrude3D, ZoomPunch, StrikeReplace, SplitHalves
}

/// <summary>Pass only the values your design overrides. Colors may be theme tokens.</summary>
public sealed record TextLook(double Size = 15, TextWeight Weight = TextWeight.Normal, ColorRef? Color = null,
    bool Wrap = false, string? Family = null, TextAlignment Align = TextAlignment.Left)
{
    internal FluentElement Label(string text, bool hidden = false, string? id = null)
    {
        if (!double.IsFinite(Size) || Size is <= 0 or > 2048)
            throw new ArgumentOutOfRangeException(nameof(Size), "Use a font size in (0, 2048] DIPs.");
        var node = Fluent.Text(text, Size, Weight, hidden ? new ColorRef(new UiColor(0, 0, 0, 0)) : Color, wrap: Wrap, id: id);
        if (Family is not null) node.Font(Family, Size);
        return node.TextAlign(Align);
    }
}

