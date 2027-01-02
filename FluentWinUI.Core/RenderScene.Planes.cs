namespace FluentWinUI.Core;

internal sealed class PlaneState(RenderNode node)
{
    internal readonly RenderNode Node = node;
    internal int Index;
    internal List<PlaneState>? Layers;
    internal PlaneState? Parent, Trigger;
    internal UiRect Bounds, Envelope, Clipped;
    internal UiRect? ChildClip, OuterClip, SlotClip;
    internal PlaneSpace World;
    internal PlaneProjection Matrix, Inverse;
    internal Camera Camera;
    internal bool Hidden, Visible, Rear, BackChild, Flat, Hover, Clicked, Initialized;
    internal long Start, Changed, Activated, Tracked;
    internal long FlipStart;
    internal double Flip, FlipFrom, FlipTo;
    internal double TurnX, TurnY;
    internal double Delay, Depth, From, Target, Amount, MouseX, MouseY, FromX, FromY, X, Y;
}

public sealed partial class RenderScene
{
    private bool _hasPlanes, _planesAnimating, _hasDynamicOpacityGroups;
    private readonly List<PlaneState> _planes = [];
    public int FlattenedEditorGroups { get; private set; }
    internal bool HasPlanes => _hasPlanes;
    private int[] _order = [];
    private VirtualScrollViewport[] _orderedBars = [];
    internal ReadOnlySpan<VirtualScrollViewport> PaintedScrollbars =>
        _orderLayers && _orderedBars.Length >= _scrollbarPaintOrder.Count
            ? _orderedBars.AsSpan(0,_scrollbarPaintOrder.Count) : ScrollbarPaintOrder;
    private bool _orderLayers;
    internal ReadOnlySpan<int> ProjectedOrder => _orderLayers && _order.Length >= _boxes.Count ? _order.AsSpan(0,_boxes.Count) : default;
    internal LayoutBox PaintedBox(int i)
    {
        var order = ProjectedOrder;
        if (order.IsEmpty) return _boxes[i];
        int source = order[i];
        var box = _boxes[source];
        return box with { LastDescendantIndex = i + box.LastDescendantIndex - source };
    }

    private void OrderLayers()
    {
        if (!_orderLayers) return;
        if (_order.Length < _boxes.Count) Array.Resize(ref _order,_boxes.Count);
        for (int i = 0; i < _boxes.Count; i++) _order[i] = i;
        foreach (var root in _planes)
        {
            if (root.Parent != null) continue;
            int pos = root.Index;
            AppendLayer(root,ref pos);
        }
        if (_orderedBars.Length < _scrollbarPaintOrder.Count) Array.Resize(ref _orderedBars,_scrollbarPaintOrder.Count);
        int n = 0;
        foreach (var bar in ScrollbarPaintOrder)
        {
            int owner = ProjectedOrder.IndexOf(bar.OwnerBoxIndex);
            int end = owner + bar.PaintAfterBoxIndex - bar.OwnerBoxIndex;
            int j = n++;
            while (j > 0 && _orderedBars[j-1].PaintAfterBoxIndex > end)
            {
                _orderedBars[j] = _orderedBars[j-1];
                --j;
            }
            _orderedBars[j] = bar with { OwnerBoxIndex = owner, PaintAfterBoxIndex = end };
        }
    }

    private void AppendLayer(PlaneState g, ref int pos)
    {
        _order[pos++] = g.Index;
        if (g.Layers is not { } layers) return;
        // Stable declaration order breaks ties, including layers returning to depth zero.
        for (int i = 1; i < layers.Count; i++)
        {
            int j = i;
            var item = layers[i];
            while (j > 0 && (layers[j-1].Depth > item.Depth ||
                layers[j-1].Depth == item.Depth && layers[j-1].Index > item.Index))
            {
                layers[j] = layers[j-1];
                j--;
            }
            layers[j] = item;
        }
        foreach (var child in layers) AppendLayer(child,ref pos);
    }
    partial void RefreshPlaneInput();

    private void PreparePlanes()
    {
        _planes.Clear();
        _orderLayers = false;
        _planesAnimating = false;
        _hasDynamicOpacityGroups = false;
        FlattenedEditorGroups = 0;
        RegisterPlanesFrom(0);
    }

