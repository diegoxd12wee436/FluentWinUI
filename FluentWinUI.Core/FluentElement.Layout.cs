namespace FluentWinUI.Core;

internal enum LayoutMode { Vertical, Horizontal, Grid, Overlay, CenteredStrip, Flow }

public enum ElementVisibility { Visible, Hidden, Collapsed }

public enum Align { Start, Center, End, Stretch }

internal readonly record struct LayoutPadding(float Left, float Top, float Right, float Bottom);

internal readonly record struct ElementLayout(
    LayoutMode Mode, float? Width, float? Height, float Gap, LayoutPadding Padding, float MinColumnWidth)
{
    public (Func<int> Selection, float ItemWidthRatio, Func<double>? Offset, float MinimumItemWidth) Strip { get; init; }
    public LayoutPadding Margin { get; init; }
    public GridTrack[]? Columns { get; init; }
    public GridTrack[]? Rows { get; init; }
    public GridCell? Cell { get; init; }
    public bool IsSpacer { get; init; }
    public float FlowWeight { get; init; }
    public ElementVisibility Visibility { get; init; }
    public Func<ElementVisibility>? ResolveVisibility { get; init; }
    public bool IsEnabled { get; init; } = true;
    public Func<bool>? ResolveEnabled { get; init; }
    public float Opacity { get; init; } = 1;
    public float MinimumWidth { get; init; }
    public float? MaximumWidth { get; init; }
    public float MinimumHeight { get; init; }
    public float? MaximumHeight { get; init; }
    public Align? HorizontalAlignment { get; init; }
    public Align? VerticalAlignment { get; init; }
    public Func<double, bool>? WidthVisibility { get; init; }
    public ResponsiveRule[]? ResponsiveRules { get; init; }

    public double ConstrainWidth(double width) => Math.Clamp(width, MinimumWidth, MaximumWidth ?? float.MaxValue);
    public double ConstrainHeight(double height) => Math.Clamp(height, MinimumHeight, MaximumHeight ?? float.MaxValue);
}

public partial class FluentElement
{
    private ElementLayout _layout = new(LayoutMode.Vertical, null, null, 8, default, 160);

    /// <summary>Enables or disables this element and its descendants.</summary>
    public FluentElement Enabled(bool enabled)
    {
        _layout = _layout with { IsEnabled = enabled, ResolveEnabled = null };
        return this;
    }

    /// <summary>Reads whether this element and its descendants can receive input when the scene refreshes.</summary>
    public FluentElement Enabled(Func<bool> enabled)
    {
        ArgumentNullException.ThrowIfNull(enabled);
        _layout = _layout with { IsEnabled = true, ResolveEnabled = enabled };
        return this;
    }

    /// <summary>Creates an element that expands into free space in a horizontal or fixed-height vertical stack.</summary>
    public static FluentElement Spacer(string id)
    {
        var spacer = Design(id);
        spacer._layout = spacer._layout with { IsSpacer = true };
        return spacer;
    }

    public FluentElement VStack(double? gap = null) => SetLayout(LayoutMode.Vertical, gap);

    /// <summary>Arranges children in one row. Children without a width share the remaining space.</summary>
    public FluentElement HStack(double? gap = null) => SetLayout(LayoutMode.Horizontal, gap);

    /// <summary>Fits children at their preferred widths in successive rows, using the same gap on both axes.</summary>
    public FluentElement Flow(double? gap = null) => SetLayout(LayoutMode.Flow, gap);

    /// <summary>Gives an auto-width child a proportional share of its flow row's free space, up to its maximum width.</summary>
    public FluentElement FlowGrow(double weight = 1)
    {
        _layout = _layout with { FlowWeight = FluentNumber.NonNegative(weight, nameof(weight)) };
        return this;
    }

