namespace FluentWinUI.Core;

public sealed partial class RenderNode
{
    internal RenderNode(string id, string text, bool isButton, ElementStyle style, Action? click, RenderNode[] children)
    {
        Id = id;
        Text = text;
        IsButton = isButton;
        _design = new(style);
        Click = click;
        Children = children;
        _hasAsyncAction = click?.Target is FluentAction;
        foreach (var child in children)
            if (child._hasAsyncAction) { _hasAsyncAction = true; break; }
    }

    // Only initialized at construction. Uniform rows share these two large values.
    private sealed class Design(ElementStyle style)
    {
        internal readonly ElementStyle Style = style;
        internal ElementLayout Layout;
    }
    private readonly Design _design;
    public string Id { get; private set; }
    public string Text { get; internal set; }
    public string DisplayText => Control?.SelectedLabel ?? Text;
    public string? AutomationName { get; internal init; }
    public string? TooltipText { get; internal init; }
    public string? BadgeText { get; internal init; }
    public bool IsButton { get; }
    public bool IsCard { get; internal init; }
    public ElementControl? Control { get; internal init; }
    public FluentTextBox? TextBox { get; internal init; }
    public UiColor? RippleColor { get; internal init; }
    public ElementStyle Style => _design.Style;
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
    internal Action? Click { get; private set; }
    internal int TabIndex { get; init; }
    internal Func<int>? ResolveTabIndex { get; init; }
    internal Dictionary<FluentKey, Action>? KeyHandlers { get; init; }
    internal ChoiceSelection? ChoiceSelection { get; init; }
    internal RenderNode[] Children { get; private set; }
    public FluentAction? AsyncAction => Click?.Target as FluentAction;
    private readonly bool _hasAsyncAction;

    // Child() captures configuration. Only the paths with stateful actions need
    // new command instances when a configured tree is mounted a second time.
    internal RenderNode CopyActions()
    {
        if (!_hasAsyncAction) return this;
        RenderNode[]? copy = null;
        for (int i = 0; i < Children.Length; i++)
        {
            var child = Children[i].CopyActions();
            if (child != Children[i]) (copy ??= (RenderNode[])Children.Clone())[i] = child;
        }
        var action = AsyncAction;
        if (copy is null && action is null) return this;
        var result = (RenderNode)MemberwiseClone();
        if (copy != null) result.Children = copy;
        if (action != null) result.Click = action.Copy().Activate;
        return result;
    }

    internal void SetActionsAttached(bool attached)
    {
        if (!_hasAsyncAction) return;
        AsyncAction?.SetAttached(attached);
        foreach (var child in Children) child.SetActionsAttached(attached);
    }
    internal (AnimationCurve Curve, TimeSpan Duration) Transition { get; init; }
    internal ElementLayout Layout { get => _design.Layout; init => _design.Layout = value; }
    internal VirtualListDefinition? VirtualList { get; init; }
    internal ScrollPosition? ScrollPosition { get; init; }
    internal Delegate? Drawing { get; init; }
    internal Func<ElementPointerPosition, bool>? ContainsPoint { get; init; }
    internal Action<ElementPointerEvent>? PointerHandler { get; init; }
    internal CursorKind? Cursor { get; init; }
    internal DragBinding? Drag { get; init; }
    internal SwipeBinding[] Swipes { get; init; } = [];
    internal bool HasGestures => Drag is not null || Swipes.Length > 0;

    internal bool IsVirtualTextRow { get; private set; }

    public bool CanCacheRowPixels { get; private set; }

    internal RenderNode BindRow(int index, string text, Action<int>? activate, bool cachePixels)
    {
        // Never rebind a live identity held by focus, input or automation.
        var row = (RenderNode)MemberwiseClone();
        row.IsVirtualTextRow = true;
        row.CanCacheRowPixels = cachePixels && Paint is null && Drawing is null &&
            Transform.IsIdentity && BadgeText is null && !Style.Backdrop.HasBlur && Style.Icon is null &&
            Style.Image is null && !Style.HasGradient && !Style.Border.IsVisible && Style.Shadow == default &&
            Style.AdditionalShadows.IsEmpty && Style.HoverElevation == 0 && Style.HoverScale == 1;
        row.Id = $"{Id}-{index}";
        row.Text = text ?? throw new InvalidOperationException("A virtual row label cannot be null.");
        if (activate is not null)
            row.Click = BindClick(activate, index);
        return row;

        static Action BindClick(Action<int> click, int item) => () => click(item);
    }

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
