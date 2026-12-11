namespace FluentWinUI.Core;

internal enum LayoutMode { Vertical, Horizontal, Grid, Overlay, CenteredStrip }

internal readonly record struct LayoutPadding(float Left, float Top, float Right, float Bottom);

internal readonly record struct ElementLayout(
    LayoutMode Mode, float? Width, float? Height, float Gap, LayoutPadding Padding, float MinColumnWidth)
{
    public (Func<int> Selection, float ItemWidthRatio, Func<double>? Offset) Strip { get; init; }
}

public sealed partial class FluentElement
{
    private ElementLayout _layout = new(LayoutMode.Vertical, null, null, 8, default, 160);

    public FluentElement VStack(double? gap = null) => SetLayout(LayoutMode.Vertical, gap);

    /// <summary>Arranges children in one row. Children without a width share the remaining space.</summary>
    public FluentElement HStack(double? gap = null) => SetLayout(LayoutMode.Horizontal, gap);

    /// <summary>Fits as many columns as the available width allows.</summary>
    public FluentElement Grid(double minColumnWidth = 160, double? gap = null)
    {
        float columnWidth = FluentNumber.Positive(minColumnWidth, nameof(minColumnWidth));
        SetLayout(LayoutMode.Grid, gap);
        _layout = _layout with { MinColumnWidth = columnWidth };
        return this;
    }

    /// <summary>Arranges children at the same origin in their order of insertion.</summary>
    public FluentElement Overlay() => SetLayout(LayoutMode.Overlay, null);

    /// <summary>Centers the selected child in a clipped horizontal strip with cyclic ordering.</summary>
    /// <remarks>Invalidate the scene layout after changing the selected index.</remarks>
    public FluentElement CenteredStrip(Func<int> selection, double itemWidthRatio = .5, double gap = 12) =>
        CenteredStrip(selection, offset: null, itemWidthRatio, gap);

    /// <summary>Centers the selected child with an optional horizontal offset in layout units.</summary>
    /// <remarks>Invalidate the scene layout after changing the selected index or offset.</remarks>
    public FluentElement CenteredStrip(Func<int> selection, Func<double>? offset, double itemWidthRatio = .5, double gap = 12)
    {
        ArgumentNullException.ThrowIfNull(selection);
        float ratio = FluentNumber.Positive(itemWidthRatio, nameof(itemWidthRatio));
        if (itemWidthRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(itemWidthRatio));

        SetLayout(LayoutMode.CenteredStrip, gap);
        _layout = _layout with { Strip = (selection, ratio, offset) };
        return this;
    }

    public FluentElement Size(double width, double height)
    {
        _layout = _layout with
        {
            Width = FluentNumber.NonNegative(width, nameof(width)), Height = FluentNumber.NonNegative(height, nameof(height))
        };
        return this;
    }

    public FluentElement Width(double width)
    {
        _layout = _layout with { Width = FluentNumber.NonNegative(width, nameof(width)) };
        return this;
    }

    public FluentElement Height(double height)
    {
        _layout = _layout with { Height = FluentNumber.NonNegative(height, nameof(height)) };
        return this;
    }

    public FluentElement Gap(double gap)
    {
        _layout = _layout with { Gap = FluentNumber.NonNegative(gap, nameof(gap)) };
        return this;
    }

    public FluentElement Padding(double all) => Padding(all, all);

    public FluentElement Padding(double horizontal, double vertical) =>
        Padding(horizontal, vertical, horizontal, vertical);

    public FluentElement Padding(double left, double top, double right, double bottom)
    {
        var padding = new LayoutPadding(FluentNumber.NonNegative(left, nameof(left)), FluentNumber.NonNegative(top, nameof(top)),
            FluentNumber.NonNegative(right, nameof(right)), FluentNumber.NonNegative(bottom, nameof(bottom)));
        _layout = _layout with { Padding = padding };
        return this;
    }

    private FluentElement SetLayout(LayoutMode mode, double? gap)
    {
        if (gap is double value)
            Gap(value);

        _layout = _layout with { Mode = mode };
        return this;
    }
}
