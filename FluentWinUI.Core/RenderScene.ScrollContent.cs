namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private float? _scrollContentViewportHeight;

    private double AvailableScrollHeight(float y, float bottomPadding, UiRect? clip) =>
        _scrollContentViewportHeight ?? ((double)(clip ?? _viewport).Bottom - y - bottomPadding);

    private float ArrangeScrollContent(RenderNode node, ElementLayout layout, ScrollPosition position, UiRect area,
        float viewportLimit, float viewportMinimum, ITextMeasurer? textMeasurer, UiRect? ancestorClip, int ownerIndex)
    {
        var children = layout.Mode == LayoutMode.Flow ? node.Children : UncollapsedChildren(node.Children, area.Width);
        bool wasMeasuring = _measuring;
        float? previousViewportHeight = _scrollContentViewportHeight;
        _scrollContentViewportHeight = viewportLimit;
        try
        {
            // Measure without visiting virtual rows or writing layout boxes. Auto nested scrollers get a stable viewport.
            _measuring = true;
            float extent = ArrangeChildren(children, area, layout, textMeasurer, ancestorClip);
            float viewportHeight = Math.Min(viewportLimit, Math.Max(viewportMinimum, extent));
            _scrollContentViewportHeight = viewportHeight;
            _measuring = wasMeasuring;
            if (wasMeasuring)
                return viewportHeight;

            position.MaximumOffset = Math.Max(0, (double)extent - viewportHeight);
            position.Offset = Math.Min(position.Offset, position.MaximumOffset);
            var viewport = (area with { Height = viewportHeight }).Intersect(ancestorClip ?? _viewport).Intersect(_viewport);
            int viewportIndex = _scrollViewports.Count;
            bool visible = viewport.Width > 0 && viewport.Height > 0;
            if (visible)
                _scrollViewports.Add(default);
            var shifted = area with { Y = Position((double)area.Y - position.Offset) };
            ArrangeChildren(children, shifted, layout, textMeasurer, viewport);
            if (visible)
                RegisterScrollViewport(viewportIndex, new(node, viewport, position.Offset, position.MaximumOffset)
                {
                    OwnerBoxIndex = ownerIndex,
                    PaintAfterBoxIndex = _boxes.Count - 1
                });
            return viewportHeight;
        }
        finally
        {
            _measuring = wasMeasuring;
            _scrollContentViewportHeight = previousViewportHeight;
        }
    }
}
