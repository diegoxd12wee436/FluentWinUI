namespace FluentWinUI.Core;

public sealed partial class RenderNode
{
    internal PlaneOptions? Plane { get; init; }
    internal PlaneState? Geometry { get; set; }
    internal bool InPlaneGroup { get; set; }
    // An ordinary container with depth-bearing direct children supplies their common camera.
    internal bool SharesChildDepth { get; }
    internal bool CanFlip => Plane is { HasBack: true } p && (p.FlipClick || p.FlipHover);
    // A cube with its own input uses the visible faces, not the original
    // layout rectangle. Purely decorative volumes keep their old behavior.
    internal bool UsesCubePicking => Plane is { Cube: true } && HasProjection &&
        (IsActionable || HasGestures || PointerHandler is not null || Cursor is not null || TooltipText is not null);

    // A non-drag cube may intentionally paint its own base as well as its
    // faces. Preserve its old hit area in that case; DragRotate continues to
    // manipulate faces only. Decline to discard an authored/custom base.
    internal bool KeepsCubePlatePicking
    {
        get
        {
            if (CanDragRotate) return false;
            var style = Style;
            return IsButton || Drawing is not null || Text.Length != 0 || BadgeText is not null || style.Icon is not null ||
                HasPaintBackground || style.Background.Alpha != 0 || style.BackgroundToken is not null ||
                style.HasGradient || style.Border.IsVisible || style.Image is not null || style.ThemedGlass ||
                style.Backdrop != default || style.HoverBackground is not null || style.HoverToken is not null ||
                style.PressedBackground is not null || style.PressedToken is not null ||
                style.Shadow != default || !style.AdditionalShadows.IsEmpty || style.HoverElevation > 0;
        }
    }
    private RenderNode[]? _front;
    internal RenderNode[] Front => Plane is { HasBack: true } ? _front ??= Children[..^1] : Children;
    public bool HasProjection => Geometry is { Flat: false };
    public bool IsPlaneVisible => Geometry?.Visible ?? true;
    public UiRect ProjectedBounds => Geometry?.Envelope ?? default;

    public bool TryProject(float x, float y, out float u, out float v)
    {
        if (!IsPlaneVisible) { u = v = 0; return false; }
        if (Geometry is { } g) return g.Matrix.Map(x,y,out u,out v);
        u = x;
        v = y;
        return true;
    }

    public bool TryUnproject(float x, float y, out float u, out float v)
    {
        if (!IsPlaneVisible) { u = v = 0; return false; }
        if (Geometry is { } g) return g.Inverse.Map(x,y,out u,out v,true);
        u = x;
        v = y;
        return true;
    }

    internal bool ContainsProjected(float x, float y)
    {
        if (Geometry is not { Visible: true } g || !g.Clipped.Contains(x,y) ||
            !TryUnproject(x,y,out var a,out var b) || !Inside(g.Bounds,Style.Corners,a,b)) return false;
        for (var p = g; p != null; p = p.Parent)
        {
            if (p.SlotClip is { } slot)
            {
                float sx = x, sy = y;
                if (p.Parent is { } owner && !owner.Inverse.Map(x,y,out sx,out sy,true)) return false;
                if (!slot.Contains(sx,sy)) return false;
            }
            // Only clipping ancestors constrain a child's screen position.
            // An elevated or counter-rotated child can legitimately paint
            // beyond an unclipped parent's vanishing line.
            if (p == g || (p.ChildClip is null && p.Node.Style.Corners.IsSquare)) continue;
            if (!p.Inverse.Map(x,y,out a,out b,true)) return false;
            if (p.ChildClip is { } clip && !clip.Contains(a,b)) return false;
            if (!p.Node.Style.Corners.IsSquare && !Inside(p.Bounds,p.Node.Style.Corners,a,b)) return false;
        }
        return true;
    }

    internal static bool Inside(UiRect r, ElementCornerRadii corners, float x, float y)
    {
        if (!r.Contains(x,y)) return false;
        float tl = corners.TopLeft, tr = corners.TopRight, bl = corners.BottomLeft, br = corners.BottomRight;
        float scale = Math.Min(1, Math.Min(r.Width / Math.Max(tl+tr,bl+br), r.Height / Math.Max(tl+bl,tr+br)));
        return Corner(x-r.X,y-r.Y,tl*scale) && Corner(r.Right-x,y-r.Y,tr*scale) &&
            Corner(x-r.X,r.Bottom-y,bl*scale) && Corner(r.Right-x,r.Bottom-y,br*scale);

        static bool Corner(float dx,float dy,float radius) =>
            dx >= radius || dy >= radius || (dx-radius)*(dx-radius) + (dy-radius)*(dy-radius) <= radius*radius;
    }

    internal double CycleSeconds { get; init; }
    public double ElapsedSeconds { get; internal set; }
    public double Progress => CycleSeconds > 0 ? ElapsedSeconds % CycleSeconds / CycleSeconds : 0;
}
