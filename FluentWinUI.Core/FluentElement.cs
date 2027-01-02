namespace FluentWinUI.Core;

public interface IFluentParent
{
    void Add(RenderNode node);
}

public partial class FluentElement : IFluentParent
{
    private readonly string? _id;
    private List<RenderNode>? _children;
    private string _text = "";
    private string? _automationName;
    internal bool IsSemanticText { get; set; }
    private string? _tooltipText;
    private string? _badgeText;
    private bool _isButton;
    private bool _isCard;
    private Action? _click;
    private Func<FluentAction>? _clickAsync;

    // Static content can take its identity from the mounted sibling position.
    internal FluentElement() { }

    private protected FluentElement(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _id = id;
    }

    public static FluentElement Panel() => new();

    /// <summary>Creates an element with an ID unique among siblings. Use Text for its visible label.</summary>
    public static FluentElement Panel(string id) => new(id);

    /// <summary>Compatibility alias for Panel.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static FluentElement Design(string id) => Panel(id);

    /// <summary>Creates an unlabeled button with the specified ID.</summary>
    public static FluentElement Button(string id) => Panel(id).AsButton();

    /// <summary>Creates a labeled button. Supply a stable ID for repeated or changing labels.</summary>
    public static FluentElement Button(string text, Action click, string? id = null) =>
        Button(id ?? text).Text(text).OnClick(click);

    /// <summary>Creates a labeled button that runs one task at a time. The ID defaults to the label.</summary>
    public static FluentElement Button(string text, Func<Task> click, string? id = null) =>
        Button(id ?? text).Text(text).OnClickAsync(click);

    public static FluentTextBox TextBox(string id, string label) => new(id, label);
    public static FluentElement Card() => CreateCard(Panel());
    public static FluentElement Card(string id) => CreateCard(Panel(id));

    internal static FluentElement CreateCard(FluentElement card, bool gpuCard = true)
    {
        card.Padding(Space.L).Background(ThemeColor.SurfaceRaised).BorderRadius(Radius.Card)
            .Elevation(2).Animate(AnimationCurve.EaseOut);
        card._isCard = gpuCard;
        if (!gpuCard) card.TextColor(ThemeColor.Text);
        return card;
    }

    public FluentElement AsButton()
    {
        _isButton = true;
        return this;
    }

