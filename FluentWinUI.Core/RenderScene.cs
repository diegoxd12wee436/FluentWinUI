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
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_palette, value)) return;
            _palette = value;
            if (_hasPlanes) RefreshPlaneInput();
        }
    }

    // Mutations requested from a synchronous cancellation/focus callback run
    // after the current scene transaction completes, in request order.
    private bool _changingComposition;
    private Queue<Action>? _pendingCompositionChanges;

    private void ChangeComposition(Action change)
    {
        if (_changingComposition)
        {
            (_pendingCompositionChanges ??= []).Enqueue(change);
            return;
        }
        _changingComposition = true;
        try
        {
            change();
            while (_pendingCompositionChanges is { Count: > 0 } pending)
                pending.Dequeue()();
        }
        finally
        {
            _pendingCompositionChanges?.Clear();
            _changingComposition = false;
        }
    }

    public void Add(RenderNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateRoot(node);
        if (_changingComposition)
            (_pendingCompositionChanges ??= []).Enqueue(() => AddCore(node));
        else
            AddCore(node);
    }

    private void AddCore(RenderNode node)
    {
        RenderNode.AddChild(_roots, node);
        node.SetActionsAttached(!_bindingsDetached);
    }

    /// <summary>Replaces the roots with one composition. Apply remains additive.</summary>
    public void Mount(FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        MountSnapshot(root.CreateNode());
    }

    // A root has no Overlay parent. Reject the invalid composition before any
    // native host, focus, action or existing content can be mutated.
    internal static void ValidateRoot(RenderNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Layout.Placement is not null)
            throw new InvalidOperationException($"Place on '{node.Id}' requires an Overlay parent. Put the element inside Overlay(...), not at the root.");
    }

    // Host adapters capture the builder exactly once, validate it before
    // attachment, and mount that same snapshot with its ordinary auto ID.
    internal void MountSnapshot(RenderNode root)
    {
        ValidateRoot(root);
        var roots = new List<RenderNode>(1);
        RenderNode.AddChild(roots, root);
        ChangeComposition(() => ReplaceCompositionCore(roots));
    }

    public void Unmount() => ChangeComposition(() => ReplaceCompositionCore([]));

    /// <summary>Detach before host teardown. Outstanding work is canceled without notifying a closed view.</summary>
    public void SetActionsAttached(bool attached) => ChangeComposition(() => SetActionsAttachedCore(attached));

    private void SetActionsAttachedCore(bool attached)
    {
        _bindingsDetached = !attached;
        if (!attached)
        {
            BeginBindings();
            EndBindings();
            // Cancellation runs user callbacks synchronously. Collect first so
            // opening/closing a popup or changing roots cannot invalidate an enumerator.
            List<FluentAction>? actions = null;
            foreach (var node in _roots) node.CollectActions(ref actions);
            foreach (var entry in _popups) entry.Content.CollectActions(ref actions);
            foreach (var list in _virtualLists.Values)
                foreach (var row in list.Rows.Values) row.CollectActions(ref actions);
            if (actions is not null) foreach (var action in actions) action.SetAttached(false);
            return;
        }
        foreach (var node in _roots) node.SetActionsAttached(true);
        foreach (var entry in _popups) entry.Content.SetActionsAttached(true);
        foreach (var list in _virtualLists.Values)
            foreach (var row in list.Rows.Values) row.SetActionsAttached(true);
    }
}
