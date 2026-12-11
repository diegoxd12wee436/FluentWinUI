namespace FluentWinUI.Core;

public interface IFluentParent
{
    void Add(RenderNode node);
}

public sealed partial class FluentElement : IFluentParent
{
    private readonly string _id;
    private readonly List<RenderNode> _children = [];
    private string _text = "";
    private bool _isButton;
    private bool _isCard;
    private Action? _click;

    private FluentElement(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _id = id;
    }

    /// <summary>Creates an element with an ID unique among siblings. Use Text for its visible label.</summary>
    public static FluentElement Design(string id) => new(id);

    public static FluentElement Button(string id) => Design(id).AsButton();
    public static FluentElement Panel(string id) => Design(id);
    public static FluentElement Card(string id)
    {
        var card = Panel(id).Padding(16).Background("#172535").BorderRadius(12)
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
        return this;
    }

    public void Apply(IFluentParent parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (ReferenceEquals(parent, this))
            throw new ArgumentException("An element cannot be applied to itself.", nameof(parent));

        parent.Add(CreateNode());
    }

    internal RenderNode CreateNode() =>
        new(_id, _text, _isButton, ResolveStyle(), _click, _children.ToArray())
        {
            Transition = _transition,
            Layout = _layout,
            VirtualList = _virtualList,
            IsCard = _isCard,
            Control = _controlFactory?.Invoke(),
            RippleColor = _rippleColor,
            Drawing = Drawing,
            ContainsPoint = _containsPoint,
            PointerHandler = _pointerHandler
        };

    void IFluentParent.Add(RenderNode node)
    {
        if (_virtualList is not null)
            throw new InvalidOperationException("A virtual list gets its children from its item factory.");

        RenderNode.AddChild(_children, node);
    }
}
