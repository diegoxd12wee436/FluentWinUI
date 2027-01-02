namespace FluentWinUI.Core;

/// <summary>Observable value for a view. Read and write it on the owning UI thread.</summary>
public sealed class State<T>(T initialValue) : StateSource
{
    private T _value = initialValue;

    public T Value
    {
        get
        {
            RecordRead();
            return _value;
        }
        set
        {
            // An attached state must notify its observers on their UI thread.
            // Check before changing the value (even for a worker racing an equal write).
            VerifyWriteThread();
            if (EqualityComparer<T>.Default.Equals(_value, value)) return;
            _value = value;
            Notify();
        }
    }
}

public abstract class StateSource
{
    // Bindings are evaluated synchronously on their owning UI thread.
    [ThreadStatic] private static HashSet<StateSource>? _reading;
    [ThreadStatic] private static bool _read;

    private protected void RecordRead()
    {
        if (_reading is null) return;
        _read = true;
        _reading.Add(this);
    }

    internal static T Evaluate<T>(Func<T>? value, T fallback, HashSet<StateSource>? sources, ref bool poll)
    {
        if (value == null) return fallback;
        if (sources == null && _reading == null) return value();
        var previous = _reading;
        bool previousRead = _read;
        _reading = sources;
        _read = false;
        try
        {
            T result = value();
            // Decide per property. Observable text must not mask a plain visibility delegate.
            if (sources != null && !_read) poll = true;
            return result;
        }
        finally
        {
            _reading = previous;
            _read = previousRead;
        }
    }

    // Construction and detached use do not claim a thread. The first mounted
    // scene claims this state until the last observer detaches, so two windows
    // on one UI thread can share it. Claims are infrequent; the setter uses
    // one volatile read and does not lock, allocate or dispatch implicitly.
    private int _ownerThread;
    private Action? _changed;

    private protected StateSource() { }

    private protected void VerifyWriteThread() => VerifyOwnerThread();

    internal void VerifyOwnerThread()
    {
        int owner = Volatile.Read(ref _ownerThread);
        if (owner != 0 && owner != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("An attached State must be updated and observed on its owning UI thread. Dispatch the update to that thread.");
    }

    internal void Subscribe(Action observer)
    {
        int thread = Environment.CurrentManagedThreadId;
        int owner = Interlocked.CompareExchange(ref _ownerThread, thread, 0);
        if (owner != 0 && owner != thread)
            throw new InvalidOperationException("An attached State cannot be shared by scenes on different UI threads.");
        _changed += observer;
    }

    internal void Unsubscribe(Action observer)
    {
        VerifyOwnerThread();
        _changed -= observer;
        if (_changed is null)
            Volatile.Write(ref _ownerThread, 0);
    }

    private protected void Notify()
    {
        if (_changed is not { } changed) return;
        // A detached state may be handed to another thread, but not written
        // concurrently with that transfer. Do not deliver a new observer on the
        // wrong thread even if it attached during a previously detached write.
        VerifyOwnerThread();
        changed();
    }
}

internal sealed record ElementBindings(StateSource[] Sources, Func<string>? Text, Func<bool>? Visible,
    bool Carousel, bool Detect, bool ForcePoll);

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
    private bool _forcePoll;

    /// <summary>Also sample expressions combining observable state and ordinary mutable fields.</summary>
    public FluentElement PollBindings()
    {
        _forcePoll = true;
        return this;
    }

    /// <summary>Requests layout and painting when this state changes. Chain for multiple dependencies.</summary>
    public FluentElement Bind<T>(State<T> state) => Bind((StateSource)state);

