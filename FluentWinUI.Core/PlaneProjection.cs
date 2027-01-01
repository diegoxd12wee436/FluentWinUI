[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FluentWinUI.Smoke")]

namespace FluentWinUI.Core;

// Column vectors, affine 4x4 with the constant final row (0,0,0,1) implicit.
// X right, Y down, Z toward the viewer. X then Y: positive X raises the
// bottom edge toward the viewer, positive Y sends the right edge away.
internal readonly record struct PlaneSpace(
    double A, double B, double C, double X,
    double D, double E, double F, double Y,
    double G, double H, double I, double Z)
{
    internal static PlaneSpace Identity => new(1,0,0,0, 0,1,0,0, 0,0,1,0);

    internal static PlaneSpace Pose(double x, double y, double px, double py, double depth, double dy = 0)
    {
        var (sx, cx) = Math.SinCos(x % 360 * Math.PI / 180);
        var (sy, cy) = Math.SinCos(y % 360 * Math.PI / 180);
        return new(cy, sy*sx, sy*cx, px - cy*px - sy*sx*py,
            0, cx, -sx, py - cx*py + dy,
            -sy, cy*sx, cy*cx, depth + sy*px - cy*sx*py);
    }

    internal PlaneSpace Compose(in PlaneSpace m) => new(
        A*m.A+B*m.D+C*m.G, A*m.B+B*m.E+C*m.H, A*m.C+B*m.F+C*m.I, A*m.X+B*m.Y+C*m.Z+X,
        D*m.A+E*m.D+F*m.G, D*m.B+E*m.E+F*m.H, D*m.C+E*m.F+F*m.I, D*m.X+E*m.Y+F*m.Z+Y,
        G*m.A+H*m.D+I*m.G, G*m.B+H*m.E+I*m.H, G*m.C+H*m.F+I*m.I, G*m.X+H*m.Y+I*m.Z+Z);
}

internal readonly record struct Camera(double X, double Y, double Distance)
{
    internal static Camera For(UiRect bounds, ElementTransform pivot, double distance) =>
        new(bounds.X + (double)bounds.Width * pivot.PivotX, bounds.Y + (double)bounds.Height * pivot.PivotY,
            distance > 0 ? distance : Math.Max(1, 3d * Math.Max(bounds.Width, bounds.Height)));

    internal PlaneProjection Project(in PlaneSpace m)
    {
        double g = -m.G / Distance, h = -m.H / Distance, i = 1 - m.Z / Distance;
        return new(m.A + X*g, m.B + X*h, m.X + X*(i-1),
            m.D + Y*g, m.E + Y*h, m.Y + Y*(i-1), g, h, i);
    }
}

internal readonly record struct PlaneProjection(double A, double B, double C, double D,
    double E, double F, double G, double H, double I)
{
    internal const double Near = .001;
    internal double W(double x, double y) => G*x + H*y + I;
    internal double Determinant => A*(E*I-F*H) + B*(F*G-D*I) + C*(D*H-E*G);

    internal bool TryInvert(out PlaneProjection inverse)
    {
        double d = Determinant;
        inverse = default;
        if (!double.IsFinite(d) || Math.Abs(d) < 1e-7 || !Safe) return false;
        inverse = new((E*I-F*H)/d, (C*H-B*I)/d, (B*F-C*E)/d,
            (F*G-D*I)/d, (A*I-C*G)/d, (C*D-A*F)/d,
            (D*H-E*G)/d, (B*G-A*H)/d, (A*E-B*D)/d);
        return inverse.Safe;
    }

    private bool Safe => Math.Abs(A)+Math.Abs(B)+Math.Abs(C)+Math.Abs(D)+Math.Abs(E)+
        Math.Abs(F)+Math.Abs(G)+Math.Abs(H)+Math.Abs(I) < 1e18;

    internal bool Map(double x, double y, out float u, out float v, bool inverse = false)
    {
        u = v = 0;
        double w = W(x,y);
        if (!(w > 0) || (!inverse && w < Near - 1e-9) || (inverse && w > 1 / Near)) return false;
        double a = (A*x+B*y+C)/w, b = (D*x+E*y+F)/w;
        if (!(Math.Abs(a) < 1e12 && Math.Abs(b) < 1e12)) return false;
        u = (float)a;
        v = (float)b;
        return true;
    }

    // Clip against the near plane before division. A rectangle yields at most five vertices.
    internal int Clip(UiRect r, Span<(double X, double Y)> points)
    {
        int count = 0;
        double x = r.X, y = r.Bottom, w = W(x,y);
        for (int i = 0; i < 4; i++)
        {
            double nx = i is 1 or 2 ? r.Right : r.X, ny = i < 2 ? r.Y : r.Bottom;
            double nw = W(nx,ny);
            if ((w >= Near) != (nw >= Near))
            {
                double t = (Near-w)/(nw-w);
                points[count++] = (x+t*(nx-x), y+t*(ny-y));
            }
            if (nw >= Near) points[count++] = (nx,ny);
            x = nx;
            y = ny;
            w = nw;
        }
        return count;
    }

    internal UiRect Bounds(UiRect r)
    {
        if (!(r.Width > 0 && r.Height > 0)) return default;
        Span<(double X, double Y)> points = stackalloc (double,double)[6];
        int count = Clip(r, points);
        float l = float.MaxValue, t = float.MaxValue, b = float.MinValue, right = float.MinValue;
        if (count < 3) return default;
        foreach (var p in points[..count])
        {
            if (!Map(p.X,p.Y,out float x,out float y)) return default;
            l = Math.Min(l,x);
            t = Math.Min(t,y);
            right = Math.Max(right,x);
            b = Math.Max(b,y);
        }
        return new(l,t,right-l,b-t);
    }
}
