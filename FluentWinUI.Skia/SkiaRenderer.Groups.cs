using FluentWinUI.Core;
using SkiaSharp;
namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private LruCache<GroupMask,SKPath>? _groupPaths;
    private LruCache<float,SKImageFilter>? _groupFilters;
    private SKPaint? _groupPaint;
    // Count cumulative visible pixels, not scene dimensions or the number of nodes.
    // Charge filtered layers triple for filter scratch. No readback or bitmap snapshots.
    private const long GroupPixelBudget=4L*1024*1024;
    private long _liveGroupPixels;
    /// <summary>Blend/filter fallbacks in the most recent complete draw when the visible layer budget was exceeded.
    /// Geometric masks still apply; native editor fallback is reported by the scene.</summary>
    public int GroupEffectFallbacks { get; private set; }

    private void BeginGroup(SKCanvas canvas, in LayoutBox box, GroupPaint group, float opacity, int restoreCount, out long charge)
    {
        var original=canvas.TotalMatrix;
        var projected=original;
        var rect=RectOf(box.Bounds);
        var outline=group.Outline;
        bool alpha=outline.AlphaPixels.Length!=0;
        try
        {
            if (box.Node.Geometry is { Flat:false } plane) ApplyPlane(canvas,plane);
            else if (box.ClipBounds is { } clip) canvas.ClipRect(RectOf(clip));
            projected=canvas.TotalMatrix;
            if (alpha||outline==GroupMask.Rectangle||rect.IsEmpty) canvas.ClipRect(rect);
            else if (outline==GroupMask.Ellipse)
            {
                _roundedClip.SetOval(rect);
                canvas.ClipRoundRect(_roundedClip,SKClipOperation.Intersect,true);
            }
            else
            {
                canvas.Translate(rect.Left,rect.Top);
                canvas.Scale(rect.Width,rect.Height);
                canvas.ClipPath(GroupPath(outline),SKClipOperation.Intersect,true);
            }
        }
        finally { canvas.SetMatrix(original); }
        charge=0;
        bool composite=alpha || group.Blend!=GroupBlend.Normal || group.Blur>0;
        if (composite)
        {
            var b=canvas.DeviceClipBounds;
            long pixels=(long)b.Width*b.Height;
            int factor=group.Blur>0 ? 3:1;
            if (pixels>0 && pixels <= (GroupPixelBudget-_liveGroupPixels)/factor)
            {
                var p=_groupPaint??=new SKPaint();
                p.BlendMode=group.Blend switch
                {
                    GroupBlend.Multiply=>SKBlendMode.Multiply, GroupBlend.Screen=>SKBlendMode.Screen,
                    GroupBlend.Overlay=>SKBlendMode.Overlay, GroupBlend.Darken=>SKBlendMode.Darken,
                    GroupBlend.Lighten=>SKBlendMode.Lighten, GroupBlend.Difference=>SKBlendMode.Difference,
                    _=>SKBlendMode.SrcOver
                };
                p.Color=SKColors.White.WithAlpha((byte)Math.Round(opacity*255));
                p.ImageFilter=group.Blur<=0 ? null : GroupFilter(group.Blur);
                // Canvas is already clipped to the projected owner and all active parents.
                canvas.SaveLayer(p);
                if(alpha) (_alphaLayers??=new()).Push(new(restoreCount,outline,rect,projected));
                charge=pixels*factor;
                _liveGroupPixels+=charge;
                return;
            }
            if (pixels>0) GroupEffectFallbacks++;
        }
        if(alpha && !canvas.DeviceClipBounds.IsEmpty) BinaryMask(canvas,outline,rect,projected);
        if (opacity is >0 and <1)
        {
            _opacityPaint.Color=SKColors.White.WithAlpha((byte)Math.Round(opacity*255));
            canvas.SaveLayer(_opacityPaint);
        }
    }

    // A layer encompasses the entire subtree, not merely the owner's rectangle.
    // Only use an existing clip proven common to every painted member. In particular
    // an owner can have overflowing children, projected content or trailing scrollbars.
    // Keep the original layer for those cases and for fractional device transforms.
    private int SaveOpacityLayer(SKCanvas canvas, RenderScene scene, in LayoutBox box, int first, bool noScrollbars)
    {
        if (!noScrollbars || scene.HasCompositingGroups || !scene.ProjectedOrder.IsEmpty ||
            box.ClipBounds is not { } clip || box.LastDescendantIndex - first > 64)
            return canvas.SaveLayer(_opacityPaint);
        var matrix = canvas.TotalMatrix;
        var bounds = RectOf(clip);
        var device = matrix.MapRect(bounds);
        if (matrix.SkewX != 0 || matrix.SkewY != 0 || matrix.Persp0 != 0 || matrix.Persp1 != 0 ||
            matrix.Persp2 != 1 || matrix.ScaleX <= 0 || matrix.ScaleY <= 0 ||
            matrix.ScaleX != MathF.Truncate(matrix.ScaleX) || matrix.ScaleY != MathF.Truncate(matrix.ScaleY) ||
            !IsIntegral(matrix.TransX) || !IsIntegral(matrix.TransY) ||
            !IsIntegral(device.Left) || !IsIntegral(device.Top) ||
            !IsIntegral(device.Right) || !IsIntegral(device.Bottom) || device.IsEmpty)
            return canvas.SaveLayer(_opacityPaint);

        var current = canvas.DeviceClipBounds;
        if (device.Left <= current.Left && device.Top <= current.Top &&
            device.Right >= current.Right && device.Bottom >= current.Bottom)
            return canvas.SaveLayer(_opacityPaint);
        var boxes = scene.Boxes;
        for (int i = first; i <= box.LastDescendantIndex; i++)
        {
            ref readonly var child = ref boxes[i];
            if (child.Node.HasProjection || child.Node.Drawing is not null || child.Node.Style.Backdrop.HasBlur ||
                child.ClipBounds is not { } childClip || childClip.X < clip.X || childClip.Y < clip.Y ||
                childClip.Right > clip.Right || childClip.Bottom > clip.Bottom)
                return canvas.SaveLayer(_opacityPaint);
        }
        return canvas.SaveLayer(bounds, _opacityPaint);

        static bool IsIntegral(float value) => float.IsFinite(value) && value == MathF.Truncate(value);
    }

    private SKPath GroupPath(GroupMask mask)
    {
        var cache=_groupPaths??=new(32,static path=>path.Dispose());
        if (cache.TryGetValue(mask,out var path)) return path;
        using var builder=new SKPathBuilder{ FillType=SKPathFillType.EvenOdd };
        var points=mask.Points;
        builder.MoveTo(points[0].X,points[0].Y);
        foreach (var (x,y) in points[1..]) builder.LineTo(x,y);
        builder.Close(); path=builder.Detach(); cache.Add(mask,path);
        return path;
    }

    private SKImageFilter GroupFilter(float sigma)
    {
        var cache=_groupFilters??=new(8,static f=>f.Dispose());
        if (cache.TryGetValue(sigma,out var filter)) return filter;
        filter=SKImageFilter.CreateBlur(sigma,sigma,SKShaderTileMode.Decal);
        cache.Add(sigma,filter); return filter;
    }
}
