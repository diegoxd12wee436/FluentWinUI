namespace FluentWinUI.Core;

internal readonly record struct EdgePlacement(float? Left, float? Top, float? Right, float? Bottom)
{
    internal bool Horizontal => Left.HasValue || Right.HasValue;
    internal bool Vertical => Top.HasValue || Bottom.HasValue;

    internal ElementLayout Resolve(ElementLayout layout)
    {
        var margin = layout.Margin;
        return layout with
        {
            Margin = new(Horizontal ? Left ?? 0 : margin.Left, Vertical ? Top ?? 0 : margin.Top,
                Horizontal ? Right ?? 0 : margin.Right, Vertical ? Bottom ?? 0 : margin.Bottom),
            HorizontalAlignment = Horizontal ? ResolveAxis(Left, Right, layout.HorizontalAlignment) : layout.HorizontalAlignment,
            VerticalAlignment = Vertical ? ResolveAxis(Top, Bottom, layout.VerticalAlignment) : layout.VerticalAlignment
        };
    }

    private static Align ResolveAxis(float? start, float? end, Align? alignment) =>
        alignment == Align.Stretch || start.HasValue && end.HasValue ? Align.Stretch :
        start.HasValue ? Align.Start : Align.End;

    internal void Validate(ElementLayout layout)
    {
        ValidateAxis(Left, Right, layout.Width, layout.Margin.Left, layout.Margin.Right,
            layout.HorizontalAlignment, "width");
        ValidateAxis(Top, Bottom, layout.Height, layout.Margin.Top, layout.Margin.Bottom,
            layout.VerticalAlignment, "height");
    }

    private static void ValidateAxis(float? start, float? end, float? size, float marginStart, float marginEnd,
        Align? alignment, string axis)
    {
        if (!start.HasValue && !end.HasValue) return;
        if (marginStart != 0 || marginEnd != 0)
            throw new InvalidOperationException($"Place already supplies {axis} offsets; remove Margin on that axis.");
        if (start.HasValue && end.HasValue && size.HasValue)
            throw new InvalidOperationException($"Place cannot set both edges with a fixed {axis}. Remove the fixed size or an edge.");
        if (size.HasValue && alignment == Align.Stretch)
            throw new InvalidOperationException($"Place cannot stretch a fixed {axis}.");
        var expected = ResolveAxis(start, end, alignment);
        if (alignment is { } explicitAlignment && explicitAlignment != expected)
            throw new InvalidOperationException($"Place conflicts with the explicit {axis} alignment.");
    }
}

public partial class FluentElement
{
    /// <summary>Distributes spare space along a stack after natural child sizes, Grow and minimum Gap.</summary>
    /// <remarks>Hidden children reserve space, collapsed children do not. In an unbounded stack, no spare space is distributed.</remarks>
    public FluentElement Distribute(Justify distribute)
    {
        if (!Enum.IsDefined(distribute))
            throw new ArgumentOutOfRangeException(nameof(distribute));
        _layout = _layout with { Distribution = distribute };
        return this;
    }

    /// <summary>Places this child inside an Overlay using physical edge offsets in DIPs.</summary>
    /// <remarks>One edge anchors the natural or fixed size; opposite edges stretch an unfixed axis.
    /// Do not combine an anchored axis with contradictory Margin, alignment or fixed size.</remarks>
    public FluentElement Place(double? left = null, double? top = null, double? right = null, double? bottom = null)
    {
        if (left is null && top is null && right is null && bottom is null)
            throw new ArgumentException("Specify at least one edge.");
        var placement = new EdgePlacement(Edge(left, nameof(left)), Edge(top, nameof(top)),
            Edge(right, nameof(right)), Edge(bottom, nameof(bottom)));
        placement.Validate(_layout);
        _layout = _layout with { Placement = placement };
        return this;

        static float? Edge(double? value, string name) =>
            value is { } offset ? FluentNumber.NonNegative(offset, name) : null;
    }

