namespace FluentWinUI.Core;

public sealed partial class RenderNode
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
    public string DisplayText => Control?.SelectedLabel ?? Text;
    public string? TooltipText { get; internal init; }
    public bool IsButton { get; }
    public bool IsCard { get; internal init; }
    public ElementControl? Control { get; internal init; }
    public FluentTextBox? TextBox { get; internal init; }
    public UiColor? RippleColor { get; internal init; }
    public ElementStyle Style { get; }
    public bool IsScrollContainer => ScrollPosition is not null || VirtualList is not null;
    public bool IsRadioGroup => RadioSelection is not null;
    public RenderNode? SelectedRadioOption => RadioSelection?.Selected;
    public RenderNode? RadioGroup => Control?.RadioSelection?.Owner;
    public RenderNode? DropdownOwner { get; internal set; }
    public ElementTransform Transform { get; internal init; } = ElementTransform.Identity;
    internal Action? Click { get; }
    internal RadioSelection? RadioSelection { get; init; }
    internal RenderNode[] Children { get; }
    internal (AnimationCurve Curve, TimeSpan Duration) Transition { get; init; }
    internal ElementLayout Layout { get; init; }
    internal VirtualListDefinition? VirtualList { get; init; }
    internal ScrollPosition? ScrollPosition { get; init; }
    internal Delegate? Drawing { get; init; }
    internal Func<ElementPointerPosition, bool>? ContainsPoint { get; init; }
    internal Action<ElementPointerEvent>? PointerHandler { get; init; }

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
