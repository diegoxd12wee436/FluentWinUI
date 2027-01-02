namespace FluentWinUI.Core;

public sealed partial class RenderNode
{
    internal RenderNode(string? id, string text, bool isButton, ElementStyle style, Action? click, RenderNode[] children,
        ElementBindings? bindings = null)
    {
        _id = id;
        Text = text;
        IsButton = isButton;
        _design = new(style);
        Click = click;
        Children = children;
        Bindings = bindings;
        _hasMountedState = click?.Target is FluentAction || bindings?.Text is not null;
        foreach (var child in children)
        {
            _childMayHaveGroups |= child.MayHaveGroups;
            _hasMountedState |= child._hasMountedState;
            SharesChildDepth |= child.Plane is { Depth: not 0 };
        }
    }

    // Only initialized at construction. Uniform rows share these two large values.
    private sealed class Design(ElementStyle style)
    {
        internal readonly ElementStyle Style = style;
        internal ElementLayout Layout;
        internal ParticleField? Particles;
    }
    private readonly Design _design;
    private string? _id;
    // Standalone nodes (e.g. popup content) occupy the first position.
    public string Id => _id ?? "@auto:0";
    internal void SetRowKey(string key) => _id = key;
    // Back is captured before all front children may have been added. Give
    // its anonymous root a face-specific stable identity without changing
    // the reusable template or depending on the number of front children.
    internal RenderNode CaptureBackIdentity(ReadOnlySpan<RenderNode> front)
    {
        string id = _id ?? "@auto:back";
        foreach (var sibling in front)
            if (StringComparer.Ordinal.Equals(sibling.Id, id))
                throw new InvalidOperationException($"An element named '{id}' already exists in this parent. Give the back face a distinct ID.");
        if (_id is not null) return this;
        var result = (RenderNode)MemberwiseClone();
        result._id = id;
        return result;
    }
    public string Text { get; internal set; }
    public string DisplayText => Control?.SelectedLabel ?? Text;
    public string? AutomationName
    {
        get => field ?? ((IsSemanticText || IsVirtualTextRow) && !IsActionable && !string.IsNullOrWhiteSpace(Text) ? Text : null);
        internal init;
    }
    internal bool IsSemanticText { get; init; }
    internal bool IntrinsicText { get; init; }
    public string? TooltipText { get; internal init; }
    public string? BadgeText { get; internal init; }
    public bool IsButton { get; }
    /// <summary>Participates in button activation without requiring button styling or sizing.</summary>
    public bool IsActionable => CanFlip || IsButton || CanDragRotate ||
        (Click is not null && Control is null && ChoiceSelection is null && !IsScrollContainer);
    public bool IsCard { get; internal init; }
    public ElementControl? Control { get; internal set; }
    public FluentTextBox? TextBox { get; internal init; }
    public UiColor? RippleColor { get; internal init; }
    internal ThemeColor? RippleToken { get; init; }
    public UiColor? ResolveRippleColor(FluentPalette palette) =>
        RippleToken is { } token ? palette[token] : RippleColor;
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
    internal ChoiceSelection? ChoiceSelection { get; set; }
    internal RenderNode[] Children { get; private set; }
    public FluentAction? AsyncAction => Click?.Target as FluentAction;
    internal ElementBindings? Bindings { get; }
    private readonly bool _hasMountedState;

    // Children captured by a builder are templates, not live nodes. Share the
    // immutable design and callbacks, but give each mount its own control state.
    internal RenderNode CopyForMount(ChoiceSelection? group = null)
    {
        var result = (RenderNode)MemberwiseClone();
        result.Geometry = null;
        result.CompletedMotionElapsed = default;
        if (Paint is { StateMotion: { } motion }) result.Paint = Paint with { StateMotion = motion.CopyForMount() };
        result.ResetRichCopy();
        result.InPlaneGroup = false;
        result._front = null;
        if (AsyncAction is { } action) result.Click = action.Copy().Activate;
        if (ScrollPosition is { } position && !UsesSharedScrollPosition)
            result.ScrollPosition = new ScrollPosition(position.Offset);
        if (ChoiceSelection is { } owner)
        {
            group = owner.CopyEmpty();
            result.ChoiceSelection = group;
            group.Owner = result;
        }
        if (Control is { } control)
        {
            result.Control = control.Copy();
            if (control.ChoiceSelection is not null && group is not null)
            {
                result.Control.JoinChoiceGroup(group, control.ChoiceIndex);
                group.Options[control.ChoiceIndex] = result;
            }
        }
        if (TabPanelOwner?.Control is { } tab && group?.TabPanels is { } panels)
        {
            result.TabPanelOwner = group.Options[tab.ChoiceIndex];
            panels[tab.ChoiceIndex] = result;
        }
        if (Children.Length != 0)
        {
            result.Children = new RenderNode[Children.Length];
            for (int i = 0; i < Children.Length; i++)
                result.Children[i] = Children[i].CopyForMount(group);
        }
        return result;
    }