    // Popups are arranged after the ordinary roots so their anchors can use
    // projected bounds. Register each appended top-layer subtree before the
    // next popup (which may itself anchor to a projected popup child).
    private void RegisterPlanesFrom(int start)
    {
        PrepareGroupsFrom(start);
        if (!_hasPlanes) return;
        // Only opt-in plane scenes need to certify static opaque covers.
        for (int i = start; i < _boxes.Count; i++)
            if (_boxes[i].LastDescendantIndex > i &&
                _boxes[i].Node.Paint?.HasDynamicOpacity == true)
            {
                _hasDynamicOpacityGroups = true;
                break;
            }
        long now = _clock.GetTimestamp();
        int previousCount = _planes.Count;
        for (int i = start; i < _boxes.Count; i++)
        {
            if (!_boxes[i].Node.InPlaneGroup) continue;
            int end = _boxes[i].LastDescendantIndex;
            bool flat = false;
            for (int j = i; j <= end; j++)
                if (_boxes[j].Node.TextBox != null) { flat = true; break; }
            if (flat)
            {
                FlattenedEditorGroups++;
                System.Diagnostics.Debug.WriteLine($"Projection disabled for {_boxes[i].Node.Id}: mounted native editor.");
            }
            Register(i, null, 0, flat, now);
            i = end;
        }
        if (_planes.Count != previousCount) SamplePlanes(now, false);
        else if (_orderLayers) OrderLayers();
    }

    private void Register(int index, PlaneState? parent, int ordinal, bool flat, long now)
    {
        var box = _boxes[index];
        var node = box.Node;
        var p = node.Plane;
        var g = node.Geometry ??= new(node);
        g.Index = index;
        g.Layers?.Clear();
        if (parent != null)
        {
            (parent.Layers ??= []).Add(g);
            _orderLayers |= p is { Depth: not 0 } && !flat;
        }
        if (p?.Cube == true) g.ChildClip = null;
        g.Flat = flat;
        // The native-editor fallback is chosen after arrangement. Its flat
        // raster, native editors, hit tests and focus use LayoutBox.ClipBounds
        // rather than projected ancestor clips. Restore the ordinary
        // rectangular clip chain, including a realized row's slot.
        if (flat && parent is not null)
        {
            var clip = (box.ClipBounds ?? _viewport).Intersect(_boxes[parent.Index].ClipBounds ?? _viewport);
            if (parent.ChildClip is { } parentClip) clip = clip.Intersect(parentClip);
            if (g.SlotClip is { } slot) clip = clip.Intersect(slot);
            box = box with { ClipBounds = clip };
            _boxes[index] = box;
        }
        g.Hidden = box.IsHidden || box.EffectiveOpacity <= 0;
        g.Parent = parent;
        g.Bounds = box.Bounds;
        g.OuterClip = parent is null ? box.ClipBounds : parent.OuterClip;
        g.BackChild = parent?.Node.Plane is { HasBack: true } && node == parent.Node.Children[^1];
        g.Trigger = p is { Hover: true } or { FlipHover: true } or { FlipClick: true } ? g : parent?.Trigger;
        g.Delay = (parent?.Delay ?? 0) + (p?.Delay ?? 0) + (parent?.Node.Plane?.Stagger ?? 0)*ordinal;
        if (!g.Initialized)
        {
            g.Initialized = true;
            g.Start = g.Changed = now;
            g.Clicked = p?.Flipped == true;
            g.Flip = g.FlipFrom = g.FlipTo = g.Clicked ? 1 : 0;
            g.FlipStart = now;
        }
        if (node.IsScrollContainer)
            foreach (var scroll in _scrollViewports)
                if (scroll.Node == node) g.ChildClip = scroll.Bounds;
        _planes.Add(g);
        int n = 0;
        for (int j = index + 1; j <= box.LastDescendantIndex; j = _boxes[j].LastDescendantIndex + 1)
        {
            Register(j, g, n, flat, now);
            if (HasTimedChild(_boxes[j].Node)) n++;
        }
    }

