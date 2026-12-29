namespace FluentWinUI.Core;

/// <summary>Observable value for a view. Read and write it on the owning UI thread.</summary>
public sealed class State<T>(T initialValue) : StateSource
{
    private T _value = initialValue;

    public T Value
    {
        get => _value;
        set
        {
            if (EqualityComparer<T>.Default.Equals(_value, value)) return;
            _value = value;
            Notify();
        }
    }
}

public abstract class StateSource
{
    private protected StateSource() { }
    internal event Action? Changed;
    private protected void Notify() => Changed?.Invoke();
}

internal sealed record ElementBindings(StateSource[] Sources, Func<string>? Text, Func<bool>? Visible,
    bool Carousel, bool Poll);

public partial class FluentElement
{
    private StateSource[]? _sources;
    private State<string>? _textSource;
    private State<bool>? _visibleSource;
    private State<int>? _selectionSource;
    private State<double>? _offsetSource;
    private Func<string>? _dynamicText;
    private Func<bool>? _visible;
    private bool _carousel;

    /// <summary>Requests layout and painting when this state changes. Chain for multiple dependencies.</summary>
    public FluentElement Bind<T>(State<T> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_sources is null || !Array.Exists(_sources, s => ReferenceEquals(s, state)))
            _sources = [.. _sources ?? [], state];
        return this;
    }

    public FluentElement Text(Func<string> text)
    {
        _dynamicText = text ?? throw new ArgumentNullException(nameof(text));
        _textSource = null;
        return this;
    }

    public FluentElement Text(State<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text(() => text.Value);
        _textSource = text;
        return this;
    }

    /// <summary>False collapses the element and releases its space.</summary>
    public FluentElement Visible(bool visible) =>
        Visibility(visible ? ElementVisibility.Visible : ElementVisibility.Collapsed);

    /// <summary>False collapses the element and releases its space.</summary>
    public FluentElement Visible(Func<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Visibility(ElementVisibility.Visible);
        _visible = condition;
        return this;
    }

    public FluentElement Visible(State<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        Visible(() => condition.Value);
        _visibleSource = condition;
        return this;
    }

    public FluentElement Center() => HAlign(Align.Center).VAlign(Align.Center);

    public FluentElement Carousel(Func<int> selection, double itemWidthRatio = .5, double gap = 12,
        double minimumItemWidth = 0) => Carousel(selection, null, itemWidthRatio, gap, minimumItemWidth);

    public FluentElement Carousel(Func<int> selection, Func<double>? offset, double itemWidthRatio = .5,
        double gap = 12, double minimumItemWidth = 0)
    {
        CenteredStrip(selection, offset, itemWidthRatio, gap, minimumItemWidth);
        _carousel = true;
        return this;
    }

    public FluentElement Carousel(State<int> selection, double itemWidthRatio = .5, double gap = 12,
        double minimumItemWidth = 0)
    {
        ArgumentNullException.ThrowIfNull(selection);
        Carousel(() => selection.Value, itemWidthRatio, gap, minimumItemWidth);
        _selectionSource = selection;
        return this;
    }

    public FluentElement Carousel(State<int> selection, State<double> offset, double itemWidthRatio = .5,
        double gap = 12, double minimumItemWidth = 0)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(offset);
        Carousel(() => selection.Value, () => offset.Value, itemWidthRatio, gap, minimumItemWidth);
        _selectionSource = selection;
        _offsetSource = offset;
        return this;
    }

    private ElementBindings? CaptureBindings()
    {
        if (_sources is null && _dynamicText is null && _visible is null && !_carousel) return null;
        // Explicit Bind covers the element's delegates. Implicit sources cover only their own property.
        bool poll = _sources is null && ((_dynamicText is not null && _textSource is null) ||
            (_visible is not null && _visibleSource is null) || (_carousel && _selectionSource is null));
        var sources = new List<StateSource>(_sources ?? []);
        if (_textSource is not null) sources.Add(_textSource);
        if (_visibleSource is not null) sources.Add(_visibleSource);
        if (_selectionSource is not null) sources.Add(_selectionSource);
        if (_offsetSource is not null) sources.Add(_offsetSource);
        return new(sources.ToArray(), _dynamicText, _visible, _carousel, poll);
    }
}

public sealed partial class RenderScene
{
    private readonly record struct BindingSample(string? Text, bool Visible, int Index, double Offset);
    private Dictionary<RenderNode, BindingSample>? _samples;
    private HashSet<StateSource>? _observed, _current;
    private bool _bindingsDetached;

    public event Action? LayoutInvalidated;
    public bool NeedsBindingPoll { get; private set; }

    private void RequestLayout() => LayoutInvalidated?.Invoke();

    private static BindingSample ReadSample(RenderNode node, ElementBindings bindings)
    {
        var carousel = bindings.Carousel && node.Layout.Mode == LayoutMode.CenteredStrip;
        return new(bindings.Text?.Invoke() ?? (bindings.Text is null ? null : ""),
            bindings.Visible?.Invoke() ?? true, carousel ? node.Layout.Strip.Selection() : 0,
            carousel ? node.Layout.Strip.Offset?.Invoke() ?? 0 : 0);
    }

    /// <summary>Hosts call this only for plain delegates without an observable source.</summary>
    public bool RefreshBindings()
    {
        if (!NeedsBindingPoll || _samples is null) return false;
        foreach (var (node, previous) in _samples)
        {
            var bindings = node.Bindings!;
            if (bindings.Poll && previous != ReadSample(node, bindings))
            {
                RequestLayout();
                return true;
            }
        }
        return false;
    }

    private bool ReadBindings(RenderNode node, ElementBindings bindings)
    {
        _samples ??= [];
        if (_samples.TryGetValue(node, out var sample)) return sample.Visible;
        sample = ReadSample(node, bindings);
        _samples.Add(node, sample);
        if (sample.Text is not null) node.Text = sample.Text;
        if (!_bindingsDetached)
        {
            if (bindings.Poll) NeedsBindingPoll = true;
            foreach (var source in bindings.Sources)
                (_current ??= []).Add(source);
        }
        return sample.Visible;
    }

    private void BeginBindings()
    {
        _samples?.Clear();
        _current?.Clear();
        NeedsBindingPoll = false;
    }

    private void EndBindings()
    {
        if (_observed is not null)
            foreach (var source in _observed)
                if (_current?.Contains(source) != true) source.Changed -= RequestLayout;
        if (_current is not null)
            foreach (var source in _current)
                if (_observed?.Contains(source) != true) source.Changed += RequestLayout;
        (_current, _observed) = (_observed, _current);
        _current?.Clear();
    }
}
