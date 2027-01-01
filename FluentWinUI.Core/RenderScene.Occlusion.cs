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
            target.Node.TextBox is not null || target.Node.Paint is not null || !target.Node.Transform.IsIdentity ||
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
                Array.Resize(ref _completeCoverage, _boxes.Count);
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
        int position = order.IsEmpty ? source : order.IndexOf(source);
        if (position < 0) return false;

        // Don't classify barely touching or antialiased edges as fully covered.
        const float clearance = .5f;
        float left = visibleBounds.X - clearance, top = visibleBounds.Y - clearance;
        float right = visibleBounds.Right + clearance, bottom = visibleBounds.Bottom + clearance;
        int end = position + target.LastDescendantIndex - source;
        for (int i = end + 1; i < _boxes.Count; i++)
        {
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
            if (!Covers(left,top) || !Covers(right,top) || !Covers(right,bottom) || !Covers(left,bottom))
                continue;
            bool custom = false;
            for (int child = coverIndex + 1; child <= cover.LastDescendantIndex; child++)
                if (_boxes[child].Node.Drawing is not null) { custom = true; break; }
            if (!custom) return true;

            bool Covers(float x,float y) => ContainsPoint(cover,x,y) &&
                (cover.Node.HasProjection || RenderNode.Inside(cover.Bounds,cover.Node.Style.Corners,x,y));
        }
        return false;
    }
}
