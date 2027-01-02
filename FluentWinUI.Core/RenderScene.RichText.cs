namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private void ArrangeRichLinks(RenderNode node, RichContent rich, float x, float y, float width,
        float labelHeight, float maxHeight, ITextMeasurer? textMeasurer, UiRect? clip)
    {
        if (textMeasurer is not IRichTextMeasurer inline || width <= 0 || labelHeight <= 0)
        {
            rich.Arranged = null;
            return;
        }
        var plan = rich.Measure(inline, node.Style.Typography, node.Style.TextAlignment, width, maxHeight);
        rich.Arranged = plan;
        float top = y + (labelHeight - plan.Measurement.Height) / 2;
        var viewport = new UiRect(x, y, width, labelHeight);
        UiRect linkClip = clip is { } c ? c.Intersect(viewport) : viewport;
        // One ordinary focus/click child for each visible atomic link. A link
        // can contain several font pieces, but never spans more than one line.
        Span<UiRect> boundsByLink = stackalloc UiRect[node.Children.Length];
        Span<bool> found = stackalloc bool[node.Children.Length];
        found.Clear();
        foreach (var f in plan.Fragments)
        {
            int link = f.Link;
            if (link < 0 || f.Bounds.Width <= 0 || f.Bounds.Height <= 0) continue;
            var b = f.Bounds with { X = x + f.Bounds.X, Y = top + f.Bounds.Y };
            if (found[link])
            {
                var u = boundsByLink[link];
                float l = Math.Min(u.X, b.X), t = Math.Min(u.Y, b.Y);
                boundsByLink[link] = new(l, t, Math.Max(u.Right, b.Right) - l, Math.Max(u.Bottom, b.Bottom) - t);
            }
            else { boundsByLink[link] = b; found[link] = true; }
        }
        for (int link = 0; link < node.Children.Length; link++)
        {
            var bounds = boundsByLink[link];
            if (found[link])
            {
                if (node.InPlaneGroup) node.Children[link].InPlaneGroup = true;
                ArrangeNode(node.Children[link], bounds, textMeasurer, linkClip, true, rowHeight: bounds.Height);
            }
        }
    }
}