    private static bool HasTimedChild(RenderNode node) =>
        node.Plane is { Depth: not 0 } or { Hover: true } or { FlipClick: true } or { FlipHover: true } or
            { Delay: > 0 } or { Stagger: > 0 } or { MotionX.IsAnimated: true } or
            { MotionY.IsAnimated: true } or { Float.IsAnimated: true } ||
        node.CycleSeconds > 0 || node.Paint is { HasMotion: true } ||
        node.Style.GradientFill is { HasMotion: true } ||
        node.Style.Border is { IsVisible: true, Gradient.HasMotion: true };

    private bool PlanePointer(float x, float y, bool inside)
    {
        if (!_hasPlanes) return false;
        bool changed = false;
        PlaneState? top = null;
        if (inside && _viewport.Contains(x,y))
        {
            var order = ProjectedOrder;
            for (int i = _boxes.Count - 1; i >= 0; --i)
            {
                int source = order.IsEmpty ? i : order[i];
                var box = _boxes[source];
                if (box.IsHidden || box.EffectiveOpacity <= 0 || box.IsPassiveTopLayer || !IsInPopupScope(box)) continue;
                var hit = box.Node.Geometry;
                if (!(ContainsPoint(box,x,y) || hit is { Hover: true } && hit.Bounds.Contains(x,y) && (box.GroupScope?.Contains(x,y) ?? true))) continue;
                if (hit?.Trigger == null && !box.Node.IsActionable && !IsOpaquePlaneOccluder(box,source,x,y)) continue;
                top = box.IsEnabled ? hit : null;
                break;
            }
        }
        long now = _clock.GetTimestamp();
        foreach (var g in _planes)
        {
            if (g.Flat || g.Node.Plane is not { } p || !(p.Hover || p.FlipHover)) continue;
            bool over = false;
            for (var a = top; a != null; a = a.Parent)
                if (a == g) { over = true; break; }
            double dx = 0, dy = 0;
            if (over && p.Follow)
            {
                dx = Math.Clamp(1 - 2*(y-g.Bounds.Y)/g.Bounds.Height,-1,1);
                dy = Math.Clamp(2*(x-g.Bounds.X)/g.Bounds.Width - 1,-1,1);
            }
            if (over == g.Hover && dx == g.MouseX && dy == g.MouseY) continue;
            g.Hover = over;
            g.MouseX = dx;
            g.MouseY = dy;
            if (p.FlipHover && !over) g.Clicked = false;
            RetargetPlane(g,now);
            changed = true;
        }
        if (changed) SamplePlanes(now,false);
        return changed;
    }

    private void SetCubeRotation(PlaneState cube, double x, double y)
    {
        cube.TurnX = x % 360;
        cube.TurnY = y % 360;
        SamplePlanes(_clock.GetTimestamp(), true);
    }

    private void TurnCube(PlaneState cube, FluentKey key)
    {
        var (x, y) = key switch
        {
            FluentKey.Home => (0d, 0d),
            FluentKey.Up => (cube.TurnX + 15, cube.TurnY),
            FluentKey.Down => (cube.TurnX - 15, cube.TurnY),
            FluentKey.Left => (cube.TurnX, cube.TurnY - 15),
            _ => (cube.TurnX, cube.TurnY + 15)
        };
        SetCubeRotation(cube, x, y);
    }

    private bool TryFlip(RenderNode node)
    {
        if (!node.CanFlip || node.Geometry is not { } g) return false;
        g.Clicked = !g.Clicked;
        long now = _clock.GetTimestamp();
        RetargetPlane(g,now);
        SamplePlanes(now,true);
        return true;
    }

    private void RetargetPlane(PlaneState owner, long now)
    {
        var p = owner.Node.Plane!;
        bool active = owner.Hover && p.Hover;
        double flip = owner.Clicked || owner.Hover && p.FlipHover ? 1 : 0;
        if (flip != owner.FlipTo)
        {
            owner.FlipStart = now;
            owner.FlipFrom = owner.Flip;
            owner.FlipTo = flip;
        }
        foreach (var g in _planes)
        {
            if (g.Trigger != owner) continue;
            if (g == owner)
            {
                g.FromX = g.X;
                g.FromY = g.Y;
                g.Tracked = now;
            }
            if (g.Target == (active ? 1 : 0)) continue;
            if (active) g.Activated = now;
            g.From = g.Amount;
            g.Target = active ? 1 : 0;
            g.Changed = now;
        }
    }

