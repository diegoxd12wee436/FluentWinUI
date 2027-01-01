using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private SKPathBuilder? _nearClip;

    private static SKRect RectOf(UiRect b) => SKRect.Create(b.X,b.Y,b.Width,b.Height);

    private static void ConcatPlane(SKCanvas canvas, in PlaneProjection h)
    {
        var matrix = new SKMatrix((float)h.A,(float)h.B,(float)h.C,
            (float)h.D,(float)h.E,(float)h.F,(float)h.G,(float)h.H,(float)h.I);
        canvas.Concat(in matrix);
    }

    private void ApplyPlane(SKCanvas canvas, PlaneState g)
    {
        var original = canvas.TotalMatrix;
        if (g.OuterClip is { } outer) canvas.ClipRect(RectOf(outer));
        // A virtual list row is bounded by its allocated slot in the list
        // owner's plane, even when the row or its content rotates independently.
        for (var row = g; row != null; row = row.Parent)
        {
            if (row.SlotClip is not { } slot) continue;
            if (row.Parent is { } owner) ConcatPlane(canvas,owner.Matrix);
            canvas.ClipRect(RectOf(slot));
            canvas.SetMatrix(original);
        }
        // Each owner clips in its own coordinates. Restore only the CTM between
        // owners, leaving all intersections in the device clip.
        for (var p = g.Parent; p != null; p = p.Parent)
        {
            var corners = p.Node.Style.Corners;
            if (p.ChildClip == null && corners.IsSquare) continue;
            ConcatPlane(canvas,p.Matrix);
            if (p.ChildClip is { } clip) canvas.ClipRect(RectOf(clip));
            if (!corners.IsSquare) ClipOutline(canvas,RectOf(p.Bounds),corners);
            canvas.SetMatrix(original);
        }
        var h = g.Matrix;
        var b = g.Bounds;
        if (h.W(h.G < 0 ? b.Right : b.X, h.H < 0 ? b.Bottom : b.Y) < PlaneProjection.Near)
        {
            Span<(double X,double Y)> points = stackalloc (double,double)[6];
            int count = h.Clip(b,points);
            var path = _nearClip ??= new SKPathBuilder();
            for (int i = 0; i < count; i++)
            {
                if (!h.Map(points[i].X,points[i].Y,out float x,out float y)) continue;
                if (i == 0) path.MoveTo(x,y);
                else path.LineTo(x,y);
            }
            path.Close();
            using var polygon = path.Detach();
            canvas.ClipPath(polygon);
        }
        ConcatPlane(canvas,h);
    }
}
