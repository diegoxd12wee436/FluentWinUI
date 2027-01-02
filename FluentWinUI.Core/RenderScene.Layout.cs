using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FluentWinUI.Core;

public readonly record struct UiRect(float X, float Y, float Width, float Height)
{
    public float Right => Math.Min(float.MaxValue, X + Width);
    public float Bottom => Math.Min(float.MaxValue, Y + Height);

    public bool Contains(float x, float y) =>
        x >= X && x < Right && y >= Y && y < Bottom;

    internal UiRect Intersect(UiRect other)
    {
        float left = Math.Max(X, other.X);
        float top = Math.Max(Y, other.Y);
        return new(left, top, Math.Max(0, Math.Min(Right, other.Right) - left),
            Math.Max(0, Math.Min(Bottom, other.Bottom) - top));
    }
}

public readonly record struct LayoutBox(RenderNode Node, UiRect Bounds, float ContentHeight)
{
    public UiRect ProjectedBounds => Node.Geometry?.Clipped ?? Bounds;
    public UiRect ContentBounds { get; init; } = new(Bounds.X, Bounds.Y, Bounds.Width, ContentHeight);
    public UiRect? ClipBounds { get; init; }
    public RenderNode? GpuCard { get; init; }
    public bool IsHidden { get; init; }
    public bool IsEnabled { get; init; } = true;
    public float EffectiveOpacity { get; init; } = 1;
    public float LayerOpacity { get; init; } = 1;
    public int LastDescendantIndex { get; init; }
    public bool ClipsDescendants => Node.Layout.Width is not null && Node.Layout.Height is not null &&
        !Node.IsScrollContainer;
    internal RenderNode? PopupRoot { get; init; }
    internal bool IsPassiveTopLayer { get; init; }
    internal GroupScope? GroupScope { get; init; }
}

public sealed partial class RenderScene
{
    private const float Gap = 8;
    private const float ChoiceIndicatorSpace = 28;
    private readonly List<LayoutBox> _boxes = [];
    private UiRect _viewport;
    private readonly Dictionary<RenderNode, ElementVisibility> _visibility = [];
    private bool _measuring;

    public ReadOnlySpan<LayoutBox> Boxes => CollectionsMarshal.AsSpan(_boxes);

    public bool HasVisibleGpuCard()
    {
        foreach (ref readonly var box in Boxes)
        {
            if (!box.Node.IsCard || box.IsHidden || box.EffectiveOpacity == 0)
                continue;
            var bounds = box.Bounds.Intersect(_viewport);
            if (box.ClipBounds is { } clip)
                bounds = bounds.Intersect(clip);
            if (bounds.Width > 0 && bounds.Height > 0)
                return true;
        }
        return false;
    }

    public void Arrange(float width, float height) => Arrange(width, height, null);

    public void Arrange(float width, float height, ITextMeasurer? textMeasurer) =>
        Arrange(width, height, textMeasurer, fillBackground: false);

    public void ArrangeBackground(float width, float height, ITextMeasurer? textMeasurer) =>
        Arrange(width, height, textMeasurer, fillBackground: true);

    // Keep the deferred closure off the normal, allocation-free Arrange path.
    private void DeferArrange(float width, float height, ITextMeasurer? textMeasurer, bool fillBackground) =>
        (_pendingCompositionChanges ??= []).Enqueue(() => Arrange(width, height, textMeasurer, fillBackground));

    private void Arrange(float width, float height, ITextMeasurer? textMeasurer, bool fillBackground)
    {
        if (SceneChangeInProgress)
        {
            DeferArrange(width, height, textMeasurer, fillBackground);
            return;
        }

        _arrangingLayout = true;
        try
        {
            ArrangeCore(width, height, textMeasurer, fillBackground);
        }
        catch
        {
            _pendingCompositionChanges?.Clear();
            _pendingScrollProgress?.Clear();
            throw;
        }
        finally
        {
            _arrangingLayout = false;
        }
        DrainSceneChanges();
    }

    private void ArrangeCore(float width, float height, ITextMeasurer? textMeasurer, bool fillBackground)
    {
        width = float.IsFinite(width) ? Math.Max(0, width) : 0;
        height = float.IsFinite(height) ? Math.Max(0, height) : 0;
        _viewport = new(0, 0, width, height);
        _lastTextIndex = -1;
        _regionSafe = null;
        InvalidateInputGeometry();
        LayoutVersion++;
        _boxes.Clear();
        _hasPlanes = false;
        _hasEnabledRules = false;
        _hasCursorTargets = false;
        _hasTooltipTargets = false;
        _visibility.Clear();
        _widthVisibility.Clear();
        _responsiveLayouts.Clear();
        _scrollGeometryGeneration++;
        _scrollViewports.Clear();
        _scrollbarPaintOrder.Clear();
        BeginBindings();
        // The client rectangle is the layout surface. Applications that want a gutter
        // declare Padding on their root. Explicitly sized roots retain their requested size.
        if (_roots.Count == 1 && (fillBackground || FillsClient(_roots[0])))
            ArrangeNode(_roots[0], _viewport, textMeasurer, _viewport, fillWidth: true, height);
        else
            ArrangeVertical(_roots, new(0, 0, width, 0), Gap, textMeasurer, _viewport);
        PreparePlanes();
        ArrangePopups(textMeasurer);
        OrderLayers();
        if (UpdateEnabledStates())
            ApplyEnabledChanges(refreshPointer: false);
        ApplyDropdownFocus();
        if (_pointerInScene || _customCapture is not null || _pressed is not null || _drop is not null)
            RefreshPointerAfterLayout();
        if (Focused is { } focused && !FocusNodeCore(focused))
            ClearFocus();
        if (IsPopupOpen && Focused is null)
            MoveFocusCore(reverse: false);
        ArrangeTooltip(textMeasurer);
        OrderLayers();
        EndBindings();
        PublishScrollRangeChanges();
    }

    private static bool FillsClient(RenderNode node) =>
        node.Layout.Width is null && node.Layout.Height is null &&
        !node.IsButton && node.TextBox is null && node.Control is null && !node.IsSemanticText &&
        node.Text.Length == 0;
    // Plane membership alone does not change a scroll's coordinate space:
    // a static Rotate(0) still uses the ordinary visible viewport. Keep local
    // scroll coordinates through any ancestor that can actually transform.
    private bool _localScrollCoordinates;

