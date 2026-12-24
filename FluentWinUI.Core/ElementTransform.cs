namespace FluentWinUI.Core;

/// <summary>Paint transform in DIPs with a pivot expressed as a fraction of the element's bounds.</summary>
public readonly record struct ElementTransform(float Rotation, float TranslationX, float TranslationY,
    float ScaleX, float ScaleY, float PivotX, float PivotY)
{
    public static ElementTransform Identity { get; } = new(0, 0, 0, 1, 1, .5f, .5f);

    public bool IsIdentity =>
        Rotation == 0 && TranslationX == 0 && TranslationY == 0 && ScaleX == 1 && ScaleY == 1;
}
