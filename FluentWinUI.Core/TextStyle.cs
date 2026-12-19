namespace FluentWinUI.Core;

public enum TextWeight
{
    Thin = 100,
    ExtraLight = 200,
    Light = 300,
    Normal = 400,
    Medium = 500,
    SemiBold = 600,
    Bold = 700,
    ExtraBold = 800,
    Black = 900
}

public enum TextAlignment { Auto, Left, Center, Right }

public readonly record struct TextStyle
{
    public TextStyle() { }

    public string Family { get; internal init; } = "Segoe UI";
    public string? FontPath { get; internal init; }
    public int FaceIndex { get; internal init; }
    public float Size { get; internal init; } = 15;
    public TextWeight Weight { get; internal init; } = TextWeight.Normal;
    public bool Italic { get; internal init; }
    public float? LineHeight { get; internal init; }
    public float LetterSpacing { get; internal init; }
    public bool Wrap { get; internal init; }
    public bool Ellipsis { get; internal init; }
}

public readonly record struct TextMeasurement(float Width, float Height);

public interface ITextMeasurer
{
    /// <summary>Opt into retained measurements. Change the version when identical inputs
    /// can produce different metrics. The default remeasures on every layout.</summary>
    long? MeasurementVersion => null;

    TextMeasurement MeasureText(string text, TextStyle style);

    TextMeasurement MeasureText(string text, TextStyle style, float maxWidth, float maxHeight) =>
        MeasureText(text, style);
}