    private static bool NeedsLocalScrollCoordinates(RenderNode node) =>
        node.SharesChildDepth || node.Plane is { } plane &&
        (plane.X != 0 || plane.Y != 0 || plane.Depth != 0 || plane.FaceDistance != 0 ||
         plane.Cube || plane.HasBack || plane.Hover || plane.MotionX is not null ||
         plane.MotionY is not null || plane.Float is not null || node.Paint?.StateMotion?.ChangesProjection == true);

    private UiRect ArrangeNode(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer,
        UiRect? clip, bool fillWidth, float? rowHeight = null, float? alignmentHeight = null, float? containerWidth = null,
        Align? defaultVerticalAlignment = null, bool overlayChild = false)
    {
        if (_localScrollCoordinates || !NeedsLocalScrollCoordinates(node))
            return ArrangeNodeCore(node, slot, textMeasurer, clip, fillWidth, rowHeight, alignmentHeight,
                containerWidth, defaultVerticalAlignment, overlayChild);

        _localScrollCoordinates = true;
        try
        {
            return ArrangeNodeCore(node, slot, textMeasurer, clip, fillWidth, rowHeight, alignmentHeight,
                containerWidth, defaultVerticalAlignment, overlayChild);
        }
        finally { _localScrollCoordinates = false; }
    }

