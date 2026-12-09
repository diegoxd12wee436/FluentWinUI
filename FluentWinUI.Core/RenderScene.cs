namespace FluentWinUI.Core;

public sealed partial class RenderScene : IFluentParent
{
    private readonly List<RenderNode> _roots = [];

    public void Add(RenderNode node) => RenderNode.AddChild(_roots, node);
}