    /// <summary>Fits as many columns as the available width allows.</summary>
    public FluentElement Grid(double minColumnWidth = 160, double? gap = null)
    {
        float columnWidth = FluentNumber.Positive(minColumnWidth, nameof(minColumnWidth));
        SetLayout(LayoutMode.Grid, gap);
        _layout = _layout with { MinColumnWidth = columnWidth, Columns = null, Rows = null };
        return this;
    }

    /// <summary>Sets fixed, Auto, and proportional columns, for example "240, Auto, *, 2*".</summary>
    public FluentElement Grid(string columns, double? gap) => Grid(columns, gap, rows: null);

    /// <summary>Sets column and row tracks with fixed, Auto, or proportional sizes.</summary>
    /// <remarks>Proportional rows size to content when the grid has no allocated height.</remarks>
    public FluentElement Grid(string columns, double? gap = null, string? rows = null)
    {
        var tracks = GridTrack.Parse(columns, nameof(columns));
        var rowTracks = rows is null ? null : GridTrack.Parse(rows, nameof(rows));
        SetLayout(LayoutMode.Grid, gap);
        _layout = _layout with { Columns = tracks, Rows = rowTracks };
        return this;
    }

    /// <summary>Places this child in its parent's grid using zero-based indices and positive spans.</summary>
    /// <remarks>Explicit cells can overlap and extend the grid. Other children fill free cells in row-major order.</remarks>
    public FluentElement Cell(int row, int column, int rowSpan = 1, int columnSpan = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowSpan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columnSpan);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rowSpan, int.MaxValue - row);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columnSpan, int.MaxValue - column);
        _layout = _layout with { Cell = new(row, column, rowSpan, columnSpan) };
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
    public FluentElement CenteredStrip(Func<int> selection, Func<double>? offset, double itemWidthRatio = .5, double gap = 12) =>
        CenteredStrip(selection, offset, itemWidthRatio, gap, minimumItemWidth: 0);

    /// <summary>Keeps the selected child readable down to the available width of the strip.</summary>
    public FluentElement CenteredStrip(Func<int> selection, Func<double>? offset, double itemWidthRatio,
        double gap, double minimumItemWidth)
    {
        ArgumentNullException.ThrowIfNull(selection);
        float ratio = FluentNumber.Positive(itemWidthRatio, nameof(itemWidthRatio));
        if (itemWidthRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(itemWidthRatio));

        SetLayout(LayoutMode.CenteredStrip, gap);
        _layout = _layout with { Strip = (selection, ratio, offset,
            FluentNumber.NonNegative(minimumItemWidth, nameof(minimumItemWidth))) };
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

    /// <summary>Sets the preferred minimum width in DIPs. The containing slot can be narrower.</summary>
    public FluentElement MinWidth(double width)
    {
        _layout = _layout with { MinimumWidth = RequireLimit(width, 0, _layout.MaximumWidth ?? float.MaxValue, nameof(width)) };
        return this;
    }

    public FluentElement MaxWidth(double width)
    {
        _layout = _layout with { MaximumWidth = RequireLimit(width, _layout.MinimumWidth, float.MaxValue, nameof(width)) };
        return this;
    }

    /// <summary>Sets the preferred minimum height in DIPs. The containing slot can be shorter.</summary>
    public FluentElement MinHeight(double height)
    {
        _layout = _layout with { MinimumHeight = RequireLimit(height, 0, _layout.MaximumHeight ?? float.MaxValue, nameof(height)) };
        return this;
    }

    public FluentElement MaxHeight(double height)
    {
        _layout = _layout with { MaximumHeight = RequireLimit(height, _layout.MinimumHeight, float.MaxValue, nameof(height)) };
        return this;
    }

    /// <summary>Positions the element in the horizontal space left after applying margins and size limits.</summary>
    public FluentElement HAlign(Align alignment)
    {
        _layout = _layout with { HorizontalAlignment = RequireAlignment(alignment) };
        return this;
    }

    /// <summary>Positions the element in the vertical space left in its row or overlay.</summary>
    public FluentElement VAlign(Align alignment)
    {
        _layout = _layout with { VerticalAlignment = RequireAlignment(alignment) };
        return this;
    }

    private static float RequireLimit(double value, float minimum, float maximum, string name) =>
        double.IsFinite(value) && value >= minimum && value <= maximum
            ? (float)value : throw new ArgumentOutOfRangeException(name);

    private static Align RequireAlignment(Align alignment) => Enum.IsDefined(alignment)
        ? alignment : throw new ArgumentOutOfRangeException(nameof(alignment));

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
        _layout = _layout with { Padding = Insets(left, top, right, bottom) };
        return this;
    }

    public FluentElement Margin(double all) => Margin(all, all);
    public FluentElement Margin(double horizontal, double vertical) => Margin(horizontal, vertical, horizontal, vertical);

    public FluentElement Margin(double left, double top, double right, double bottom)
    {
        _layout = _layout with { Margin = Insets(left, top, right, bottom) };
        return this;
    }

    /// <summary>Hidden reserves layout space. Collapsed also releases its space.</summary>
    public FluentElement Visibility(ElementVisibility visibility)
    {
        if (!Enum.IsDefined(visibility))
            throw new ArgumentOutOfRangeException(nameof(visibility));
        _layout = _layout with { Visibility = visibility, ResolveVisibility = null };
        return this;
    }

    /// <summary>Evaluates visibility during layout. Invalidate layout when the input changes.</summary>
    public FluentElement Visibility(Func<ElementVisibility> visibility)
    {
        ArgumentNullException.ThrowIfNull(visibility);
        _layout = _layout with { ResolveVisibility = visibility };
        return this;
    }

    /// <summary>Collapses this element when the condition on its parent's available content width is false.</summary>
    public FluentElement VisibleWhen(Func<double, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _layout = _layout with { WidthVisibility = condition };
        return this;
    }

    /// <summary>Configures a layout variant for this element's available content width in DIPs.</summary>
    /// <remarks>The configuration runs once. Matching rules apply in declaration order during layout.</remarks>
    public FluentElement When(Func<double, bool> condition, Action<ResponsiveLayout> configure)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(configure);
        var variant = new ResponsiveLayout();
        configure(variant);
        _layout = _layout with { ResponsiveRules = [.. (_layout.ResponsiveRules ?? []), variant.CreateRule(condition)] };
        return this;
    }

    private Func<double>? _paintOpacity;
    private Motion? _opacityMotion;

    /// <summary>Composites the element and its children with opacity from zero to one.</summary>
    public FluentElement Opacity(double value)
    {
        if (!double.IsFinite(value) || value < 0 || value > 1)
            throw new ArgumentOutOfRangeException(nameof(value));
        _layout = _layout with { Opacity = (float)value };
        _paintOpacity = null;
        _opacityMotion = null;
        return this;
    }

    /// <summary>Reads the opacity for the element and its children when they are drawn.</summary>
    public FluentElement Opacity(Func<double> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _layout = _layout with { Opacity = 1 };
        _paintOpacity = value;
        _opacityMotion = null;
        return this;
    }

    /// <summary>Animates the opacity of the element and its children using the scene clock.</summary>
    public FluentElement Opacity(Motion motion)
    {
        _layout = _layout with { Opacity = 1 };
        _paintOpacity = null;
        _opacityMotion = motion;
        return this;
    }

    private static LayoutPadding Insets(double left, double top, double right, double bottom) =>
        new(FluentNumber.NonNegative(left, nameof(left)), FluentNumber.NonNegative(top, nameof(top)),
            FluentNumber.NonNegative(right, nameof(right)), FluentNumber.NonNegative(bottom, nameof(bottom)));

    private FluentElement SetLayout(LayoutMode mode, double? gap)
    {
        if (gap is double value)
            Gap(value);

        _layout = _layout with { Mode = mode };
        return this;
    }
}