    private UiRect ArrangeNodeCore(RenderNode node, UiRect slot, ITextMeasurer? textMeasurer,
        UiRect? clip, bool fillWidth, float? rowHeight, float? alignmentHeight, float? containerWidth,
        Align? defaultVerticalAlignment, bool overlayChild)
    {
        if (!_measuring && (node.InPlaneGroup || node.Plane != null || node.SharesChildDepth))
        {
            _hasPlanes = node.InPlaneGroup = true;
            foreach (var child in node.Children) child.InPlaneGroup = true;
        }
        float parentWidth = containerWidth ?? slot.Width;
        var visibility = ResolveVisibility(node, parentWidth);
        if (visibility == ElementVisibility.Collapsed)
            return slot with { Width = 0, Height = 0 };

        // Measurement callers consume only the occupied height. In particular,
        // the extent of a nested fixed viewport cannot affect its parent's height.
        var layout = node.Layout;
        if (layout.Placement is { } placement)
        {
            if (!overlayChild)
                throw new InvalidOperationException("Place requires an Overlay parent.");
            layout = placement.Resolve(layout);
        }
        if (_measuring && rowHeight is null && alignmentHeight is null && layout.CircleDiameter is null && layout.Height is { } fixedSize)
        {
            float margins = Coordinate((double)layout.Margin.Top + layout.Margin.Bottom);
            float size = Coordinate(layout.ConstrainHeight(fixedSize));
            return slot with { Height = Coordinate((double)size + margins) };
        }

        // A parent paints before its children even though its auto height depends on them.
        int index = _boxes.Count;
        if (!_measuring)
            _boxes.Add(default);
        var originalSlot = slot;
        var margin = layout.Margin;
        float originalX = slot.X;
        float originalY = slot.Y;
        float horizontalMargin = Coordinate((double)margin.Left + margin.Right);
        float verticalMargin = Coordinate((double)margin.Top + margin.Bottom);
        slot = new UiRect(Position((double)slot.X + margin.Left), Position((double)slot.Y + margin.Top),
            Coordinate((double)slot.Width - horizontalMargin), slot.Height);
        var padding = layout.Padding;
        var typography = node.Style.Typography;
        bool fitText = node.Rich is not null || typography.Wrap || typography.Ellipsis;
        var text = fitText ? default : MeasureLabel(node, textMeasurer);
        var icon = node.Style.Icon;
        double iconWidth = icon is { } glyph ? (double)glyph.Size + (node.DisplayText.Length == 0 ? 0 : glyph.Gap) : 0;
        double indicatorWidth = ControlIndicatorWidth(node);
        double desiredWidth = node.IsButton && node.Children.Length == 0 && !fillWidth &&
            layout.HorizontalAlignment != Align.Stretch && layout.Width is null
            ? Math.Max(160, Coordinate(PreferredLabelWidth(node, fitText ? MeasureLabel(node, textMeasurer) : text, textMeasurer) +
                iconWidth + indicatorWidth + 24 + padding.Left + padding.Right))
            : slot.Width;
        if (layout.Width is null && layout.HorizontalAlignment is Align.Start or Align.Center or Align.End &&
            (layout.Placement is { Horizontal: true } || node.IsButton || node.TextBox is not null || node.Text.Length > 0))
            desiredWidth = Math.Max(0, PreferredWidth(node, textMeasurer) - horizontalMargin);
        float width = Math.Min(Coordinate(layout.ConstrainWidth(layout.Width ?? desiredWidth)), slot.Width);
        float unalignedX = slot.X;
        float unalignedY = slot.Y;
        // Stretch controls the size request, but a sole physical end edge still
        // determines the position when MaxWidth/MaxHeight caps that request.
        var horizontalOffset = layout.HorizontalAlignment == Align.Stretch &&
            layout.Placement is { Left: null, Right: not null } ? Align.End : layout.HorizontalAlignment;
        var verticalOffset = layout.VerticalAlignment == Align.Stretch &&
            layout.Placement is { Top: null, Bottom: not null } ? Align.End : layout.VerticalAlignment;
        slot = slot with { X = Position((double)slot.X + AlignmentOffset(slot.Width - width, horizontalOffset)) };

        float? fixedHeight = rowHeight is { } outerHeight
            ? Coordinate(Math.Min((double)outerHeight - verticalMargin, layout.ConstrainHeight((double)outerHeight - verticalMargin)))
            : layout.Height is { } explicitHeight ? Coordinate(layout.ConstrainHeight(explicitHeight)) : null;
        if (alignmentHeight is { } cellHeight && (layout.VerticalAlignment ?? defaultVerticalAlignment) is { } vertical)
        {
            float available = Coordinate((double)cellHeight - verticalMargin);
            double desired = fixedHeight ?? (vertical == Align.Stretch
                ? available : Math.Max(0, MeasureSlotHeight(node, originalSlot, textMeasurer, clip, fillWidth, parentWidth, overlayChild) - verticalMargin));
            fixedHeight = Math.Min(available, Coordinate(layout.ConstrainHeight(desired)));
            slot = slot with { Y = Position((double)slot.Y + AlignmentOffset(available - fixedHeight.Value, verticalOffset ?? defaultVerticalAlignment)) };
        }

        if (layout.CircleDiameter is { } diameter)
        {
            float side = Math.Min(width, Math.Min(diameter, fixedHeight ?? diameter));
            if (alignmentHeight is { } bound)
                side = Math.Min(side, Coordinate((double)bound - verticalMargin));
            // A narrow allocation shrinks both axes; keep the anchor after shrinking.
            width = side;
            fixedHeight = side;
            slot = slot with
            {
                X = Position((double)unalignedX + AlignmentOffset(slot.Width - side, horizontalOffset)),
                Y = alignmentHeight is { } cell
                    ? Position((double)unalignedY + AlignmentOffset(Coordinate((double)cell - verticalMargin) - side,
                        verticalOffset ?? defaultVerticalAlignment))
                    : slot.Y
            };
        }

        float innerX = Position((double)slot.X + padding.Left);
        float innerY = Position((double)slot.Y + padding.Top);
        float innerWidth = Coordinate((double)width - padding.Left - padding.Right);
        layout = ResolveResponsiveLayout(node, innerWidth);

        float? heightLimit = fixedHeight ?? layout.MaximumHeight;
        double bottomReserve = padding.Bottom;
        if (fitText)
        {
            float labelWidth = FittedLabelWidth(node, width, innerWidth, heightLimit, padding.Left, padding.Right);
            if (node.Control?.Kind == ControlKind.Slider && width > 24)
                bottomReserve = Math.Max(bottomReserve, 17);
            text = MeasureLabel(node, textMeasurer,
                Coordinate(labelWidth - iconWidth - (node.IsButton ? 24 : 0)),
                heightLimit is float maxHeight
                    ? Coordinate((double)maxHeight - padding.Top - bottomReserve)
                    : float.PositiveInfinity);
        }

        float minimumHeight = node.TextBox is { } editor ? editor.AcceptsReturn ? 104 : 64
            : node.IsButton ? 44 : node.Text.Length > 0 && (!node.IntrinsicText || node.Control is not null || layout.Height is not null) ? 32 : 0;
        double labelExtra = node.IsButton ? Math.Max(12, bottomReserve - padding.Bottom) : 0;
        float labelHeight = Math.Max(minimumHeight, Coordinate(text.Height + labelExtra));
        if (icon is { } labelIcon)
            labelHeight = Math.Max(labelHeight, labelIcon.Size);
        if (node.TextBox is not null && fixedHeight is null)
            labelHeight = Math.Max(labelHeight, Coordinate((double)layout.MinimumHeight - padding.Top - padding.Bottom));
        if (heightLimit is float limit)
        {
            float available = Coordinate((double)limit - padding.Top - padding.Bottom);
            labelHeight = node.TextBox is not null && fixedHeight is not null ? available : Math.Min(labelHeight, available);
        }

        float childY = Position((double)innerY + labelHeight);
        float childHeight = 0;
        if (node.Rich is { } rich)
        {
            if (!_measuring)
                ArrangeRichLinks(node, rich, innerX, innerY, innerWidth, labelHeight,
                    heightLimit is float h ? Coordinate((double)h - padding.Top - bottomReserve) : float.PositiveInfinity,
                    textMeasurer, clip);
        }
        else if (node.VirtualList is { } virtualList)
        {
            double available = heightLimit is float listHeight
                ? (double)listHeight - padding.Top - padding.Bottom - labelHeight
                : AvailableScrollHeight(childY, padding.Bottom, clip);
            var metrics = VirtualGridMetrics.Create(virtualList, innerWidth, layout.Gap);
            if (fixedHeight is null)
                available = Math.Min(available, metrics.Extent);
            childHeight = Coordinate(available);
            if (!_measuring)
                ArrangeVirtualRows(node, virtualList, metrics, new(innerX, childY, innerWidth, childHeight), textMeasurer, clip);
        }
        else if (node.ScrollPosition is { } scrollPosition)
        {
            double viewportLimit = heightLimit is { } scrollHeight
                ? (double)scrollHeight - padding.Top - padding.Bottom - labelHeight
                : AvailableScrollHeight(childY, padding.Bottom, clip);
            float viewportMinimum = fixedHeight is not null ? Coordinate(viewportLimit)
                : Coordinate((double)layout.MinimumHeight - padding.Top - padding.Bottom - labelHeight);
            childHeight = ArrangeScrollContent(node, layout, scrollPosition, new(innerX, childY, innerWidth, 0),
                Coordinate(viewportLimit), viewportMinimum, textMeasurer, clip, index);
        }
        else if (node.Children.Length > 0 || layout.Mode == LayoutMode.Grid && layout.Rows is not null)
        {
            var childArea = new UiRect(innerX, childY, innerWidth, 0);
            float? childHeightLimit = fixedHeight is { } fixedLimit
                ? Coordinate((double)fixedLimit - padding.Top - padding.Bottom - labelHeight) : null;
            var childClip = clip;
            UiRect? localChildClip = null;
            if (layout.Width is not null || width < slot.Width || heightLimit is not null || layout.Mode == LayoutMode.CenteredStrip)
            {
                float contentBottom = heightLimit is float maxHeight
                    ? Position((double)slot.Y + maxHeight - padding.Bottom)
                    : _viewport.Bottom;
                localChildClip = childArea with { Height = Math.Max(0, contentBottom - childY) };
                childClip = (clip ?? _viewport).Intersect(localChildClip.Value);
            }

            var children = layout.Mode == LayoutMode.Flow ? node.Front : UncollapsedChildren(node.Front, innerWidth);
            if (node.InPlaneGroup && !_measuring)
            {
                // A plane clips descendants in its own coordinates. Reuse the
                // same content limit as flat layout, including an auto MaxHeight.
                // The ancestor clips are applied separately in their own planes.
                var state = node.Geometry ??= new(node);
                state.ChildClip = localChildClip;
            }
            bool alignAgainstBack = !_measuring && fixedHeight is null && node.Plane is { HasBack: true } &&
                (layout.Mode == LayoutMode.Horizontal && NeedsVerticalAlignment(children) ||
                 layout.Mode == LayoutMode.Overlay && NeedsOverlayCellHeight(children));
            if (children.Length != 0 && (layout.Mode is LayoutMode.Horizontal or LayoutMode.Overlay) &&
                fixedHeight is null && (layout.MinimumHeight > 0 || layout.MaximumHeight is not null || alignAgainstBack))
            {
                // Auto height can be clamped after measuring its children. Align
                // against that final content extent, not the provisional natural height.
                double reserved = (double)padding.Top + labelHeight + padding.Bottom;
                float minimum = Coordinate(layout.MinimumHeight - reserved);
                float? maximum = layout.MaximumHeight is { } max ? Coordinate(max - reserved) : null;
                // A card has one stable intrinsic height across both faces. Measure
                // the back before placing height-dependent front content; ordinary
                // stacks and explicit-height cards keep their existing path.
                if (alignAgainstBack)
                    minimum = Math.Clamp(MeasureSlotHeight(node.Children[^1], childArea, textMeasurer,
                        childClip, fillWidth: true), minimum, maximum ?? float.MaxValue);
                childHeight = layout.Mode == LayoutMode.Overlay
                    ? ArrangeOverlay(children, childArea, textMeasurer, childClip, null, minimum, maximum)
                    : ArrangeHorizontal(children, childArea, layout.Gap, textMeasurer, childClip, null, layout.Distribution, minimum, maximum);
            }
            else
                childHeight = ArrangeChildren(node, children, childArea, layout, textMeasurer, childClip, childHeightLimit);
            if (node.Plane is { HasBack: true })
                childHeight = Math.Max(childHeight, ArrangeNode(node.Children[^1], childArea, textMeasurer,
                    childClip, true, childHeightLimit).Height);
        }

        float height = fixedHeight ?? Coordinate(layout.ConstrainHeight((double)padding.Top + labelHeight + childHeight + padding.Bottom));
        var bounds = new UiRect(slot.X, slot.Y, width, height);
        var occupied = new UiRect(originalX, originalY, Coordinate((double)width + horizontalMargin),
            Coordinate((double)height + verticalMargin));
        if (_measuring)
            return occupied;

        _boxes[index] = new LayoutBox(node, bounds, labelHeight)
        {
            ContentBounds = new UiRect(innerX, innerY, innerWidth, labelHeight),
            ClipBounds = clip,
            LayerOpacity = layout.Opacity,
            PopupRoot = _arrangingPopup,
            IsPassiveTopLayer = _arrangingPopup is not null && _arrangingPopup == _tooltipContent,
            LastDescendantIndex = _boxes.Count - 1
        };
        _hasTooltipTargets |= node.TooltipText is not null;
        _hasEnabledRules |= !layout.IsEnabled || layout.ResolveEnabled is not null;
        _hasCursorTargets |= node.Cursor is not null;
        bool hidden = visibility == ElementVisibility.Hidden;
        if (node.IsCard || hidden || layout.Opacity != 1)
        {
            for (int i = index; i < _boxes.Count; i++)
            {
                var box = _boxes[i];
                _boxes[i] = box with
                {
                    GpuCard = node.IsCard && !node.InPlaneGroup ? node : box.GpuCard,
                    IsHidden = hidden || box.IsHidden,
                    EffectiveOpacity = box.EffectiveOpacity * layout.Opacity
                };
            }
        }
        return occupied;
    }

