namespace FluentWinUI.Core;

/// <summary>A reusable, immutable shape fitted to its element's layout bounds. Polygon coordinates range from 0 to 1.</summary>
public sealed partial class GroupMask
{
    private readonly (float X, float Y)[] _points;
    private GroupMask(params (float X, float Y)[] points) => _points = points;
    public static GroupMask Rectangle { get; } = new();
    public static GroupMask Ellipse { get; } = new();
    public static GroupMask Diamond { get; } = new((.5f,0),(1,.5f),(.5f,1),(0,.5f));
    internal ReadOnlySpan<(float X, float Y)> Points => _points;

    /// <summary>Closed polygon with even-odd fill. Coordinates are fractions of width and height; the points are copied once.</summary>
    public static GroupMask Polygon(params ReadOnlySpan<(float X, float Y)> points)
    {
        if (points.Length is < 3 or > 1024) throw new ArgumentOutOfRangeException(nameof(points), "A mask needs 3 to 1024 points.");
        foreach (var p in points)
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || p.X < 0 || p.X > 1 || p.Y < 0 || p.Y > 1)
                throw new ArgumentOutOfRangeException(nameof(points), "Use finite coordinates between 0 and 1.");
        var origin=points[0];
        int end=1;
        while (end<points.Length && points[end]==origin) end++;
        if (end<points.Length)
        {
            var direction=points[end];
            foreach (var p in points[(end+1)..])
                if (((double)direction.X-origin.X)*(p.Y-origin.Y) != ((double)direction.Y-origin.Y)*(p.X-origin.X))
                    return new(points.ToArray());
        }
        throw new ArgumentOutOfRangeException(nameof(points), "A mask needs three non-collinear points.");
    }

    internal bool Contains(UiRect b,float x,float y) => b.Width > 0 && b.Height > 0 && b.Contains(x,y) &&
        Contains(((double)x-b.X)/b.Width,((double)y-b.Y)/b.Height);

    private bool Contains(double x,double y)
    {
        if (AlphaPixels.Length != 0) return AlphaContains(x,y);
        if (this == Rectangle) return true;
        if (this == Ellipse)
        {
            double dx=2*x-1,dy=2*y-1;
            return dx*dx+dy*dy <= 1;
        }
        bool inside=false;
        var a=_points[^1];
        foreach (var b in _points)
        {
            if ((a.Y>y)!=(b.Y>y) && x < a.X+(y-a.Y)*(b.X-a.X)/(b.Y-a.Y)) inside=!inside;
            a=b;
        }
        return inside;
    }

    // Conservative visibility of a rectangle, not sampling its center: a tiny visible
    // piece of a partially clipped control remains keyboard reachable.
    internal bool Intersects(UiRect bounds, UiRect r)
    {
        r=r.Intersect(bounds);
        if (r.Width<=0 || r.Height<=0) return false;
        if (this==Rectangle) return true;
        double l=((double)r.X-bounds.X)/bounds.Width,t=((double)r.Y-bounds.Y)/bounds.Height;
        double h=((double)r.Right-bounds.X)/bounds.Width,b=((double)r.Bottom-bounds.Y)/bounds.Height;
        if (AlphaPixels.Length != 0) return AlphaIntersects(l,t,h,b);
        if (this==Ellipse) return Contains(Math.Clamp(.5,l,h), Math.Clamp(.5,t,b));
        if (Contains(l,t)||Contains(h,t)||Contains(l,b)||Contains(h,b)) return true;
        var previous=_points[^1];
        foreach (var p in _points)
        {
            if (p.X>=l && p.X<=h && p.Y>=t && p.Y<=b) return true;
            double min=0,max=1;
            if (Slab(previous.X,p.X-previous.X,l,h,ref min,ref max) &&
                Slab(previous.Y,p.Y-previous.Y,t,b,ref min,ref max)) return true;
            previous=p;
        }
        return false;
    }

    private static bool Slab(double a,double delta,double low,double high,ref double min,ref double max)
    {
        if (delta==0) return a>=low && a<=high;
        double u=(low-a)/delta,v=(high-a)/delta;
        min=Math.Max(min,Math.Min(u,v)); max=Math.Min(max,Math.Max(u,v));
        return min<=max;
    }
}

public enum GroupBlend { Normal, Multiply, Screen, Overlay, Darken, Lighten, Difference }

internal sealed record GroupPaint(GroupMask? Mask = null, GroupBlend Blend = GroupBlend.Normal, float Blur = 0)
{
    internal GroupMask Outline => Mask ?? GroupMask.Rectangle;
}

public partial class FluentElement
{
    private GroupPaint? _groupPaint;
    private void SetGroupPaint(GroupPaint paint) =>
        _groupPaint=paint is { Mask:null, Blend:GroupBlend.Normal, Blur:0 } ? null : paint;

    /// <summary>Clips this element, its children and pointer hits. The mask follows layout and projected planes;
    /// normal paint-only transforms move the paint inside it. Null removes the mask.</summary>
    public FluentElement Mask(GroupMask? shape)
    {
        SetGroupPaint((_groupPaint??new()) with { Mask=shape });
        return this;
    }

    /// <summary>Composites the subtree once against its backdrop, within its visible layout bounds.</summary>
    public FluentElement Blend(GroupBlend mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        SetGroupPaint((_groupPaint??new()) with { Blend=mode });
        return this;
    }

    /// <summary>Blurs the group's own pixels, not the backdrop. The result stays within the group bounds. Sigma 0–32 DIPs.</summary>
    public FluentElement GroupBlur(double sigma)
    {
        if (!double.IsFinite(sigma) || sigma<0 || sigma>32) throw new ArgumentOutOfRangeException(nameof(sigma));
        SetGroupPaint((_groupPaint??new()) with { Blur=(float)sigma });
        return this;
    }
}
