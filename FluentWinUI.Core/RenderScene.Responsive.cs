namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private readonly Dictionary<(RenderNode Node, float Width), bool> _widthVisibility = [];
    private readonly Dictionary<(RenderNode Node, float Width), ElementLayout> _responsiveLayouts = [];

    private ElementLayout ResolveResponsiveLayout(RenderNode node, float width)
    {
        var layout = node.Layout;
        if (layout.ResponsiveRules is not { } rules)
            return layout;
        var key = (node, width);
        if (_responsiveLayouts.TryGetValue(key, out var result))
            return result;

        foreach (var rule in rules)
            if (rule.Condition(width))
                layout = rule.Apply(layout);
        _responsiveLayouts.Add(key, layout);
        return layout;
    }

    private bool IsVisibleAtWidth(RenderNode node, float? width)
    {
        if (node.Layout.WidthVisibility is not { } condition || width is not { } value)
            return true;
        var key = (node, value);
        if (!_widthVisibility.TryGetValue(key, out bool visible))
        {
            visible = condition(value);
            _widthVisibility.Add(key, visible);
        }
        return visible;
    }
}
