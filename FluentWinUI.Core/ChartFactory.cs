using System.Globalization;

namespace FluentWinUI.Core;

/// <summary>Creates a single chart element from numeric data. The data is copied at creation.</summary>
public static class ChartFactory
{
    /// <summary>Uses an automatic domain and a default line visualization. Empty data is supported.</summary>
    public static FluentElement Chart(params ReadOnlySpan<double> values) =>
        Create(FluentElement.Panel(), values);

    /// <summary>Creates a chart with the supplied stable sibling ID.</summary>
    public static FluentElement Chart(string id, params ReadOnlySpan<double> values) =>
        Create(FluentElement.Panel(id), values);

    private static FluentElement Create(FluentElement element, ReadOnlySpan<double> values)
    {
        foreach (double value in values)
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(values), "Chart values must be finite.");

        // Neither a caller's array nor a transient collection-expression span is retained.
        var drawing = new ChartDrawing(values.ToArray()).WithScale();
        element.Drawing = (Func<ChartDrawing>)drawing.Snapshot;
        element.Height(140).AutomationName(Summary(values));
        return element;
    }

    private static string Summary(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty) return "Chart: no data";
        // Bounded accessible description. Detailed navigation is a separate feature.
        var text = new System.Text.StringBuilder("Chart: ");
        text.Append(values.Length.ToString(CultureInfo.InvariantCulture)).Append(" values: ");
        for (int i = 0; i < Math.Min(values.Length, 12); i++)
        {
            if (i > 0) text.Append(", ");
            text.Append(values[i].ToString("G", CultureInfo.InvariantCulture));
        }
        if (values.Length > 12) text.Append(", …");
        return text.ToString();
    }
}

/// <summary>Controls paint order when multiple representations share one set of values.</summary>
public enum PlotOrder { BySeries, ByPoint }

/// <summary>Chart-specific modifiers; apply them only to elements returned by Chart.</summary>
public static class ChartExtensions
{
    /// <summary>Add bars. The default width adapts to the space between values.</summary>
    public static FluentElement Bars(this FluentElement chart, double width = 0, string? color = null, double radius = 3) =>
        Set(chart, Get(chart) with
        {
            Marks = AddMark(Get(chart), ChartMarks.Bars),
            BarWidth = FluentNumber.NonNegative(width, nameof(width)),
            BarRadius = FluentNumber.NonNegative(radius, nameof(radius)),
            BarColor = color is null ? null : UiColor.Parse(color), BarGradient = null
        });

    /// <summary>Add bars with a linear gradient; angle is in degrees.</summary>
    public static FluentElement Bars(this FluentElement chart, double width, string from, string to,
        double angle = 0, double radius = 3) =>
        Bars(chart, width, new LinearGradient(UiColor.Parse(from), UiColor.Parse(to),
            FluentNumber.Finite(angle, nameof(angle)) % 360), radius);

    public static FluentElement Bars(this FluentElement chart, double width, LinearGradient gradient, double radius = 3) =>
        Set(chart, Get(chart) with
        {
            Marks = AddMark(Get(chart), ChartMarks.Bars),
            BarWidth = FluentNumber.NonNegative(width, nameof(width)),
            BarRadius = FluentNumber.NonNegative(radius, nameof(radius)),
            BarColor = null, BarGradient = gradient with { Angle = FluentNumber.Finite(gradient.Angle, nameof(gradient)) % 360 }
        });

    /// <summary>Add a line through the same values; repeated calls update its style rather than duplicating a line.</summary>
    public static FluentElement Line(this FluentElement chart, string? color = null, double width = 2) =>
        Set(chart, Get(chart) with
        {
            Marks = AddMark(Get(chart), ChartMarks.Line),
            LineColor = color is null ? null : UiColor.Parse(color),
            LineWidth = FluentNumber.Positive(width, nameof(width))
        });

    /// <summary>Add circular points at each value.</summary>
    public static FluentElement Points(this FluentElement chart, string? color = null, double radius = 3) =>
        Set(chart, Get(chart) with
        {
            Marks = AddMark(Get(chart), ChartMarks.Points),
            PointColor = color is null ? null : UiColor.Parse(color),
            PointRadius = FluentNumber.NonNegative(radius, nameof(radius))
        });

    /// <summary>Use percentage points (0–100), not fractions. All values must be within this domain.</summary>
    public static FluentElement Percent(this FluentElement chart)
    {
        var drawing = Get(chart);
        foreach (double value in drawing.Values)
            if (value < 0 || value > 100)
                throw new ArgumentOutOfRangeException(nameof(chart), "Percent expects values between 0 and 100.");
        return Set(chart, drawing with { DomainMin = 0, DomainMax = 100, Percentage = true });
    }