    private void SamplePlanes(long now, bool refresh)
    {
        _planesAnimating = false;
        bool changed = false;
        foreach (var g in _planes)
        {
            var p = g.Node.Plane;
            var parent = g.Parent;
            var b = g.Bounds;
            var pivot = g.Node.Transform;
            var camera = Camera.For(b,pivot,p?.Distance ?? 0);
            g.Camera = parent?.Camera ?? camera;
            bool play = _paintMotionEnabled && !g.Flat;
            double ms = _clock.GetElapsedTime(g.Changed,now).TotalMilliseconds;
            double delay = g.Target > 0 && g.From == 0 ? Math.Max(0, g.Delay - _clock.GetElapsedTime(g.Activated,g.Changed).TotalMilliseconds) : 0;
            double t = play ? Math.Clamp((ms-delay)/320,0,1) : 1;
            double eased = t*t*(3-2*t);
            g.Amount = g.From + (g.Target-g.From)*eased;
            double track = play ? Math.Clamp(_clock.GetElapsedTime(g.Tracked, now).TotalMilliseconds / 110,0,1) : 1;
            g.X = g.FromX + (g.MouseX-g.FromX)*track;
            g.Y = g.FromY + (g.MouseY-g.FromY)*track;
            if ((t < 1 && g.From != g.Target) || (track < 1 && (g.FromX != g.MouseX || g.FromY != g.MouseY)))
                _planesAnimating = true;
            var elapsed = play ? TimeSpan.FromMilliseconds(Math.Max(0,
                _clock.GetElapsedTime(g.Start,now).TotalMilliseconds - g.Delay)) : default;

            if (play && (p?.MotionX?.HasKeyframes == true || p?.MotionY?.HasKeyframes == true))
                g.Node.RecordMotionElapsed(elapsed);
            double x = p?.MotionX?.Sample(elapsed, !play, g.Node.CompletedMotionElapsed) ?? p?.X ?? 0;
            double y = p?.MotionY?.Sample(elapsed, !play, g.Node.CompletedMotionElapsed) ?? p?.Y ?? 0;
            bool stateAnimating = false;
            if (g.Node.Paint?.StateMotion is { } stateMotion)
            {
                _sampledStateMotion = true;
                bool playState = play && !_bindingsDetached && !g.Hidden &&
                    (parent == null || parent.Visible && parent.Rear == g.BackChild);
                stateAnimating = stateMotion.Update(plane: true, _clock, now, playState);
                // Arrangement may precede the first paint. A projected node's
                // numeric paint tracks share the exact retarget timestamp of its
                // projected rotation. Entrance still starts at visible paint.
                stateMotion.Update(plane: false, _clock, now, _paintMotionEnabled && !_bindingsDetached &&
                    !g.Hidden && (parent == null || parent.Visible && parent.Rear == g.BackChild), includeEntrance: false);
                x = stateMotion.Value(MotionProperty.RotateX, !playState) is double sx ? sx % 360 : x;
                y = stateMotion.Value(MotionProperty.RotateY, !playState) is double sy ? sy % 360 : y;
            }
            if (p is { DragRotate: true })
            {
                x += g.TurnX;
                y += g.TurnY;
            }
            if (play && p is { Hover: true })
            {
                x += p.HoverX * (p.Follow ? g.X*g.Amount : g.Amount);
                y += p.HoverY * (p.Follow ? g.Y*g.Amount : g.Amount);
            }
            if (p?.HasBack == true)
            {
                double ft = play ? Math.Clamp((_clock.GetElapsedTime(g.FlipStart, now).TotalMilliseconds -
                    (g.FlipTo > 0 && g.FlipFrom == 0 ? g.Delay : 0)) / 320, 0, 1) : 1;
                g.Flip = g.FlipFrom + (g.FlipTo-g.FlipFrom)*ft*ft*(3-2*ft);
                if (ft < 1 && g.FlipFrom != g.FlipTo) _planesAnimating = true;
                y += 180*g.Flip;
            }
            // A flip changes the face, not the layer's depth. Only tilt/hover
            // recipes animate their layer elevation from rest to the target.
            g.Depth = (p?.Depth ?? 0) * (g.Trigger?.Node.Plane is { Hover: true } ? g.Amount : 1);
            var local = g.Flat ? PlaneSpace.Identity : PlaneSpace.Pose(x,y,camera.X,camera.Y,g.Depth,p?.Float?.Sample(elapsed, !play, g.Node.CompletedMotionElapsed) ?? 0);
            if (p is { FaceDistance: > 0 } && !g.Flat)
                local = local.Compose(PlaneSpace.Pose(0,0,0,0,p.FaceDistance));
            g.World = parent is null ? local : parent.World.Compose(local);
            var matrix = p?.Cube == true ? g.Camera.Project(PlaneSpace.Identity) : g.Camera.Project(g.World);
            g.Rear = p?.HasBack == true && (g.Flat ? g.Flip >= .5 : matrix.Determinant < 0);
            if (g.Rear && !g.Flat)
            {
                g.World = g.World.Compose(PlaneSpace.Pose(0,180,b.X+b.Width*.5,b.Y+b.Height*.5,0));
                matrix = g.Camera.Project(g.World);
            }
            bool visible = !g.Hidden && matrix.Determinant > 0 && (parent == null || parent.Visible && parent.Rear == g.BackChild);
            changed |= matrix != g.Matrix || visible != g.Visible;
            g.Matrix = matrix;
            g.Inverse = default;
            g.Visible = visible && matrix.TryInvert(out g.Inverse);
            g.Envelope = g.Visible ? matrix.Bounds(b) : default;
            g.Clipped = g.Envelope.Intersect(g.OuterClip ?? _viewport).Intersect(_viewport);
            for (var a = g; a != null; a = a.Parent)
            {
                if (a.SlotClip is { } slot)
                    g.Clipped = g.Clipped.Intersect(a.Parent is { } owner ? owner.Matrix.Bounds(slot) : slot);
                if (a == g) continue;
                if (a.ChildClip is { } clip) g.Clipped = g.Clipped.Intersect(a.Matrix.Bounds(clip));
                if (!a.Node.Style.Corners.IsSquare) g.Clipped = g.Clipped.Intersect(a.Envelope);
            }
            // The cube's own projection is identity. Index its actual faces for
            // broad-phase picking, occlusion, keyboard focus and accessible bounds.
            if (g.Node.UsesCubePicking && !g.Node.KeepsCubePlatePicking) g.Clipped = default;
            if (p is { FaceDistance: > 0 } && parent is { Node.UsesCubePicking: true } &&
                g.Clipped is { Width: > 0, Height: > 0 } face)
            {
                var r = parent.Clipped;
                float left = Math.Min(r.X, face.X), top = Math.Min(r.Y, face.Y);
                parent.Clipped = r.Width <= 0 ? face : new(left, top,
                    Math.Max(r.Right, face.Right) - left, Math.Max(r.Bottom, face.Bottom) - top);
            }
            if (play && !g.Hidden && (parent == null || parent.Visible && parent.Rear == g.BackChild) && (p?.MotionX?.NeedsFrames(elapsed, g.Node.CompletedMotionElapsed) == true || p?.MotionY?.NeedsFrames(elapsed, g.Node.CompletedMotionElapsed) == true ||
                p?.Float?.NeedsFrames(elapsed, g.Node.CompletedMotionElapsed) == true || stateAnimating) && (g.Clipped.Intersect(_viewport) is { Width: > 0, Height: > 0 } ||
                    b.Intersect(_viewport) is { Width: > 0, Height: > 0 } ||
                    parent?.Clipped.Intersect(_viewport) is { Width: > 0, Height: > 0 }))
                _planesAnimating = true;
        }
        OrderLayers();
        if (changed && refresh) RefreshPlaneInput();
    }
}
