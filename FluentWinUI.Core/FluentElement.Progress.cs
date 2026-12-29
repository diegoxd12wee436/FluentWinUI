namespace FluentWinUI.Core;

public partial class FluentElement
{
    private bool _isProgressIndicator;
    private Func<double?>? _progressSource;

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
        if (!_isProgressIndicator)
            throw new InvalidOperationException("Progress applies to a progress bar or ring.");
        _progressSource = source;
        return this;
    }

    private static FluentElement CreateProgressIndicator(string id, ControlKind kind, double? value)
    {
        var element = Panel(id);
        element._isProgressIndicator = true;
        element._controlFactory = () => new(kind, default, 0, 1, 1, 0, null)
        {
            ProgressValue = ElementControl.NormalizeProgress(value),
            ProgressSource = element._progressSource
        };
        return element;
    }
}
