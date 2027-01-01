namespace FluentWinUI.Core;

public static partial class Fluent
{
    public static FluentElement Circle(double diameter, ColorRef? color = null, string? id = null)
    {
        var element = FluentElement.CreateCircle(diameter, id: id).WithCompactDefaults();
        if (color is { } fill) element.SetCompactBackground(fill);
        return element;
    }
}
