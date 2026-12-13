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
}
