namespace FluentWinUI.Core;

public interface IFluentParent
{
    void Add(RenderNode node);
}

public partial class FluentElement : IFluentParent
{
    private readonly string _id;
    private List<RenderNode>? _children;
    private string _text = "";
    private string? _automationName;
    private string? _tooltipText;
    private string? _badgeText;
    private bool _isButton;
    private bool _isCard;
    private Action? _click;
    private Func<FluentAction>? _clickAsync;

    private protected FluentElement(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _id = id;
    }

    /// <summary>Creates an element with an ID unique among siblings. Use Text for its visible label.</summary>
    public static FluentElement Design(string id) => new(id);

    public static FluentElement Button(string id) => Design(id).AsButton();
    public static FluentTextBox TextBox(string id, string label) => new(id, label);
    public static FluentElement Panel(string id) => Design(id);
    public static FluentElement Card(string id)
    {
        var card = Panel(id).Padding(Space.L).Background(ThemeColor.SurfaceRaised).BorderRadius(Radius.Card)
            .Elevation(2).Animate(AnimationCurve.EaseOut);
        card._isCard = true;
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
            _children?.RemoveRange(previousCount, _children.Count - previousCount);
            throw;
        }

        return this;
    }

    public void Apply(IFluentParent parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (ReferenceEquals(parent, this))
            throw new ArgumentException("An element cannot be applied to itself.", nameof(parent));

        parent.Add(CreateNode());
    }

    internal RenderNode CreateNode()
    {
        if (this is FluentTextBox && (_isButton || _click != null || _clickAsync != null || _children?.Count > 0))
            throw new InvalidOperationException("A native text field cannot be a button or a container.");
        if (_radioGroup is { } group)
            return CreateRadioGroup(group.Labels, group.SelectedIndex, group.Changed);
        if (_tabs is { } tabs)
            return CreateTabs(tabs.Items, tabs.SelectedIndex, tabs.Changed);
        var children = _children?.ToArray() ?? [];
        for (int i = 0; i < children.Length; i++)
            children[i] = children[i].CopyActions();
        return CreateNode(children);
    }

    private RenderNode CreateNode(RenderNode[] children, ChoiceSelection? choiceSelection = null) =>
        new(_id, _text, _isButton, ResolveStyle(), _clickAsync is { } create ? create().Activate : _click, children)
        {
            AutomationName = _automationName,
            TooltipText = _tooltipText,
            BadgeText = _badgeText,
            TabIndex = _tabIndex,
            ResolveTabIndex = _resolveTabIndex,
            KeyHandlers = _keyHandlers is null ? null : new(_keyHandlers),
            Transition = _transition,
            Layout = _layout,
            Transform = _transform,
            Paint = _paintRotation is null && _paintTranslation is null && _paintScale is null &&
                _paintOpacity is null && _paintBackground is null && _paintForeground is null &&
                _rotationMotion is null && _scaleMotion is null && _opacityMotion is null
                ? null : new(_paintRotation, _paintTranslation, _paintScale, _paintOpacity, _paintBackground, _paintForeground,
                    _rotationMotion, _scaleMotion, _opacityMotion),
            VirtualList = _virtualList,
            ScrollPosition = _scrolls ? _scrollPosition ?? new ScrollPosition() : null,
            IsCard = _isCard,
            Control = _controlFactory?.Invoke(),
            ChoiceSelection = choiceSelection,
            TextBox = this as FluentTextBox,
            RippleColor = _rippleColor,
            Drawing = Drawing,
            ContainsPoint = _containsPoint,
            PointerHandler = _pointerHandler,
            Cursor = _cursor,
            Drag = _drag,
            Swipes = _swipes
        };

    void IFluentParent.Add(RenderNode node)
    {
        if (_virtualList is not null)
            throw new InvalidOperationException("A virtual list gets its children from its item factory.");

        RenderNode.AddChild(_children ??= [], node);
    }
}
