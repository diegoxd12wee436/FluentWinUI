using System.Globalization;

namespace FluentWinUI.Core;

public interface IFluentParent
{
    void Add(RenderNode node);
}

public sealed class FluentElement : IFluentParent
{
    private readonly string _id;
    private readonly List<RenderNode> _children = [];
    private string _text = "";
    private bool _isButton;
    private UiColor? _background;
    private UiColor? _foreground;
    private UiColor? _hover;
    private float? _radius;
    private Action? _click;

    private FluentElement(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _id = id;
    }

    public static FluentElement Design(string id) => new(id);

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

    public FluentElement Background(string color)
    {
        _background = UiColor.Parse(color);
        return this;
    }

    public FluentElement TextColor(string color)
    {
        _foreground = UiColor.Parse(color);
        return this;
    }

    public FluentElement BorderRadius(float radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        if (!float.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));

        _radius = radius;
        return this;
    }

    public FluentElement Hover(string bg)
    {
        _hover = UiColor.Parse(bg);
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

        var style = new ElementStyle(
            _background ?? (_isButton ? new UiColor(0, 81, 194) : default),
            _foreground ?? (_isButton ? new UiColor(255, 255, 255) : new UiColor(27, 30, 35)),
            _hover ?? (_isButton && _background is null ? new UiColor(0, 63, 156) : null),
            _radius ?? (_isButton ? 8 : 0));
        parent.Add(new RenderNode(_id, _text, _isButton, style, _click, _children.ToArray()));
    }

    void IFluentParent.Add(RenderNode node) => RenderNode.AddChild(_children, node);
}

public readonly record struct UiColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    public static UiColor Parse(string color)
    {
        ArgumentNullException.ThrowIfNull(color);
        if ((color.Length is not (7 or 9)) || color[0] != '#' ||
            !uint.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
        {
            throw new FormatException("Use #RRGGBB or #AARRGGBB for colors.");
        }

        return new((byte)(value >> 16), (byte)(value >> 8), (byte)value,
            color.Length == 9 ? (byte)(value >> 24) : (byte)255);
    }
}

public readonly record struct ElementStyle(UiColor Background, UiColor Foreground, UiColor? HoverBackground, float Radius);

public sealed class RenderNode
{
    internal RenderNode(string id, string text, bool isButton, ElementStyle style, Action? click, RenderNode[] children)
    {
        Id = id;
        Text = text;
        IsButton = isButton;
        Style = style;
        Click = click;
        Children = children;
    }

    public string Id { get; }
    public string Text { get; }
    public bool IsButton { get; }
    public ElementStyle Style { get; }
    internal Action? Click { get; }
    internal RenderNode[] Children { get; }

    internal static void AddChild(List<RenderNode> siblings, RenderNode node)
    {
        foreach (var sibling in siblings)
        {
            if (StringComparer.Ordinal.Equals(sibling.Id, node.Id))
                throw new InvalidOperationException($"An element named '{node.Id}' already exists in this parent.");
        }

        siblings.Add(node);
    }
}