    /// <summary>Explicitly track any state source, including scroll progress in paint-only effects.</summary>
    public FluentElement Bind(StateSource state)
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
        if (_sources is null && _dynamicText is null && _visible is null && !_carousel && _progressState is null && _stateMotion?.Tracks.Count is not > 0) return null;
        // Explicit Bind covers the element's delegates. Implicit sources cover only their own property.
        bool detect = _sources is null && ((_dynamicText is not null && _textSource is null) ||
            (_visible is not null && _visibleSource is null) || (_carousel && _selectionSource is null));
        var sources = new List<StateSource>(_sources ?? []);
        if (_textSource is not null) sources.Add(_textSource);
        if (_visibleSource is not null) sources.Add(_visibleSource);
        if (_selectionSource is not null) sources.Add(_selectionSource);
        if (_offsetSource is not null) sources.Add(_offsetSource);
        if (_progressState is not null) sources.Add(_progressState);
        if (_stateMotion is { } motion)
            foreach (var track in motion.Tracks) sources.Add(track.Source);
        return new(sources.ToArray(), _dynamicText, _visible, _carousel, detect, _forcePoll);
    }
}

public sealed partial class RenderScene
{
    private readonly record struct BindingSample(string? Text, bool Visible, int Index, double Offset, bool Poll);
    private Dictionary<RenderNode, BindingSample>? _samples;
    private HashSet<StateSource>? _observed, _current;
    private bool _bindingsDetached;

    public event Action? LayoutInvalidated;
    public bool NeedsBindingPoll { get; private set; }

    private void RequestLayout() => LayoutInvalidated?.Invoke();

    private static BindingSample ReadSample(RenderNode node, ElementBindings bindings, HashSet<StateSource>? sources)
    {
        var carousel = bindings.Carousel && node.Layout.Mode == LayoutMode.CenteredStrip;
        bool poll = bindings.ForcePoll || (bindings.Detect && sources == null);
        string? text = bindings.Text == null ? null : StateSource.Evaluate(bindings.Text, "", sources, ref poll) ?? "";
        bool visible = StateSource.Evaluate(bindings.Visible, true, sources, ref poll);
        int selection = carousel ? StateSource.Evaluate(node.Layout.Strip.Selection, 0, sources, ref poll) : 0;
        double offset = carousel ? StateSource.Evaluate(node.Layout.Strip.Offset, 0d, sources, ref poll) : 0;
        return new(text, visible, selection, offset, poll);
    }

    /// <summary>Hosts call this only for plain delegates without an observable source.</summary>
    public bool RefreshBindings()
    {
        if (!NeedsBindingPoll || _samples is null) return false;
        foreach (var (node, previous) in _samples)
        {
            var bindings = node.Bindings!;
            if (previous.Poll && previous != ReadSample(node, bindings, null))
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
        var sources = bindings.Detect && !_bindingsDetached ? _current ??= [] : null;
        sample = ReadSample(node, bindings, sources);
        _samples.Add(node, sample);
        if (sample.Text is not null) SetNodeText(node, sample.Text);
        if (!_bindingsDetached)
        {
            if (sample.Poll) NeedsBindingPoll = true;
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
        // All prior claims belong to the same scene/UI thread. Verify one
        // before claiming new sources (no second full set walk in hot layout).
        if (_observed is not null)
            foreach (var source in _observed)
            {
                source.VerifyOwnerThread();
                break;
            }

        if (_current is not null)
        {
            int attached = 0;
            try
            {
                foreach (var source in _current)
                {
                    if (_observed?.Contains(source) == true) continue;
                    source.Subscribe(RequestLayout);
                    attached++;
                }
            }
            catch
            {
                // Roll back only new claims; the previous observed set remains
                // intact. No temporary collection is allocated on the hot path.
                foreach (var source in _current)
                {
                    if (attached == 0) break;
                    if (_observed?.Contains(source) == true) continue;
                    source.Unsubscribe(RequestLayout);
                    attached--;
                }
                throw;
            }
        }

        if (_observed is not null)
            foreach (var source in _observed)
                if (_current?.Contains(source) != true) source.Unsubscribe(RequestLayout);
        (_current, _observed) = (_observed, _current);
        _current?.Clear();
    }
}