    private float ArrangeChildren(RenderNode owner, RenderNode[] children, UiRect area, ElementLayout layout, ITextMeasurer? textMeasurer,
        UiRect? clip, float? childHeightLimit = null) =>
        children.Length == 0 && (layout.Mode != LayoutMode.Grid || layout.Rows is null) ? 0 : layout.Mode switch
        {
            LayoutMode.Horizontal => ArrangeHorizontal(children, area, layout.Gap, textMeasurer, clip, childHeightLimit, layout.Distribution),
            LayoutMode.Flow => ArrangeFlow(children, area, layout.Gap, textMeasurer, clip),
            LayoutMode.CenteredStrip => ArrangeCenteredStrip(owner, children, area, layout, textMeasurer, clip, childHeightLimit),
            LayoutMode.Grid => ArrangeGrid(children, area, layout, textMeasurer, clip, childHeightLimit),
            LayoutMode.Overlay => ArrangeOverlay(children, area, textMeasurer, clip, childHeightLimit),
            _ => ArrangeVertical(children, area, layout.Gap, textMeasurer, clip, childHeightLimit, justify: layout.Distribution)
        };

    private ElementVisibility ResolveVisibility(RenderNode node, float? containerWidth = null)
    {
        if (node.Bindings is { } bindings && !ReadBindings(node, bindings)) return ElementVisibility.Collapsed;
        var visibility = ResolveBaseVisibility(node);
        return visibility != ElementVisibility.Collapsed && !IsVisibleAtWidth(node, containerWidth)
            ? ElementVisibility.Collapsed : visibility;
    }

    private ElementVisibility ResolveBaseVisibility(RenderNode node)
    {
        if (node.TabPanelOwner?.Control is { } tab && tab.Value != 1)
            return ElementVisibility.Collapsed;
        if (node.Layout.ResolveVisibility is not { } resolve)
            return node.Layout.Visibility;
        if (!_visibility.TryGetValue(node, out var visibility))
        {
            visibility = resolve();
            if (!Enum.IsDefined(visibility))
                throw new ArgumentOutOfRangeException(nameof(visibility), visibility, "Visibility must be a defined ElementVisibility.");
            _visibility.Add(node, visibility);
        }
        return visibility;
    }

    private readonly ConditionalWeakTable<RenderNode[], RenderNode[]> _filteredChildren = new();

    private RenderNode[] UncollapsedChildren(RenderNode[] nodes, float? containerWidth = null)
    {
        int count = 0;
        foreach (var node in nodes)
            if (ResolveVisibility(node, containerWidth) != ElementVisibility.Collapsed)
                count++;
        if (count == nodes.Length)
            return nodes;
        if (count == 0)
            return [];
        // Re-evaluate visibility each pass. Share only a matching ordered snapshot,
        // even when a different child collapses without changing the count.
        _filteredChildren.TryGetValue(nodes, out var previous);
        var result = previous?.Length == count ? previous : new RenderNode[count];
        int index = 0;
        foreach (var node in nodes)
        {
            if (ResolveVisibility(node, containerWidth) == ElementVisibility.Collapsed)
                continue;
            if (result == previous && result[index] != node)
            {
                result = new RenderNode[count];
                previous.AsSpan(0, index).CopyTo(result);
            }
            if (result != previous)
                result[index] = node;
            index++;
        }
        if (result != previous)
            _filteredChildren.AddOrUpdate(nodes, result);
        return result;
    }

