namespace FluentWinUI.Core;

internal enum LayoutMode { Vertical, Horizontal, Grid, Overlay }

internal readonly record struct LayoutPadding(float Left, float Top, float Right, float Bottom);

internal readonly record struct ElementLayout(
    LayoutMode Mode, float? Width, float? Height, float Gap, LayoutPadding Padding, float MinColumnWidth);

public sealed partial class FluentElement
{
    private ElementLayout _layout = new(LayoutMode.Vertical, null, null, 8, default, 160);

    public FluentElement VStack(float? gap = null) => SetLayout(LayoutMode.Vertical, gap);

    /// <summary>Arranges children in one row. Children without a width share the remaining space.</summary>
    public FluentElement HStack(float? gap = null) => SetLayout(LayoutMode.Horizontal, gap);

    /// <summary>Fits as many columns as the available width allows.</summary>
    public FluentElement Grid(float minColumnWidth = 160, float? gap = null)
    {
        RequirePositiveFinite(minColumnWidth, nameof(minColumnWidth));
        SetLayout(LayoutMode.Grid, gap);
        _layout = _layout with { MinColumnWidth = minColumnWidth };
        return this;
    }

    /// <summary>Arranges children at the same origin in their order of insertion.</summary>
    public FluentElement Overlay() => SetLayout(LayoutMode.Overlay, null);

    public FluentElement Size(float width, float height)
    {
        RequireLayoutDimension(width, nameof(width));
        RequireLayoutDimension(height, nameof(height));
        _layout = _layout with { Width = width, Height = height };
        return this;
    }

    public FluentElement Width(float width)
    {
        RequireLayoutDimension(width, nameof(width));
        _layout = _layout with { Width = width };
        return this;
    }

    public FluentElement Height(float height)
    {
        RequireLayoutDimension(height, nameof(height));
        _layout = _layout with { Height = height };
        return this;
    }

    public FluentElement Gap(float gap)
    {
        RequireLayoutDimension(gap, nameof(gap));
        _layout = _layout with { Gap = gap };
        return this;
    }

    public FluentElement Padding(float all) => Padding(all, all);

    public FluentElement Padding(float horizontal, float vertical) =>
        Padding(horizontal, vertical, horizontal, vertical);

    public FluentElement Padding(float left, float top, float right, float bottom)
    {
        RequireLayoutDimension(left, nameof(left));
        RequireLayoutDimension(top, nameof(top));
        RequireLayoutDimension(right, nameof(right));
        RequireLayoutDimension(bottom, nameof(bottom));
        _layout = _layout with { Padding = new LayoutPadding(left, top, right, bottom) };
        return this;
    }

    private FluentElement SetLayout(LayoutMode mode, float? gap)
    {
        if (gap is float value)
            Gap(value);

        _layout = _layout with { Mode = mode };
        return this;
    }

    private static void RequireLayoutDimension(float value, string name)
    {
        if (!float.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name);
    }
}