    public FluentElement Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
        _dynamicText = null;
        _textSource = null;
        return this;
    }

    /// <summary>Sets the name used by assistive technology. Pass null to use the default name.</summary>
    public FluentElement AutomationName(string? name)
    {
        _automationName = string.IsNullOrWhiteSpace(name) ? null : name;
        return this;
    }

    /// <summary>Sets contextual help shown on hover or keyboard focus. Pass null to clear it.</summary>
    public FluentElement Tooltip(string? text)
    {
        _tooltipText = string.IsNullOrWhiteSpace(text) ? null : text;
        return this;
    }

    /// <summary>Shows a label over the upper-right corner without affecting layout. Pass null to clear it.</summary>
    public FluentElement Badge(string? text)
    {
        _badgeText = string.IsNullOrWhiteSpace(text) ? null : text;
        return this;
    }

    /// <summary>Applies a reusable style here. Later fluent calls can override its settings.</summary>
    public FluentElement Style(Action<FluentElement> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(this);
        return this;
    }

    public FluentElement OnClick(Action click)
    {
        ArgumentNullException.ThrowIfNull(click);
        _click = click;
        _clickAsync = null;
        return this;
    }

    /// <summary>Observes the task and ignores repeated activation while it is running.</summary>
    public FluentElement OnClick(Func<Task> click) => OnClickAsync(click);

    /// <summary>Runs one asynchronous activation at a time per mounted element.</summary>
    /// <remarks>Further activations are ignored until the task finishes. Cancellation also releases the element.</remarks>
    public FluentElement OnClickAsync(Func<Task> click)
    {
        ArgumentNullException.ThrowIfNull(click);
        return OnClickAsync(_ => click());
    }

    /// <summary>Registers a cancelable action and an optional loading, error and recovery observer.</summary>
    public FluentElement OnClickAsync(Func<CancellationToken, Task> click, Action<FluentAction>? changed = null)
    {
        ArgumentNullException.ThrowIfNull(click);
        _clickAsync = () => new FluentAction(click, changed);
        _click = null;
        return this;
    }

    /// <summary>Adds one or more configured children in order and returns this parent.</summary>
    /// <remarks>Each child's current configuration is captured, as with Apply.</remarks>
    public FluentElement Child(params ReadOnlySpan<FluentElement> children)
    {
        int previousCount = _children?.Count ?? 0;
        try
        {
            foreach (var child in children)
            {
                ArgumentNullException.ThrowIfNull(child, nameof(children));
                child.Apply(this);
            }
        }
        catch
        {
            if (_children is { } captured)
            {
                captured.RemoveRange(previousCount, captured.Count - previousCount);
                RenderNode.InvalidateChildIndex(captured);
            }
            throw;
        }

        return this;
    }

    public void Apply(IFluentParent parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (ReferenceEquals(parent, this))
            throw new ArgumentException("An element cannot be applied to itself.", nameof(parent));

        // When the destination is another builder this is still an immutable
        // capture, not a mount. Its child templates can be shared until mount.
        parent.Add(CreateNode(asTemplate: parent is FluentElement));
    }

    internal RenderNode CreateNode(bool asTemplate = false)
    {
        ValidateCompactLayout();
        ValidateDragDrop();
        ValidateBack();
        if (this is FluentTextBox && (_isButton || _click != null || _clickAsync != null || _children?.Count > 0))
            throw new InvalidOperationException("A native text field cannot be a button or a container.");
        if (_radioGroup is { } group)
            return CreateRadioGroup(group.Labels, group.SelectedIndex, group.Changed, asTemplate);
        if (_tabs is { } tabs)
            return CreateTabs(tabs.Items, tabs.SelectedIndex, tabs.Changed, asTemplate);
        var children = _richDocument is not null ? RichChildren() : _children?.ToArray() ?? [];
        if (_back is not null) children = [.. children, _back.CaptureBackIdentity(children)];
        if (!asTemplate)
            for (int i = 0; i < children.Length; i++)
                children[i] = children[i].CopyForMount();
        return CreateNode(children);
    }

    private RenderNode CreateNode(RenderNode[] children, ChoiceSelection? choiceSelection = null) =>
        new(_id, _text, _isButton, ResolveStyle(), _clickAsync is { } create ? create().Activate : _click, children, CaptureBindings())
        {
            GroupPaint = _groupPaint,
            Rich = _richDocument is { } doc ? new(doc) : null,
            AutomationName = _automationName,
            IsSemanticText = IsSemanticText,
            IntrinsicText = _intrinsicText,
            TooltipText = _tooltipText,
            BadgeText = _badgeText,
            TabIndex = _tabIndex,
            ResolveTabIndex = _resolveTabIndex,
            KeyHandlers = _keyHandlers is null ? null : new(_keyHandlers),
            Transition = _transition,
            Layout = _layout,
            Transform = _transform,
            CycleSeconds = _cycleSeconds,
            Plane = _plane is null ? null : _plane with { },
            Paint = _paintRotation is null && _paintTranslation is null && _paintScale is null &&
                _paintOpacity is null && _paintBackground is null && _paintForeground is null &&
                _rotationMotion is null && _scaleMotion is null && _opacityMotion is null && _translateX is null && _translateY is null &&
                _stateMotion?.HasAnimations != true
                ? null : new(_paintRotation, _paintTranslation, _paintScale, _paintOpacity, _paintBackground, _paintForeground,
                    _rotationMotion, _scaleMotion, _opacityMotion, _translateX, _translateY, _stateMotion?.Capture()),
            VirtualList = _virtualList,
            ScrollAxis = _scrollAxis,
            ScrollPosition = _scrolls ? _scrollPosition ?? new ScrollPosition() : null,
            UsesSharedScrollPosition = _scrolls && _scrollPosition is not null,
            IsCard = _isCard,
            Control = _controlFactory?.Invoke(),
            ChoiceSelection = choiceSelection,
            TextBox = this as FluentTextBox,
            RippleColor = _rippleColor,
            RippleToken = _rippleToken,
            Drawing = Drawing,
            Particles = _particleField,
            ContainsPoint = _containsPoint,
            PointerHandler = _pointerHandler,
            Cursor = _cursor,
            Drag = _drag,
            DragSource = _dragSource,
            DropTarget = _dropTarget,
            Swipes = _swipes
        };

    void IFluentParent.Add(RenderNode node)
    {
        if (_virtualList is not null)
            throw new InvalidOperationException("A virtual list gets its children from its item factory.");

        RenderNode.AddChild(_children ??= [], node);
    }
}
