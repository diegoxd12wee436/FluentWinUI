namespace FluentWinUI.Core;

public sealed partial class RenderScene : IFluentParent
{
    private readonly List<RenderNode> _roots = [];
    private readonly TimeProvider _clock;

    public RenderScene() : this(TimeProvider.System) { }

    public RenderScene(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    private FluentPalette _palette = FluentPalette.Light;

    public FluentPalette Palette
    {
        get => _palette;
        set => _palette = value ?? throw new ArgumentNullException(nameof(value));
    }

    public void Add(RenderNode node) => RenderNode.AddChild(_roots, node);

    /// <summary>Replaces the roots with one composition. Apply remains additive.</summary>
    public void Mount(FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var content = new RenderScene(_clock);
        root.Apply(content);
        ReplaceComposition(content);
    }

    public void Unmount() => ReplaceComposition(new RenderScene(_clock));

    /// <summary>Detach before host teardown. Outstanding work is canceled without notifying a closed view.</summary>
    public void SetActionsAttached(bool attached)
    {
        _bindingsDetached = !attached;
        if (!attached)
        {
            BeginBindings();
            EndBindings();
        }
        foreach (var node in _roots) node.SetActionsAttached(attached);
        foreach (var entry in _popups) entry.Content.SetActionsAttached(attached);
        foreach (var list in _virtualLists.Values)
            foreach (var row in list.Rows.Values) row.SetActionsAttached(attached);
    }
}