    internal void CollectActions(ref List<FluentAction>? actions)
    {
        if (!_hasMountedState) return;
        if (AsyncAction is { } action) (actions ??= []).Add(action);
        foreach (var child in Children) child.CollectActions(ref actions);
    }

    internal void SetActionsAttached(bool attached)
    {
        if (!_hasMountedState) return;
        AsyncAction?.SetAttached(attached);
        foreach (var child in Children) child.SetActionsAttached(attached);
    }
    internal (AnimationCurve Curve, TimeSpan Duration) Transition { get; init; }
    internal ElementLayout Layout { get => _design.Layout; init => _design.Layout = value; }
    internal VirtualListDefinition? VirtualList { get; init; }
    internal ScrollAxis ScrollAxis { get; init; }
    internal ScrollPosition? ScrollPosition { get; set; }
    internal bool UsesSharedScrollPosition { get; init; }
    internal Delegate? Drawing { get; init; }
    internal Func<ElementPointerPosition, bool>? ContainsPoint { get; init; }
    internal Action<ElementPointerEvent>? PointerHandler { get; init; }
    internal CursorKind? Cursor { get; init; }
    internal DragBinding? Drag { get; init; }
    internal SwipeBinding[] Swipes { get; init; } = [];
    internal bool CanDragRotate => Plane is { DragRotate: true } && Geometry is { Flat: false };
    internal bool HasGestures => DragSource is not null || Drag is not null || Swipes.Length > 0 || CanDragRotate;

    internal bool IsVirtualTextRow { get; private set; }

    public bool CanCacheRowPixels { get; private set; }

    internal RenderNode BindRow(int index, string text, Action<int>? activate, bool cachePixels)
    {
        // Never rebind a live identity held by focus, input or automation.
        var row = (RenderNode)MemberwiseClone();
        row.CompletedMotionElapsed = default;
        if (Paint is { StateMotion: { } motion }) row.Paint = Paint with { StateMotion = motion.CopyForMount() };
        row.IsVirtualTextRow = true;
        row.CanCacheRowPixels = cachePixels && Rich is null && Paint is null && Drawing is null && Particles is null &&
            Transform.IsIdentity && BadgeText is null && !Style.Backdrop.HasBlur && Style.Icon is null &&
            Style.Image is null && !Style.HasGradient && !Style.Border.IsVisible && Style.Shadow == default &&
            Style.AdditionalShadows.IsEmpty && Style.HoverElevation == 0 && Style.HoverScale == 1 && Style.PressedScale == 1;
        row._id = $"{Id}-{index}";
        row.Text = text ?? throw new InvalidOperationException("A virtual row label cannot be null.");
        if (activate is not null)
            row.Click = BindClick(activate, index);
        return row;

        static Action BindClick(Action<int> click, int item) => () => click(item);
    }

    // Small UI containers avoid a second collection. Large sibling sets get a
    // lazy ordinal index; weak ownership follows the lifetime of the list.
    private const int SiblingIndexThreshold = 32;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<RenderNode>, HashSet<string>>
        SiblingIndices = new();

    internal static void InvalidateChildIndex(List<RenderNode> siblings) => SiblingIndices.Remove(siblings);

    internal static void AddChild(List<RenderNode> siblings, RenderNode node)
    {
        node._id ??= string.Create(System.Globalization.CultureInfo.InvariantCulture, $"@auto:{siblings.Count}");
        bool unique;
        if (siblings.Count >= SiblingIndexThreshold)
        {
            if (!SiblingIndices.TryGetValue(siblings, out var index))
            {
                index = new HashSet<string>(siblings.Count, StringComparer.Ordinal);
                foreach (var sibling in siblings) index.Add(sibling.Id);
                SiblingIndices.Add(siblings, index);
            }
            unique = index.Add(node.Id);
        }
        else
        {
            unique = true;
            foreach (var sibling in siblings)
                if (StringComparer.Ordinal.Equals(sibling.Id, node.Id))
                {
                    unique = false;
                    break;
                }
        }
        if (!unique)
            throw new InvalidOperationException($"An element named '{node.Id}' already exists in this parent.");

        siblings.Add(node);
    }
}