    /// <summary>Use a fixed finite numeric domain. Values outside it are drawn at the domain edge.</summary>
    public static FluentElement Domain(this FluentElement chart, double min, double max)
    {
        if (!double.IsFinite(min) || !double.IsFinite(max) || !(min < max))
            throw new ArgumentOutOfRangeException(nameof(max), "Chart domain must be a finite increasing range.");
        return Set(chart, Get(chart) with { DomainMin = min, DomainMax = max, Percentage = false });
    }

    /// <summary>Customize the horizontal grid and numeric ticks (0 hides the grid/ticks).</summary>
    public static FluentElement GridLines(this FluentElement chart, int lines = 4, string? color = null, double? inset = null)
    {
        if (lines is < 0 or > 64) throw new ArgumentOutOfRangeException(nameof(lines));
        return Set(chart, Get(chart) with
        {
            GridLines = lines, GridColor = color is null ? null : UiColor.Parse(color),
            GridInset = inset is { } value ? FluentNumber.NonNegative(value, nameof(inset)) : null
        });
    }

    /// <summary>Set category labels. Pass one label per value, or none to clear them.</summary>
    public static FluentElement Axes(this FluentElement chart, params ReadOnlySpan<string> labels)
    {
        var drawing = Get(chart);
        if (labels.Length != 0 && labels.Length != drawing.Values.Length)
            throw new ArgumentException("Provide one category label per chart value.", nameof(labels));
        foreach (string label in labels) ArgumentNullException.ThrowIfNull(label, nameof(labels));
        var copied = labels.ToArray();
        for (int i = 0; i < copied.Length; i++)
        {
            // An extremely long category name cannot fit an axis. Bound the stored display label.
            // Preserve whole surrogate pairs; the user's original data is never modified.
            string label = copied[i];
            if (label.Length <= 128) continue;
            int length = char.IsHighSurrogate(label[127]) ? 127 : 128;
            copied[i] = string.Concat(label.AsSpan(0, length), "…");
        }
        return Set(chart, drawing with { CategoryLabels = copied, AxisLabels = true });
    }

    /// <summary>Show or hide numeric and category axis labels. The grid is independent.</summary>
    public static FluentElement Axes(this FluentElement chart, bool visible) =>
        Set(chart, Get(chart) with { AxisLabels = visible });

    /// <summary>Override automatic plot margins in DIPs (left, top, right, bottom).</summary>
    public static FluentElement PlotInsets(this FluentElement chart, double left, double top, double right, double bottom) =>
        Set(chart, Get(chart) with
        {
            Insets = new ChartInsets(FluentNumber.NonNegative(left, nameof(left)),
                FluentNumber.NonNegative(top, nameof(top)), FluentNumber.NonNegative(right, nameof(right)),
                FluentNumber.NonNegative(bottom, nameof(bottom)))
        });

    public static FluentElement Order(this FluentElement chart, PlotOrder order)
    {
        if (order is not (PlotOrder.ByPoint or PlotOrder.BySeries)) throw new ArgumentOutOfRangeException(nameof(order));
        return Set(chart, Get(chart) with { Order = order });
    }

    private static ChartMarks AddMark(ChartDrawing drawing, ChartMarks mark) =>
        (drawing.Marks ?? 0) | mark;

    private static ChartDrawing Get(FluentElement chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        return chart.Drawing?.Target as ChartDrawing ??
            throw new InvalidOperationException("Chart modifiers must be used on a Chart element.");
    }

    private static FluentElement Set(FluentElement chart, ChartDrawing drawing)
    {
        // Each modifier replaces the immutable drawing target. Already mounted or captured children retain the former target.
        drawing = drawing.WithScale();
        chart.Drawing = (Func<ChartDrawing>)drawing.Snapshot;
        return chart;
    }
}

[Flags]
internal enum ChartMarks { Bars = 1, Line = 2, Points = 4 }
internal readonly record struct ChartInsets(float Left, float Top, float Right, float Bottom);

