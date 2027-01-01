using System.Runtime.CompilerServices;

namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private float? _scrollContentViewportHeight;
    private readonly ConditionalWeakTable<RenderNode[], ScrollStack> _scrollStacks = new();

    // A vertical stack fixes the horizontal slot of every direct child. Keep only
    // intrinsic geometry here. Scroll offsets, clips and paint indices are live.
    private sealed class ScrollStack(int count)
    {
        internal readonly ScrollRow[] Rows = new ScrollRow[count];
        internal float X, Width;
        internal ITextMeasurer? Measurer;
        internal long Version;
    }

    private readonly record struct ScrollRow(string? Text, UiRect Bounds, UiRect Content,
        float OccupiedHeight, float MarginTop, float PaddingTop);

    private ScrollRow[]? GetScrollRows(RenderNode[] children, UiRect area, ITextMeasurer? measurer)
    {
        if (children.Length == 0)
            return null;
        long? version = measurer is null ? 0 : measurer.MeasurementVersion;
        if (version is null)
            return null;
        var stack = _scrollStacks.GetValue(children, static items => new ScrollStack(items.Length));
        if (stack.X != area.X || stack.Width != area.Width ||
            !ReferenceEquals(stack.Measurer, measurer) || stack.Version != version.Value)
        {
            Array.Clear(stack.Rows);
            stack.X = area.X;
            stack.Width = area.Width;
            stack.Measurer = measurer;
            stack.Version = version.Value;
        }
        return stack.Rows;
    }

    private static bool CanRetainScrollRow(RenderNode node)
    {
        var layout = node.Layout;
        return !node.InPlaneGroup && node.Plane is null &&
            node.Children.Length == 0 && !node.IsScrollContainer && !node.IsCard &&
            node.Control is null && node.TextBox is null && node.TabPanelOwner is null &&
            node.Cursor is null && node.TooltipText is null && layout.Rows is null &&
            layout.IsEnabled && layout.ResolveEnabled is null && layout.Opacity == 1 &&
            layout.Visibility == ElementVisibility.Visible && layout.ResolveVisibility is null &&
            layout.WidthVisibility is null && layout.ResponsiveRules is null;
    }

    private void AppendScrollRow(RenderNode node, in ScrollRow row, float y, UiRect? clip)
    {
        float top = Position((double)y + row.MarginTop);
        var bounds = row.Bounds with { Y = top };
        _boxes.Add(new LayoutBox(node, bounds, row.Content.Height)
        {
            ContentBounds = row.Content with { Y = Position((double)top + row.PaddingTop) },
            ClipBounds = clip,
            LastDescendantIndex = _boxes.Count,
            PopupRoot = _arrangingPopup,
            IsPassiveTopLayer = _arrangingPopup is not null && _arrangingPopup == _tooltipContent
        });
    }

    private double AvailableScrollHeight(float y, float bottomPadding, UiRect? clip) =>
        _scrollContentViewportHeight ?? ((double)(clip ?? _viewport).Bottom - y - bottomPadding);

    private float ArrangeScrollContent(RenderNode node, ElementLayout layout, ScrollPosition position, UiRect area,
        float viewportLimit, float viewportMinimum, ITextMeasurer? textMeasurer, UiRect? ancestorClip, int ownerIndex)
    {
        var children = layout.Mode == LayoutMode.Flow ? node.Children : UncollapsedChildren(node.Children, area.Width);
        var rows = layout.Mode == LayoutMode.Vertical ? GetScrollRows(children, area, textMeasurer) : null;
        bool wasMeasuring = _measuring;
        float? previousViewportHeight = _scrollContentViewportHeight;
        _scrollContentViewportHeight = viewportLimit;
        try
        {
            // Measure without visiting virtual rows or writing layout boxes. Auto nested scrollers get a stable viewport.
            _measuring = true;
            float extent = rows is null ? ArrangeChildren(node, children, area, layout, textMeasurer, ancestorClip)
                : ArrangeVertical(children, area, layout.Gap, textMeasurer, ancestorClip, scrollRows: rows);
            float viewportHeight = Math.Min(viewportLimit, Math.Max(viewportMinimum, extent));
            _scrollContentViewportHeight = viewportHeight;
            _measuring = wasMeasuring;
            if (wasMeasuring)
                return viewportHeight;

            var viewport = area with { Height = viewportHeight };
            float localBottom = viewport.Bottom;
            if (!node.InPlaneGroup)
                viewport = viewport.Intersect(ancestorClip ?? _viewport).Intersect(_viewport);
            int viewportIndex = _scrollViewports.Count;
            bool visible = viewport.Width > 0 && viewport.Height > 0;
            // Match uniform VirtualList: a viewport clipped at the bottom must
            // still be able to bring its final content into the visible area.
            // Top-only clipping does not extend the logical end. Preserve the
            // local plane viewport and the original limit while fully hidden.
            double viewportEnd = visible && viewport.Bottom < localBottom
                ? Math.Clamp((double)viewport.Bottom - area.Y, 0, viewportHeight)
                : viewportHeight;
            position.MaximumOffset = Math.Max(0, (double)extent - viewportEnd);
            position.Offset = Math.Min(position.Offset, position.MaximumOffset);
            if (visible)
                _scrollViewports.Add(default);
            var shifted = area with { Y = Position((double)area.Y - position.Offset) };
            if (rows is null)
                ArrangeChildren(node, children, shifted, layout, textMeasurer, viewport);
            else
                ArrangeVertical(children, shifted, layout.Gap, textMeasurer, viewport, scrollRows: rows);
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