    private float ArrangeVertical(IReadOnlyList<RenderNode> nodes, UiRect area, float gap,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight = null, ScrollRow[]? scrollRows = null, Justify? justify = null)
    {
        bool distribute = availableHeight is not null && (justify is not null || HasVerticalGrowth(nodes, area.Width));
        double lead = 0, addedGap = 0;
        SpaceAllocation[]? rented = null;
        Span<SpaceAllocation> heights = !distribute ? [] : nodes.Count <= 64
            ? stackalloc SpaceAllocation[nodes.Count] : (rented = ArrayPool<SpaceAllocation>.Shared.Rent(nodes.Count)).AsSpan(0, nodes.Count);
        try
        {
            if (availableHeight is { } limit && !heights.IsEmpty)
            {
                // Measure content first. Only the space left after occupied heights and gaps is flexible.
                heights.Clear();
                double used = 0;
                bool first = true;
                int visible = 0;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var node = nodes[i];
                    if (ResolveVisibility(node, area.Width) == ElementVisibility.Collapsed)
                        continue;
                    if (!first) used += gap;
                    first = false;
                    visible++;
                    float? circleLimit = node.Layout.CircleDiameter is not null
                        ? Coordinate((double)limit - used) : null;
                    float occupied = MeasureSlotHeight(node, area with { Y = Position(area.Y + used) },
                        textMeasurer, clip, fillWidth: false, rowHeight: circleLimit);
                    used += occupied;
                    var layout = node.Layout;
                    if (justify is not null)
                        heights[i] = new(occupied, occupied, 0);
                    if (layout.Height is null && layout.StackWeight > 0)
                    {
                        double margin = (double)layout.Margin.Top + layout.Margin.Bottom;
                        heights[i] = new(occupied, (layout.MaximumHeight ?? float.MaxValue) + margin, layout.StackWeight);
                    }
                }
                DistributeAvailableSpace(heights, limit - used);
                if (justify is { } alignment)
                {
                    double total = visible > 0 ? (double)gap * (visible - 1) : 0;
                    foreach (ref readonly var height in heights) total += height.Size;
                    (lead, addedGap) = JustifySpace(alignment, Math.Max(0, limit - total), visible);
                }
            }

            float bottom = Position((double)area.Y + lead);
            bool hasPrevious = false;
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (ResolveVisibility(node, area.Width) == ElementVisibility.Collapsed)
                    continue;
                float y = hasPrevious ? Position((double)bottom + gap + addedGap) : bottom;
                hasPrevious = true;
                if (scrollRows is not null && scrollRows[i].Text == node.Text)
                {
                    ref readonly var cached = ref scrollRows[i];
                    if (!_measuring)
                        AppendScrollRow(node, cached, y, clip);
                    bottom = Math.Min(float.MaxValue, y + cached.OccupiedHeight);
                    continue;
                }
                float? height = !heights.IsEmpty && heights[i].Weight > 0 ? Coordinate(heights[i].Size) : null;
                // A Circle is a square leaf and promises to shrink to its bounded slot.
                // Preserve existing vertical overflow semantics for all other elements;
                // unbounded scroll content retains the Circle's full intrinsic diameter.
                float? circleLimit = node.Layout.CircleDiameter is not null && availableHeight is { } bound
                    ? Coordinate((double)area.Y + bound - y) : null;
                var occupied = ArrangeNode(node, area with { Y = y }, textMeasurer, clip, fillWidth: false, height ?? circleLimit);
                bottom = occupied.Bottom;
                if (scrollRows is not null && !_measuring && CanRetainScrollRow(node))
                {
                    var box = _boxes[^1];
                    scrollRows[i] = new(node.Text, box.Bounds, box.ContentBounds, occupied.Height,
                        node.Layout.Margin.Top, node.Layout.Padding.Top);
                }
            }

