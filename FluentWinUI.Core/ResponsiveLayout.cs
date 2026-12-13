namespace FluentWinUI.Core;

/// <summary>Configures the arrangement of children at a container breakpoint.</summary>
public sealed class ResponsiveLayout
{
    private LayoutMode? _mode;
    private float? _gap;
    private GridTrack[]? _columns;
    private float? _minColumnWidth;

    internal ResponsiveLayout() { }

    public ResponsiveLayout VStack(double? gap = null) => SetMode(LayoutMode.Vertical, gap);
    public ResponsiveLayout HStack(double? gap = null) => SetMode(LayoutMode.Horizontal, gap);
    public ResponsiveLayout Overlay() => SetMode(LayoutMode.Overlay, null);

    public ResponsiveLayout Grid(double minColumnWidth = 160, double? gap = null)
    {
        float width = FluentNumber.Positive(minColumnWidth, nameof(minColumnWidth));
        SetMode(LayoutMode.Grid, gap);
        _columns = null;
        _minColumnWidth = width;
        return this;
    }

    public ResponsiveLayout Grid(string columns, double? gap = null)
    {
        var tracks = GridTrack.Parse(columns);
        SetMode(LayoutMode.Grid, gap);
        _columns = tracks;
        _minColumnWidth = null;
        return this;
    }

    public ResponsiveLayout Gap(double gap)
    {
        _gap = FluentNumber.NonNegative(gap, nameof(gap));
        return this;
    }

    private ResponsiveLayout SetMode(LayoutMode mode, double? gap)
    {
        if (gap is { } value)
            Gap(value);
        _mode = mode;
        return this;
    }

    internal ResponsiveRule CreateRule(Func<double, bool> condition) =>
        new(condition, _mode, _gap, _columns, _minColumnWidth);
}

internal readonly record struct ResponsiveRule(Func<double, bool> Condition, LayoutMode? Mode,
    float? Gap, GridTrack[]? Columns, float? MinColumnWidth)
{
    public ElementLayout Apply(ElementLayout layout) => layout with
    {
        Mode = Mode ?? layout.Mode,
        Gap = Gap ?? layout.Gap,
        Columns = Mode == LayoutMode.Grid ? Columns : layout.Columns,
        MinColumnWidth = Mode == LayoutMode.Grid && MinColumnWidth is { } width ? width : layout.MinColumnWidth
    };
}