    /// <summary>Creates a round, square-aspect leaf shape with optional fill and circular pointer hit.</summary>
    /// <remarks>In a narrower allocation the diameter shrinks on both axes; use Overlay for children.</remarks>
    public static FluentElement Circle(double diameter, string? color = null, string? id = null) => CreateCircle(diameter, color, id);

    /// <summary>Creates a round leaf shape with a theme-resolved fill.</summary>
    public static FluentElement Circle(double diameter, ThemeColor color, string? id = null) => CreateCircle(diameter, color, id);

    internal static FluentElement CreateCircle(double diameter, string? color = null, string? id = null)
    {
        var circle = MakeCircle(diameter, id);
        if (color is not null) circle.Bg(color);
        return circle;
    }

    internal static FluentElement CreateCircle(double diameter, ThemeColor color, string? id = null) =>
        MakeCircle(diameter, id).Bg(color);

    private static FluentElement MakeCircle(double diameter, string? id)
    {
        float side = FluentNumber.Positive(diameter, nameof(diameter));
        var circle = (id is null ? Panel() : Panel(id)).Size(side).BorderRadius(side / 2f);
        circle._layout = circle._layout with { CircleDiameter = side };
        return circle;
    }

    private void ValidateCompactLayout()
    {
        _layout.Placement?.Validate(_layout);
        // At this point the parent builder is fully configured. Do not validate
        // on Child(...): callers may still choose Overlay later in the chain.
        if (_children is { Count: > 0 } children)
        {
            bool hasNonOverlayVariant = _layout.Mode != LayoutMode.Overlay;
            if (!hasNonOverlayVariant && _layout.ResponsiveRules is { } rules)
                foreach (var rule in rules)
                    if (rule.Mode is { } mode && mode != LayoutMode.Overlay)
                    {
                        hasNonOverlayVariant = true;
                        break;
                    }
            if (hasNonOverlayVariant)
                foreach (var child in children)
                {
                    var childLayout = child.Layout;
                    if (childLayout.Placement is not null &&
                        childLayout.Visibility != ElementVisibility.Collapsed &&
                        childLayout.ResolveVisibility is null && childLayout.WidthVisibility is null &&
                        child.Bindings?.Visible is null)
                        throw new InvalidOperationException(_layout.ResponsiveRules is not null
                            ? $"Place on '{child.Id}' requires an Overlay parent in every responsive layout. " +
                              "Hide the placed child in non-Overlay variants using VisibleWhen, or keep the parent Overlay."
                            : $"Place on '{child.Id}' requires an Overlay parent. Wrap the child in Overlay(...) or use stack alignment and Margin.");
                }
        }
        if (_back?.Layout.Placement is not null)
            throw new InvalidOperationException("Place requires an Overlay parent. Put the placed element inside an Overlay on the back face, not at the back face root.");
        if (_layout.Distribution is not null && _layout.Mode is not (LayoutMode.Horizontal or LayoutMode.Vertical))
            throw new InvalidOperationException("Distribute requires a horizontal or vertical stack.");
        if (_layout.CircleDiameter is { } diameter)
        {
            if (_layout.Width != diameter || _layout.Height != diameter ||
                ResolveStyle().Corners != new ElementCornerRadii(diameter / 2f))
                throw new InvalidOperationException("Circle owns its size and corner radius. Specify its diameter in Circle(...).");
            float minimum = Math.Max(_layout.MinimumWidth, _layout.MinimumHeight);
            float maximum = Math.Min(diameter, Math.Min(_layout.MaximumWidth ?? diameter, _layout.MaximumHeight ?? diameter));
            if (minimum > maximum)
                throw new InvalidOperationException("Circle's size constraints cannot preserve its diameter and square aspect.");
            if (_children?.Count > 0 || _virtualList is not null || _radioGroup is not null || _tabs is not null)
                throw new InvalidOperationException("Circle is a shape, not a container. Use Overlay for content above a circle.");
        }
    }
}
