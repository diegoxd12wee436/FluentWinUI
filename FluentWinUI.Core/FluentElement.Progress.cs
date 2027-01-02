namespace FluentWinUI.Core;

public partial class FluentElement
{
    private ControlKind? _progressKind;
    private Func<double?>? _progressSource;
    private StateSource? _progressState;
    private ProgressAppearance? _progressAppearance;

    /// <summary>Creates a horizontal progress indicator. A null value shows activity without a percentage.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static FluentElement ProgressBar(string id, double? value = null) =>
        CreateProgressIndicator(id, ControlKind.ProgressBar, value).Height(8);

    /// <summary>Creates a circular progress indicator. A null value shows activity without a percentage.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public static FluentElement ProgressRing(string id, double? value = null) =>
        CreateProgressIndicator(id, ControlKind.ProgressRing, value).Size(32, 32);

    public static FluentElement ProgressBar(string id, Func<double?> value) => ProgressBar(id).Progress(value);
    public static FluentElement ProgressRing(string id, Func<double?> value) => ProgressRing(id).Progress(value);

    /// <summary>Reads a progress fraction on each visible paint. Return null for indeterminate progress.</summary>
    public FluentElement Progress(Func<double?> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireProgress();
        _progressState = null;
        _progressSource = source;
        return this;
    }

    /// <summary>Observe progress without polling. A source change requests the same update as other fluent State bindings.</summary>
    public FluentElement Progress(State<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Progress(() => source.Value);
        _progressState = source;
        return this;
    }

    public FluentElement Progress(State<double?> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Progress(() => source.Value);
        _progressState = source;
        return this;
    }

    /// <summary>Choose a fill direction for a linear progress bar.</summary>
    public FluentElement Direction(ProgressDirection direction)
    {
        RequireProgress(ControlKind.ProgressBar);
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        _progressAppearance = (_progressAppearance ?? new()) with { Direction = direction };
        return this;
    }

    /// <summary>Configure a ring in degrees, with thickness in DIPs. A negative sweep runs counter-clockwise.</summary>
    public FluentElement Arc(double start = -90, double sweep = 360, double? thickness = null)
    {
        RequireProgress(ControlKind.ProgressRing);
        if (!double.IsFinite(start)) throw new ArgumentOutOfRangeException(nameof(start));
        if (!double.IsFinite(sweep) || Math.Abs(sweep) > 360 || (float)sweep == 0)
            throw new ArgumentOutOfRangeException(nameof(sweep));
        float? width = thickness is double value ? FluentNumber.Positive(value, nameof(thickness)) : null;
        _progressAppearance = (_progressAppearance ?? new()) with
        { Start = (float)(start % 360), Sweep = (float)sweep, Thickness = width };
        return this;
    }

    /// <summary>Split the track into 1-128 segments. Gap is in DIPs, including for rings.</summary>
    public FluentElement Segments(int count, double gap = 3)
    {
        RequireProgress();
        if (count is < 1 or > 128) throw new ArgumentOutOfRangeException(nameof(count));
        _progressAppearance = (_progressAppearance ?? new()) with
        { Segments = count, Gap = FluentNumber.NonNegative(gap, nameof(gap)) };
        return this;
    }

    /// <summary>Customize fill and track using literal colors or theme tokens. Omitted values use the theme.</summary>
    public FluentElement ProgressColors(ColorRef? fill = null, ColorRef? track = null)
    {
        RequireProgress();
        _progressAppearance = (_progressAppearance ?? new()) with { Fill = fill, Track = track };
        return this;
    }

    /// <summary>On a decrease, keep a damage/cooldown trail and animate it to the new value. Increases snap immediately.</summary>
    public FluentElement Trail(ColorRef? color = null, int durationMs = 360, int delayMs = 90)
    {
        RequireProgress();
        if (durationMs is < 1 or > 60000) throw new ArgumentOutOfRangeException(nameof(durationMs));
        if (delayMs is < 0 or > 60000) throw new ArgumentOutOfRangeException(nameof(delayMs));
        _progressAppearance = (_progressAppearance ?? new()) with
        { TrailColor = color ?? new ColorRef(ThemeColor.SecondaryText), TrailDuration = durationMs, TrailDelay = delayMs };
        return this;
    }

    private void RequireProgress(ControlKind? required = null)
    {
        if (_progressKind is null || required.HasValue && _progressKind != required)
            throw new InvalidOperationException(required is null ? "Use a progress bar or ring." : $"Use {required}.");
    }

    private static FluentElement CreateProgressIndicator(string id, ControlKind kind, double? value)
    {
        var element = Panel(id);
        element._progressKind = kind;
        element._controlFactory = () => new(kind, default, 0, 1, 1, 0, null)
        {
            ProgressValue = ElementControl.NormalizeProgress(value),
            ProgressSource = element._progressSource,
            ProgressVisual = element._progressAppearance is { } appearance ? new(appearance) : null
        };
        return element;
    }
}
