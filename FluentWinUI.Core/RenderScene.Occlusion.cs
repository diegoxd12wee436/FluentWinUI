namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private byte[] _completeCoverage = [];
    private bool _coverageDirty = true;
    private long _coverageEnabledVersion = -1;
    // Certify only complete coverage by one foreign, opaque painted surface.
    // Preserve legacy 2D siblings, partial overlaps, uncertain custom paints,
    // and transparent covers. The AABB is a conservative superset of the
    // clipped target; projected rectangle and rounded-clip intersections are convex.
    private bool IsCompletelyCovered(in LayoutBox target, UiRect visibleBounds)
    {
        if (!_hasPlanes || visibleBounds.Width <= 0 || visibleBounds.Height <= 0 ||
            target.Node.TextBox is not null || target.Node.Paint is { ChangesGeometry: true } || !target.Node.Transform.IsIdentity ||
            target.Node.Style.HoverScale != 1 || target.Node.Style.PressedScale != 1)
            return false;
        // PlaneState indexes are valid for the arranged frame; use the slower
        // identity lookup only for an ordinary flat sibling in a projected scene.
        int source = target.Node.Geometry?.Index ?? -1;
        if ((uint)source >= (uint)_boxes.Count || _boxes[source].Node != target.Node)
            source = IndexOfNode(target.Node);
        if (source < 0) return false;
        if (_coverageDirty || _coverageEnabledVersion != EnabledVersion || _completeCoverage.Length < _boxes.Count)
        {
            if (_completeCoverage.Length < _boxes.Count)
                _completeCoverage = new byte[_boxes.Count];
            else
                Array.Clear(_completeCoverage);
            _coverageDirty = false;
            _coverageEnabledVersion = EnabledVersion;
        }
        byte cached = _completeCoverage[source];
        if (cached != 0) return cached == 2;
        bool covered = CertifyCompleteCoverage(target, visibleBounds, source);
        _completeCoverage[source] = covered ? (byte)2 : (byte)1;
        return covered;
    }

    private bool CertifyCompleteCoverage(in LayoutBox target, UiRect visibleBounds, int source)
    {
        var order = ProjectedOrder;
        // Reuse the existing paint-order hit blocks as a broad phase. A
        // covering rectangle cannot contain the target if its whole block
        // doesn't. No per-node index or allocation is needed on hot queries.
        bool indexed = _boxes.Count >= 128;
        if (indexed && _indexedCount != _boxes.Count)
            BuildHitBlocks(Boxes, order);
        int position = order.IsEmpty ? source : order.IndexOf(source);
        if (position < 0) return false;

        // Don't classify barely touching or antialiased edges as fully covered.
        const float clearance = .5f;
        float left = visibleBounds.X - clearance, top = visibleBounds.Y - clearance;
        float right = visibleBounds.Right + clearance, bottom = visibleBounds.Bottom + clearance;
        int end = position + target.LastDescendantIndex - source;
        for (int i = end + 1; i < _boxes.Count; i++)
        {
            if (indexed && (i == end + 1 || i % HitBlockSize == 0))
            {
                var block = _hitBlocks[i / HitBlockSize];
                if (block.Left > left || block.Top > top || block.Right <= right || block.Bottom <= bottom)
                {
                    i += HitBlockSize - 1 - i % HitBlockSize;
                    continue;
                }
            }
            int coverIndex = order.IsEmpty ? i : order[i];
            var cover = _boxes[coverIndex];
            if ((!target.Node.HasProjection && !cover.Node.HasProjection) ||
                cover.PopupRoot != target.PopupRoot || cover.Node == target.Node || cover.Node.Drawing is not null ||
                cover.ProjectedBounds.X > left || cover.ProjectedBounds.Y > top ||
                cover.ProjectedBounds.Right <= right || cover.ProjectedBounds.Bottom <= bottom ||
                !CertifiesOpaquePlaneCover(cover, coverIndex))
                continue;

            // Exact inverse projection and all ancestor/slot/rounded clip tests
            // apply at each corner. A custom paint in this surface's subtree
            // may clear pixels; opacity isn't provable for that subtree.
            if (!(SurfaceContains(cover,left,top) && SurfaceContains(cover,right,top) &&
                  SurfaceContains(cover,right,bottom) && SurfaceContains(cover,left,bottom)) &&
                !CoversProjectedOutline(target,cover,clearance))
                continue;
            bool custom = false;
            for (int child = coverIndex + 1; child <= cover.LastDescendantIndex; child++)
                if (_boxes[child].Node.Drawing is not null) { custom = true; break; }
            if (!custom) return true;
        }
        return false;
    }

    private static bool SurfaceContains(in LayoutBox cover, float x, float y)
    {
        // DragRotate intentionally picks the union of the projected cube faces,
        // even transparent ones. Its opaque root background still paints only
        // the root's rectangular surface. Never certify that the union is an
        // opaque cover merely because the root background is opaque.
        if (cover.Node.CanDragRotate)
            return cover.Node.ContainsProjected(x,y);
        return ContainsPoint(cover,x,y) &&
            (cover.Node.HasProjection || RenderNode.Inside(cover.Bounds,cover.Node.Style.Corners,x,y));
    }

    // A tilted target need not occupy the corners of its screen AABB. Its
    // near-clipped rectangle is a convex polygon (<= 5 vertices): if the
    // other convex surface contains every vertex plus a screen-space guard,
    // it also contains their convex hull. Never combine multiple surfaces;
    // volumes, uncertain points and clipped-off vertices may stay exposed.
    private static bool CoversProjectedOutline(in LayoutBox target, in LayoutBox cover, float guard)
    {
        if (target.Node.Geometry is not { Visible: true, Flat: false } g ||
            target.Node.Plane is { Cube: true } || cover.Node.Plane is { Cube: true }) return false;
        var h = g.Matrix;
        if (h.B == 0 && h.D == 0 && h.G == 0 && h.H == 0) return false;
        Span<(double X,double Y)> points = stackalloc (double,double)[6];
        int count = h.Clip(g.Bounds,points);
        if (count < 3) return false;
        foreach (var point in points[..count])
        {
            if (!h.Map(point.X,point.Y,out float x,out float y) ||
                x-guard == x || x+guard == x || y-guard == y || y+guard == y ||
                !SurfaceContains(cover,x-guard,y-guard) || !SurfaceContains(cover,x+guard,y-guard) ||
                !SurfaceContains(cover,x+guard,y+guard) || !SurfaceContains(cover,x-guard,y+guard))
                return false;
        }
        return true;
    }
}
