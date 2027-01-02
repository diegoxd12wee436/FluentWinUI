namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    // Rendering clips every projected descendant by each ancestor's rounded
    // outline and own-coordinate clip. AABB overlap alone cannot prove visibility.
    // Certify disjointness using the inverse-projected enclosing rectangle;
    // uncertain, partially visible or paint-transformed geometry stays exposed.
    private static bool IsClippedByPlaneAncestor(in LayoutBox box, UiRect visible)
    {
        if (OutsideGroup(box,visible)) return true;
        var node = box.Node;
        if (node.Geometry is not { Flat: false } g || g.Parent == null || node.Paint is { ChangesGeometry: true } ||
            !node.Transform.IsIdentity || node.Style.HoverScale != 1 || node.Style.PressedScale != 1)
            return false;
        for (var ancestor = g.Parent; ancestor != null; ancestor = ancestor.Parent)
        {
            var corners = ancestor.Node.Style.Corners;
            if (corners.IsSquare && ancestor.ChildClip is null) continue;
            if (!TryEncloseInverse(ancestor.Inverse, visible, out var local)) continue;
            if (ancestor.ChildClip is { } clip && IsDisjoint(local, clip)) return true;
            if (!corners.IsSquare && OutsideRoundedRect(local, ancestor.Bounds, corners)) return true;
        }
        return false;
    }

    private static bool TryEncloseInverse(in PlaneProjection inverse, UiRect rect, out UiRect bounds)
    {
        bounds = default;
        if (!inverse.Map(rect.X, rect.Y, out float x1, out float y1, true) ||
            !inverse.Map(rect.Right, rect.Y, out float x2, out float y2, true) ||
            !inverse.Map(rect.Right, rect.Bottom, out float x3, out float y3, true) ||
            !inverse.Map(rect.X, rect.Bottom, out float x4, out float y4, true))
            return false;
        float l = Math.Min(Math.Min(x1,x2), Math.Min(x3,x4)), r = Math.Max(Math.Max(x1,x2), Math.Max(x3,x4));
        float t = Math.Min(Math.Min(y1,y2), Math.Min(y3,y4)), b = Math.Max(Math.Max(y1,y2), Math.Max(y3,y4));
        bounds = new(l,t,r-l,b-t);
        return float.IsFinite(bounds.Width) && float.IsFinite(bounds.Height);
    }

    // Keep strictly disjoint regions only; touching and AA edges are uncertain.
    private static bool IsDisjoint(UiRect a, UiRect b) =>
        a.Right < b.X || a.X > b.Right || a.Bottom < b.Y || a.Y > b.Bottom;

    private static bool OutsideRoundedRect(UiRect candidate, UiRect outline, ElementCornerRadii corners)
    {
        if (IsDisjoint(candidate,outline)) return true;
        var r = candidate.Intersect(outline);
        float tl = corners.TopLeft, tr = corners.TopRight, bl = corners.BottomLeft, br = corners.BottomRight;
        float scale = Math.Min(1, Math.Min(outline.Width / Math.Max(tl+tr,bl+br),
            outline.Height / Math.Max(tl+bl,tr+br)));
        // Within a corner quadrant the outline is a quarter circle. If even the
        // closest point of the enlarged local AABB misses that circle, no target
        // pixels can survive. Use a clearance for antialiasing/numeric uncertainty.
        return Corner(r.Right-outline.X,r.Bottom-outline.Y,tl*scale) ||
            Corner(outline.Right-r.X,r.Bottom-outline.Y,tr*scale) ||
            Corner(r.Right-outline.X,outline.Bottom-r.Y,bl*scale) ||
            Corner(outline.Right-r.X,outline.Bottom-r.Y,br*scale);

        static bool Corner(double dx,double dy,double radius)
        {
            const double clearance=.5;
            if (radius <= 0 || dx >= radius || dy >= radius) return false;
            double x=radius-dx, y=radius-dy, expanded=radius+clearance;
            return x*x+y*y > expanded*expanded;
        }
    }
}