            return bottom - area.Y;
        }
        finally
        {
            if (rented is not null) ArrayPool<SpaceAllocation>.Shared.Return(rented);
        }
    }

    private bool HasVerticalGrowth(IReadOnlyList<RenderNode> nodes, float containerWidth)
    {
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i].Layout.StackWeight > 0 && nodes[i].Layout.Height is null &&
                ResolveVisibility(nodes[i], containerWidth) != ElementVisibility.Collapsed)
                return true;
        return false;
    }

    private float ArrangeHorizontal(RenderNode[] nodes, UiRect area, float gap,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight, Justify? justify = null,
        float minimumHeight = 0, float? maximumHeight = null)
    {
        double remaining = Math.Max(0, area.Width - (double)gap * (nodes.Length - 1));
        bool weighted = Array.Exists(nodes, static node => node.Layout.StackWeight > 0 && node.Layout.Width is null);
        SpaceAllocation[]? rented = null;
        Span<SpaceAllocation> widths = nodes.Length <= 64 ? stackalloc SpaceAllocation[nodes.Length] :
            (rented = ArrayPool<SpaceAllocation>.Shared.Rent(nodes.Length)).AsSpan(0, nodes.Length);
        try
        {
            double reserved = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                var layout = node.Layout;
                double margin = HorizontalMargin(node);
                if (layout.Width is not null || ((weighted || justify is not null) && layout.StackWeight == 0))
                {
                    double size = layout.Width is { } explicitWidth ? layout.ConstrainWidth(explicitWidth) + margin
                        : PreferredWidth(node, textMeasurer);
                    widths[i] = new(size, size);
                }
                else
                    widths[i] = new(justify is not null ? PreferredWidth(node, textMeasurer) : layout.MinimumWidth + margin,
                        (layout.MaximumWidth ?? float.MaxValue) + margin, weighted ? layout.StackWeight : 1);
                reserved += widths[i].Size;
            }
            DistributeAvailableSpace(widths, remaining - reserved);
            foreach (ref var cell in widths)
            {
                cell.Size = Math.Min(remaining, cell.Size);
                remaining -= cell.Size;
            }

            var (lead, extraGap) = justify is { } alignment ? JustifySpace(alignment, remaining, nodes.Length) : (0d, 0d);
            return ArrangeHorizontalRow(nodes, widths, area, gap, textMeasurer, clip, availableHeight, lead, extraGap,
                minimumHeight, maximumHeight);
        }
        finally
        {
            if (rented is not null) ArrayPool<SpaceAllocation>.Shared.Return(rented);
        }
    }

    private float ArrangeFlow(RenderNode[] nodes, UiRect area, float gap, ITextMeasurer? textMeasurer, UiRect? clip)
    {
        SpaceAllocation[]? rented = null;
        Span<SpaceAllocation> widths = nodes.Length <= 64 ? stackalloc SpaceAllocation[nodes.Length]
            : (rented = ArrayPool<SpaceAllocation>.Shared.Rent(nodes.Length)).AsSpan(0, nodes.Length);
        try
        {
            int rowStart = 0;
            bool hasChild = false;
            double usedWidth = 0;
            double height = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                if (ResolveVisibility(node, area.Width) == ElementVisibility.Collapsed)
                {
                    widths[i] = default;
                    continue;
                }

                var layout = node.Layout;
                double preferred = Math.Min(area.Width, PreferredWidth(node, textMeasurer));
                if (hasChild && usedWidth + gap + preferred > area.Width)
                {
                    height += ArrangeFlowRow(nodes.AsSpan(rowStart, i - rowStart), widths[rowStart..i], area,
                        gap, usedWidth, height, textMeasurer, clip) + (double)gap;
                    rowStart = i;
                    usedWidth = 0;
                    hasChild = false;
                }

                float weight = layout.Width is null ? layout.FlowWeight : 0;
                double maximum = weight > 0 ? (layout.MaximumWidth ?? float.MaxValue) + HorizontalMargin(node) : preferred;
                widths[i] = new(preferred, maximum, weight > 0 ? weight : 1);
                usedWidth += (hasChild ? gap : 0) + preferred;
                hasChild = true;
            }

            if (hasChild)
                height += ArrangeFlowRow(nodes.AsSpan(rowStart), widths[rowStart..], area, gap, usedWidth, height, textMeasurer, clip);
            return Coordinate(height);
        }
        finally
        {
            if (rented is not null)
                ArrayPool<SpaceAllocation>.Shared.Return(rented);
        }
    }

    private float ArrangeFlowRow(ReadOnlySpan<RenderNode> nodes, Span<SpaceAllocation> widths, UiRect area, float gap,
        double usedWidth, double height, ITextMeasurer? textMeasurer, UiRect? clip)
    {
        DistributeAvailableSpace(widths, area.Width - usedWidth);
        return ArrangeHorizontalRow(nodes, widths, area with { Y = Position(area.Y + height) }, gap, textMeasurer, clip, null);
    }

    private float ArrangeHorizontalRow(ReadOnlySpan<RenderNode> nodes, ReadOnlySpan<SpaceAllocation> widths, UiRect area,
        float gap, ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight, double lead = 0, double extraGap = 0,
        float minimumHeight = 0, float? maximumHeight = null)
    {
        float? rowHeight = null;
        bool circles = false;
        foreach (var child in nodes) circles |= child.Layout.CircleDiameter.HasValue;
        if (NeedsVerticalAlignment(nodes) || (circles && availableHeight is not null))
        {
            if (availableHeight is { } limit)
                rowHeight = limit;
            else
            {
                float measuredHeight = 0;
                for (int i = 0; i < nodes.Length; i++)
                    if (widths[i].Weight > 0)
                        measuredHeight = Math.Max(measuredHeight, MeasureSlotHeight(nodes[i],
                            area with { Width = (float)widths[i].Size }, textMeasurer, clip, fillWidth: true, area.Width));
                rowHeight = Math.Clamp(measuredHeight, minimumHeight, maximumHeight ?? float.MaxValue);
            }
        }

        double x = area.X + lead;
        float height = 0;
        for (int i = 0; i < nodes.Length; i++)
        {
            if (widths[i].Weight == 0)
                continue;
            double slotWidth = widths[i].Size;
            var bounds = ArrangeNode(nodes[i], new(Position(x), area.Y, (float)slotWidth, 0),
                textMeasurer, clip, fillWidth: true, alignmentHeight: rowHeight, containerWidth: area.Width);
            height = Math.Max(height, bounds.Height);
            x += slotWidth + gap + extraGap;
        }

        return height;
    }

    private float ArrangeCenteredStrip(RenderNode owner, RenderNode[] nodes, UiRect area, ElementLayout layout,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight)
    {
        int middle = nodes.Length / 2;
        BindingSample? sample = owner.Bindings is { Carousel: true } ? _samples![owner] : null;
        int selected = Math.Clamp(sample?.Index ?? layout.Strip.Selection(), 0, nodes.Length - 1);
        int first = (selected - middle + nodes.Length) % nodes.Length;
        float width = Math.Min(area.Width, Math.Max(area.Width * layout.Strip.ItemWidthRatio, layout.Strip.MinimumItemWidth));
        double centerX = area.X + (area.Width - width) / 2d;
        double offset = sample?.Offset ?? layout.Strip.Offset?.Invoke() ?? 0;
        if (double.IsFinite(offset))
            centerX += Math.Clamp(offset, -area.Width, area.Width);
        double stride = (double)width + layout.Gap;
        float? rowHeight = null;
        if (NeedsVerticalAlignment(nodes))
        {
            if (availableHeight is { } limit)
                rowHeight = limit;
            else
            {
                float measured = 0;
                for (int i = 0; i < nodes.Length; i++)
                    measured = Math.Max(measured, MeasureSlotHeight(nodes[(first + i) % nodes.Length],
                        new(Position(centerX + (i - middle) * stride), area.Y, width, 0),
                        textMeasurer, clip, fillWidth: true, area.Width));
                rowHeight = measured;
            }
        }

        float height = 0;
        for (int i = 0; i < nodes.Length; i++)
        {
            float x = Position(centerX + (i - middle) * stride);
            var bounds = ArrangeNode(nodes[(first + i) % nodes.Length], new(x, area.Y, width, 0),
                textMeasurer, clip, fillWidth: true, alignmentHeight: rowHeight, containerWidth: area.Width);
            height = Math.Max(height, bounds.Height);
        }

        return height;
    }

    private float ArrangeGrid(RenderNode[] nodes, UiRect area, ElementLayout layout,
        ITextMeasurer? textMeasurer, UiRect? clip, float? availableHeight)
    {
        float gap = layout.Gap;
        int columns = layout.Columns is { } tracks ? tracks.Length
            : AdaptiveGridGeometry.Columns(area.Width, layout.MinColumnWidth, gap, nodes.Length);
        if (UsesGridCells(layout, nodes))
            return ArrangeGridCells(nodes, area, layout, columns, textMeasurer, clip, availableHeight);
        if (layout.Columns is not null && columns > 1)
            gap = Math.Min(gap, area.Width / (columns - 1));
        float columnWidth = Coordinate((area.Width - (columns - 1d) * gap) / columns);
        Span<double> widths = layout.Columns is null ? [] : columns <= 32 ? stackalloc double[columns] : new double[columns];
        if (layout.Columns is { } template)
            MeasureTracks(nodes, template, widths, area.Width, gap, textMeasurer);
        float y = area.Y;
        float rowHeight = 0;
        for (int start = 0; start < nodes.Length;)
        {
            int count = Math.Min(columns, nodes.Length - start);
            if (start != 0)
                y = Position((double)y + rowHeight + gap);

            var row = nodes.AsSpan(start, count);
            float? cellHeight = null;
            if (NeedsVerticalAlignment(row))
            {
                if (count == nodes.Length && availableHeight is { } limit)
                    cellHeight = limit;
                else
                {
                    float measured = 0;
                    double measureX = area.X;
                    for (int column = 0; column < count; column++)
                    {
                        float width = widths.IsEmpty ? columnWidth : Coordinate(widths[column]);
                        measured = Math.Max(measured, MeasureSlotHeight(row[column], new(Position(measureX), y, width, 0),
                            textMeasurer, clip, fillWidth: true, area.Width));
                        measureX += (double)width + gap;
                    }
                    cellHeight = measured;
                }
            }

            rowHeight = 0;
            double x = area.X;
            for (int column = 0; column < count; column++)
            {
                float width = widths.IsEmpty ? columnWidth : Coordinate(widths[column]);
                var bounds = ArrangeNode(row[column], new(Position(x), y, width, 0), textMeasurer, clip,
                    fillWidth: true, alignmentHeight: cellHeight, containerWidth: area.Width);
                rowHeight = Math.Max(rowHeight, bounds.Height);
                x += (double)width + gap;
            }
            start += count;
        }

        return Coordinate((double)y - area.Y + rowHeight);
    }

    private void MeasureTracks(RenderNode[] nodes, GridTrack[] tracks, Span<double> widths, float width, float gap,
        ITextMeasurer? textMeasurer)
    {
        double remaining = Math.Max(0, width - (widths.Length - 1d) * gap);
        double autoWidth = 0;
        double starWeight = 0;
        for (int column = 0; column < widths.Length; column++)
        {
            var track = tracks[column];
            if (track.Kind == GridTrackKind.Fixed)
            {
                widths[column] = Math.Min(remaining, track.Value);
                remaining -= widths[column];
            }
            else if (track.Kind == GridTrackKind.Auto)
            {
                double preferred = 0;
                for (int index = column; index < nodes.Length; index += widths.Length)
                    preferred = Math.Max(preferred, PreferredWidth(nodes[index], textMeasurer));
                widths[column] = preferred;
                autoWidth += preferred;
            }
            else
            {
                starWeight += track.Value;
            }
        }

        double autoScale = autoWidth > remaining ? remaining / autoWidth : 1;
        remaining -= Math.Min(autoWidth, remaining);
        for (int column = 0; column < widths.Length; column++)
        {
            if (tracks[column].Kind == GridTrackKind.Auto)
                widths[column] *= autoScale;
            else if (tracks[column].Kind == GridTrackKind.Star)
                widths[column] = remaining * (tracks[column].Value / starWeight);
        }
    }

    private double PreferredWidth(RenderNode node, ITextMeasurer? textMeasurer)
    {
        // Nested container rules depend on their final allocation, which intrinsic measurement is determining.
        var layout = node.Layout;
        if (layout.Placement is { } placement) layout = placement.Resolve(layout);
        double margin = (double)layout.Margin.Left + layout.Margin.Right;
        if (layout.Width is { } width)
            return layout.ConstrainWidth(width) + margin;

        double label = PreferredLabelWidth(node, MeasureLabel(node, textMeasurer, intrinsic: true), textMeasurer);
        if (node.Style.Icon is { } icon)
            label += icon.Size + (node.DisplayText.Length == 0 ? 0 : icon.Gap);
        label += ControlIndicatorWidth(node);
        double padding = (double)layout.Padding.Left + layout.Padding.Right;
        if (node.IsButton)
            label = Math.Max(160, label + 24 + padding) - padding;
        if (node.TextBox is { } editor)
            label = Math.Max(160, MeasureTextWidth(editor.Label, node.Style.Typography, textMeasurer));

        // Front and back occupy the same plane. Measure the independent
        // reverse face as an overlay, never as another stack row/column.
        double backWidth = node.Plane is { HasBack: true } &&
            ResolveVisibility(node.Children[^1]) != ElementVisibility.Collapsed
            ? PreferredWidth(node.Children[^1], textMeasurer) : 0;
        if (layout.Mode == LayoutMode.Grid && layout.Columns is { } tracks)
        {
            var gridChildren = UncollapsedChildren(node.Front);
            double contentWidth = UsesGridCells(layout, gridChildren)
                ? PreferredGridCellWidth(gridChildren, tracks, layout.Gap, textMeasurer)
                : PreferredGridWidth(gridChildren, tracks, layout.Gap, textMeasurer);
            return margin + layout.ConstrainWidth(padding + Math.Max(label, Math.Max(contentWidth, backWidth)));
        }

        double children = 0;
        int count = 0;
        foreach (var child in node.Front)
        {
            if (ResolveVisibility(child) == ElementVisibility.Collapsed)
                continue;
            double preferred = PreferredWidth(child, textMeasurer);
            children = layout.Mode == LayoutMode.Horizontal
                ? children + (count == 0 ? 0 : layout.Gap) + preferred
                : Math.Max(children, preferred);
            count++;
        }

        return margin + layout.ConstrainWidth(padding + Math.Max(label, Math.Max(children, backWidth)));
    }

    private double PreferredGridWidth(RenderNode[] nodes, GridTrack[] tracks, float gap, ITextMeasurer? textMeasurer)
    {
        int columns = tracks.Length;
        double width = Math.Max(0, columns - 1d) * gap;
        double starWeight = 0;
        double starUnit = 0;
        for (int column = 0; column < columns; column++)
        {
            var track = tracks[column];
            if (track.Kind == GridTrackKind.Fixed)
            {
                width += track.Value;
                continue;
            }

            double preferred = 0;
            for (int index = column; index < nodes.Length; index += columns)
                preferred = Math.Max(preferred, PreferredWidth(nodes[index], textMeasurer));
            if (track.Kind == GridTrackKind.Auto)
                width += preferred;
            else
            {
                starWeight += track.Value;
                starUnit = Math.Max(starUnit, preferred / track.Value);
            }
        }
        return width + starUnit * starWeight;
    }

    private static double HorizontalMargin(RenderNode node)
    {
        var layout = node.Layout;
        if (layout.Placement is { } placement) layout = placement.Resolve(layout);
        return (double)layout.Margin.Left + layout.Margin.Right;
    }

    private bool NeedsOverlayCellHeight(RenderNode[] nodes) => NeedsVerticalAlignment(nodes) ||
        Array.Exists(nodes, static n => n.Layout.Placement is { Vertical: true } || n.Layout.CircleDiameter.HasValue);

    private float ArrangeOverlay(RenderNode[] nodes, UiRect area, ITextMeasurer? textMeasurer, UiRect? clip,
        float? availableHeight, float minimumHeight = 0, float? maximumHeight = null)
    {
        float? cellHeight = null;
        if (NeedsOverlayCellHeight(nodes))
        {
            if (availableHeight is { } limit)
                cellHeight = limit;
            else
            {
                float measured = 0;
                foreach (var node in nodes)
                    measured = Math.Max(measured, MeasureSlotHeight(node, area, textMeasurer, clip, fillWidth: false, overlayChild: true));
                cellHeight = Math.Clamp(measured, minimumHeight, maximumHeight ?? float.MaxValue);
            }
        }

        float height = 0;
        foreach (var node in nodes)
            height = Math.Max(height, ArrangeNode(node, area, textMeasurer, clip, fillWidth: false, alignmentHeight: cellHeight, overlayChild: true).Height);

        return height;
    }

    private static float Coordinate(double value) => (float)Math.Clamp(value, 0, float.MaxValue);
    private static float Position(double value) => (float)Math.Clamp(value, -float.MaxValue, float.MaxValue);

    // An Auto track can request the same natural label size for width, height and
    // placement. Only keep unconstrained metrics for nodes that need sizing.
    private ConditionalWeakTable<RenderNode, NaturalLabel>? _naturalLabels;
    private sealed class NaturalLabel
    {
        internal string? Text;
        internal ITextMeasurer? Measurer;
        internal long Version;
        internal TextMeasurement Size;
    }

    private TextMeasurement MeasureLabel(RenderNode node, ITextMeasurer? textMeasurer,
        float maxWidth = float.PositiveInfinity, float maxHeight = float.PositiveInfinity, bool intrinsic = false)
    {
        if (node.Rich is { } rich && textMeasurer is IRichTextMeasurer inline)
            return rich.Measure(inline, node.Style.Typography, node.Style.TextAlignment, maxWidth, maxHeight).Measurement;
        string text = node.DisplayText;
        if (text.Length == 0)
            return default;

        var style = node.Style.Typography;
        if (textMeasurer is not null)
        {
            if (float.IsFinite(maxWidth))
                return textMeasurer.MeasureText(text, style, maxWidth, maxHeight);
            if (!node.IsVirtualTextRow && textMeasurer.MeasurementVersion is long version)
            {
                NaturalLabel? label = null;
                if (_measuring || intrinsic)
                    label = (_naturalLabels ??= new()).GetValue(node, static _ => new());
                else
                    _naturalLabels?.TryGetValue(node, out label);
                if (label is not null)
                {
                    if (label.Text == text && label.Version == version && ReferenceEquals(label.Measurer, textMeasurer))
                        return label.Size;
                    label.Size = textMeasurer.MeasureText(text, style);
                    label.Text = text;
                    label.Version = version;
                    label.Measurer = textMeasurer;
                    return label.Size;
                }
            }
            return textMeasurer.MeasureText(text, style);
        }

        double lineCount = 0;
        int widest = 0;
        double advance = style.Size * .55;
        double columns = Math.Max(1, Math.Floor(maxWidth / advance));
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            lineCount += style.Wrap ? Math.Max(1, Math.Ceiling(line.Length / columns)) : 1;
            widest = Math.Max(widest, line.Length);
        }

        return new(Math.Min(maxWidth, Coordinate(widest * advance)),
            Math.Min(maxHeight, Coordinate(lineCount * (style.LineHeight ?? style.Size * 1.2f))));
    }

    private static double ControlIndicatorWidth(RenderNode node) =>
        node.Control?.Kind is ControlKind.Checkbox or ControlKind.Radio or ControlKind.Dropdown ? ChoiceIndicatorSpace : 0;

    private static float FittedLabelWidth(RenderNode node, float width, float innerWidth, float? height,
        float leftPadding, float rightPadding)
    {
        switch (node.Control?.Kind)
        {
            case ControlKind.Checkbox:
            case ControlKind.Radio:
                float size = Math.Min(18, Math.Min(width, height ?? 44) - 6);
                return size <= 0 ? innerWidth :
                    innerWidth - Math.Max(0, Math.Min(12, (width - size) / 2) + size + 4 - leftPadding);
            case ControlKind.Dropdown when width > 28 && (height ?? 44) > 14:
                return innerWidth - Math.Max(0, 26 - rightPadding);
            case ControlKind.Toggle when node.Control is { } toggle:
                float track = Math.Min(toggle.ToggleAppearance.Width ?? toggle.ToggleMetrics.Width, width - 16);
                return track > 0 ? innerWidth - Math.Max(0, track + 15 - rightPadding) : innerWidth;
            default:
                return innerWidth;
        }
    }

    private static double PreferredLabelWidth(RenderNode node, TextMeasurement label, ITextMeasurer? textMeasurer)
    {
        double width = label.Width;
        if (node.Control?.DropdownItems is { } items)
            foreach (var item in items)
                width = Math.Max(width, MeasureTextWidth(item, node.Style.Typography, textMeasurer));
        return width;
    }

    private static double MeasureTextWidth(string text, TextStyle style, ITextMeasurer? measurer) =>
        measurer?.MeasureText(text, style).Width ?? text.Length * (double)style.Size * .55;
}