/// <summary>Immutable, renderer-independent snapshot owned by a single drawing delegate.</summary>
internal sealed record ChartDrawing(double[] Values) : IVersionedDrawing
{
    internal ChartMarks? Marks { get; init; }
    internal ChartMarks EffectiveMarks => Marks ?? ChartMarks.Line;
    internal float BarWidth { get; init; }
    internal float BarRadius { get; init; } = 3;
    internal UiColor? BarColor { get; init; }
    internal LinearGradient? BarGradient { get; init; }
    internal float LineWidth { get; init; } = 2;
    internal UiColor? LineColor { get; init; }
    internal float PointRadius { get; init; } = 3;
    internal UiColor? PointColor { get; init; }
    internal double? DomainMin { get; init; }
    internal double? DomainMax { get; init; }
    internal bool Percentage { get; init; }
    internal int GridLines { get; init; } = 4;
    internal UiColor? GridColor { get; init; }
    internal float? GridInset { get; init; }
    internal bool AxisLabels { get; init; } = true;
    internal string[] CategoryLabels { get; init; } = [];
    internal ChartInsets? Insets { get; init; }
    internal PlotOrder Order { get; init; }
    internal double Min { get; init; }
    internal double Max { get; init; }
    internal string[] TickLabels { get; init; } = [];
    // ChartDrawing is immutable for the lifetime of a node. Different chart spec => a new delegate/scene composition.
    private static long _nextRevision;
    internal long Version { get; init; }
    long IVersionedDrawing.Revision => Version;
    internal ChartDrawing Snapshot() => this;

    internal ChartDrawing WithScale()
    {
        double min, max;
        if (DomainMin is { } lo && DomainMax is { } hi)
            (min, max) = (lo, hi);
        else
        {
            if (Values.Length == 0) (min, max) = (0, 1);
            else
            {
                min = max = Values[0];
                foreach (double value in Values)
                {
                    min = Math.Min(min, value);
                    max = Math.Max(max, value);
                }
                if ((EffectiveMarks & ChartMarks.Bars) != 0)
                {
                    min = Math.Min(min, 0);
                    max = Math.Max(max, 0);
                }
                else if (min < max)
                {
                    double delta = (max - min) * .05;
                    if (double.IsFinite(delta))
                    {
                        min = Math.Max(-double.MaxValue, min - delta);
                        max = Math.Min(double.MaxValue, max + delta);
                    }
                }
                if (!(min < max))
                {
                    // Include a gap even at subnormal and maximum finite values.
                    double delta = Math.Max(1, Math.Abs(min) * .1);
                    min = Math.Max(-double.MaxValue, min - delta);
                    max = Math.Min(double.MaxValue, max + delta);
                }
            }
        }
        string[] ticks = MakeTickLabels(min, max, AxisLabels ? GridLines : 0, Percentage);
        return this with { Min = min, Max = max, TickLabels = ticks, Version = System.Threading.Interlocked.Increment(ref _nextRevision) };
    }

    private static string[] MakeTickLabels(double min, double max, int count, bool percentage)
    {
        if (count == 0) return [];
        Span<double> values = stackalloc double[count]; // GridLines is bounded to 64.
        double span = max - min;
        for (int i = 0; i < count; i++)
        {
            if (count == 1 || i == count - 1) values[i] = min;
            else if (i == 0) values[i] = max;
            else
            {
                double t = (double)i / (count - 1);
                // Near adjacent doubles, interpolate the small finite difference;
                // opposite extreme signs require a convex combination instead.
                values[i] = Math.Clamp(double.IsFinite(span) ? max - span * t : max * (1 - t) + min * t, min, max);
            }
        }

        // Preserve the compact G4 labels of ordinary charts. Increase the shared
        // precision only when different representable ticks would print alike,
        // or a rounded extreme would print beyond the finite double range.
        var labels = new string[count];
        for (int precision = 4; precision <= 17; precision++)
        {
            string format = "G" + precision.ToString(CultureInfo.InvariantCulture);
            bool distinct = true;
            for (int i = 0; i < count; i++)
            {
                string label = values[i].ToString(format, CultureInfo.InvariantCulture);
                if ((i > 0 && values[i] != values[i - 1] && label == labels[i - 1]) ||
                    !double.TryParse(label, NumberStyles.Float, CultureInfo.InvariantCulture, out double formatted) ||
                    !double.IsFinite(formatted))
                    distinct = false;
                labels[i] = label;
            }
            if (distinct) break;
        }
        for (int i = 0; i < count; i++)
        {
            // A domain only one ULP wide cannot have 64 distinct double ticks.
            // Leave repeated intermediate labels empty, keep the grid and endpoints.
            if (i > 0 && i < count - 1 && (values[i] == values[i - 1] || values[i] == min))
                labels[i] = string.Empty;
            else if (percentage)
                labels[i] += "%";
        }
        return labels;
    }

    internal double Normalize(double value)
    {
        if (value <= Min) return 0;
        if (value >= Max) return 1;
        double span = Max - Min;
        if (double.IsFinite(span))
            return Math.Clamp((value - Min) / span, 0, 1);

        // Extreme opposite signs overflow when subtracted. Scale first.
        double scale = Math.Max(Math.Abs(Min), Math.Abs(Max));
        return Math.Clamp((value / scale - Min / scale) / (Max / scale - Min / scale), 0, 1);
    }
}
