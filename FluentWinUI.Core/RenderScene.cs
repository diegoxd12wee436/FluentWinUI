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

    // Virtual row eviction, binding and focus callbacks can synchronously
    // request a different composition and layout. Finish the current operation
    // before applying their requests in order; otherwise they invalidate its
    // live arrays and viewport indices. Layout is not composition teardown:
    // input callbacks retain their ordinary behavior during a layout pass.
    private bool _changingComposition, _arrangingLayout, _drainingSceneChanges;
    private Queue<Action>? _pendingCompositionChanges;
    private bool SceneChangeInProgress => _changingComposition || _arrangingLayout;

    private void DeferComposition(Action change) =>
        (_pendingCompositionChanges ??= []).Enqueue(() => ChangeComposition(change));

    private void ChangeComposition(Action change)
    {
        if (SceneChangeInProgress)
        {
            DeferComposition(change);
            return;
        }
        _changingComposition = true;
        try
        {
            change();
        }
        catch
        {
            _pendingCompositionChanges?.Clear();
            throw;
        }
        finally
        {
            _changingComposition = false;
        }
        DrainSceneChanges();
    }

    private void DrainSceneChanges()
    {
        if (_drainingSceneChanges || _pendingCompositionChanges is not { Count: > 0 } pending)
            return;

        _drainingSceneChanges = true;
        try
        {
            // Drain complete FIFO batches. A callback producing a large finite
            // batch is fine; a self-sustaining chain must not hang the UI thread.
            int waves = 0;
            while (pending.Count != 0)
            {
                if (++waves > 256)
                    throw new InvalidOperationException("Scene callbacks repeatedly requested composition or layout without settling.");
                int count = pending.Count;
                while (count-- > 0)
                    pending.Dequeue()();
            }
        }
        finally
        {
            pending.Clear();
            _drainingSceneChanges = false;
        }
    }

    public void Add(RenderNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateRoot(node);
        if (SceneChangeInProgress)
            DeferComposition(() => AddCore(node));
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
            if (_drop is not null) CancelPointer();
            FinishStateMotion();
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
