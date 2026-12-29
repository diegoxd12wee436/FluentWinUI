namespace FluentWinUI.Core;

/// <summary>Configures the arrangement of children at a container breakpoint.</summary>
public sealed class ResponsiveLayout
{
    private LayoutMode? _mode;
    private float? _gap;
    private GridTrack[]? _columns;
    private GridTrack[]? _rows;
    private float? _minColumnWidth;

    internal ResponsiveLayout() { }

    public ResponsiveLayout VStack(double? gap = null) => SetMode(LayoutMode.Vertical, gap);
    public ResponsiveLayout HStack(double? gap = null) => SetMode(LayoutMode.Horizontal, gap);
    public ResponsiveLayout Flow(double? gap = null) => SetMode(LayoutMode.Flow, gap);
    public ResponsiveLayout Overlay() => SetMode(LayoutMode.Overlay, null);

    /// <summary>Fits as many equal columns as the available width and gap allow.</summary>
    public ResponsiveLayout AutoGrid(double minColumnWidth = 160, double? gap = null)
    {
        float width = FluentNumber.Positive(minColumnWidth, nameof(minColumnWidth));
        SetMode(LayoutMode.Grid, gap);
        _columns = null;
        _rows = null;
        _minColumnWidth = width;
        return this;
    }

    public ResponsiveLayout Grid(double minColumnWidth = 160, double? gap = null) => AutoGrid(minColumnWidth, gap);

    public ResponsiveLayout Grid(string columns, double? gap) => Grid(columns, gap, rows: null);

    public ResponsiveLayout Grid(string columns, double? gap = null, string? rows = null)
    {
        var tracks = GridTrack.Parse(columns, nameof(columns));
        var rowTracks = rows is null ? null : GridTrack.Parse(rows, nameof(rows));
        SetMode(LayoutMode.Grid, gap);
        _columns = tracks;
        _rows = rowTracks;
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
        new(condition, _mode, _gap, _columns, _rows, _minColumnWidth);
}

internal readonly record struct ResponsiveRule(Func<double, bool> Condition, LayoutMode? Mode,
    float? Gap, GridTrack[]? Columns, GridTrack[]? Rows, float? MinColumnWidth)
{
    public ElementLayout Apply(ElementLayout layout) => layout with
    {
        Mode = Mode ?? layout.Mode,
        Gap = Gap ?? layout.Gap,
        Columns = Mode == LayoutMode.Grid ? Columns : layout.Columns,
        Rows = Mode == LayoutMode.Grid ? Rows : layout.Rows,
        MinColumnWidth = Mode == LayoutMode.Grid && MinColumnWidth is { } width ? width : layout.MinColumnWidth
    };
}
