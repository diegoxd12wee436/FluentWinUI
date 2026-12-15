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
    public string? AutomationName { get; internal init; }
    public string? TooltipText { get; internal init; }
    public string? BadgeText { get; internal init; }
    public bool IsButton { get; }
    public bool IsCard { get; internal init; }
    public ElementControl? Control { get; internal init; }
    public FluentTextBox? TextBox { get; internal init; }
    public UiColor? RippleColor { get; internal init; }
    public ElementStyle Style { get; }
    public bool IsScrollContainer => ScrollPosition is not null || VirtualList is not null;
    public bool IsRadioGroup => ChoiceSelection is { TabPanels: null };
    public bool IsTabGroup => ChoiceSelection?.TabPanels is not null;
    public RenderNode? SelectedRadioOption => IsRadioGroup ? ChoiceSelection?.Selected : null;
    public RenderNode? SelectedTab => IsTabGroup ? ChoiceSelection?.Selected : null;
    public RenderNode? RadioGroup => Control?.Kind == ControlKind.Radio ? ChoiceGroup : null;
    public RenderNode? ChoiceGroup => Control?.ChoiceSelection?.Owner;
    public RenderNode? TabPanel => Control is { Kind: ControlKind.Tab, ChoiceSelection.TabPanels: { } panels } control
        ? panels[control.ChoiceIndex] : null;
    public RenderNode? TabPanelOwner { get; internal set; }
    public RenderNode? DropdownOwner { get; internal set; }
    public ElementTransform Transform { get; internal init; } = ElementTransform.Identity;
    internal Action? Click { get; }
    internal int TabIndex { get; init; }
    internal Func<int>? ResolveTabIndex { get; init; }
    internal Dictionary<FluentKey, Action>? KeyHandlers { get; init; }
    internal ChoiceSelection? ChoiceSelection { get; init; }
    internal RenderNode[] Children { get; }
    internal (AnimationCurve Curve, TimeSpan Duration) Transition { get; init; }
    internal ElementLayout Layout { get; init; }
    internal VirtualListDefinition? VirtualList { get; init; }
    internal ScrollPosition? ScrollPosition { get; init; }
    internal Delegate? Drawing { get; init; }
    internal Func<ElementPointerPosition, bool>? ContainsPoint { get; init; }
    internal Action<ElementPointerEvent>? PointerHandler { get; init; }
    internal CursorKind? Cursor { get; init; }
    internal DragBinding? Drag { get; init; }
    internal SwipeBinding[] Swipes { get; init; } = [];
    internal bool HasGestures => Drag is not null || Swipes.Length > 0;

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
