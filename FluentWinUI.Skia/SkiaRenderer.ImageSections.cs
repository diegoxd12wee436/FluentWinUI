using FluentWinUI.Core;
using SkiaSharp;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    private bool DrawImageSections(SKCanvas canvas, SKRect rect, ElementStyle style, float press,
        ImageFit fit, ImageSections sections, SKImage image)
    {
        var region = sections.Region ?? new(0, 0, image.Width, image.Height);
        if ((long)region.X + region.Width > image.Width || (long)region.Y + region.Height > image.Height)
            return false;
        var source = SKRect.Create(region.X, region.Y, region.Width, region.Height);
        var target = sections.Borders.HasValue ? rect : FitImage(rect, fit, region.Width, region.Height);
        if (sections.Borders is { } borders &&
            ((long)borders.Left + borders.Right >= region.Width ||
             (long)borders.Top + borders.Bottom >= region.Height))
            return false;
        if (target.IsEmpty || !float.IsFinite(target.Width) || !float.IsFinite(target.Height))
            return false;

        bool clip = !CanSkipImageClip(canvas, rect, target, style.Corners);
        int saved = clip ? canvas.Save() : 0;
        try
        {
            if (clip) ClipOutline(canvas, rect, style.Corners);
            if (sections.Borders is { } slice)
                DrawNineSlice(canvas, image, source, target, slice);
            else
                DrawLattice(canvas, image, source, target, default);

            if (press > 0)
                DrawFill(canvas, target, 0, new SKColor(0, 0, 0, (byte)(38 * Math.Clamp(press, 0, 1))));
            return true;
        }
        finally
        {
            if (clip) canvas.RestoreToCount(saved);
        }
    }

    // Skia's lattice batches the rects, imposes strict source domains for linear
    // sampling and shares the full image. DrawImage(src,dst) uses a fast domain
    // and can bleed adjacent atlas pixels across a stretched edge.
    private int[]? _latticeX, _latticeY;
    private void DrawLattice(SKCanvas canvas, SKImage image, SKRect source, SKRect target, ImageBorders b)
    {
        // Endpoints are deliberately included, even for zero borders. A single
        // division at the beginning is an invalid native lattice; Skia would
        // silently fall back to the *entire* texture. [L,R] means all stretchy.
        var xs=_latticeX??=new int[2];
        var ys=_latticeY??=new int[2];
        xs[0]=(int)source.Left+b.Left;xs[1]=(int)source.Right-b.Right;
        ys[0]=(int)source.Top+b.Top;ys[1]=(int)source.Bottom-b.Bottom;
        var lattice=new SKLattice { XDivs=xs, YDivs=ys,
            Bounds=new((int)source.Left,(int)source.Top,(int)source.Right,(int)source.Bottom) };
        canvas.DrawImageLattice(image,lattice,target,SKFilterMode.Linear);
    }

    private void DrawNineSlice(SKCanvas canvas, SKImage image, SKRect source, SKRect target, ImageBorders b)
    {
        // Choose a common scale so even undersized elements keep corner proportions.
        // The lattice is defined in source pixels, so scale local coordinates to DIP.
        double scale=1d/b.PixelsPerDip;
        double horizontal=(double)b.Left+b.Right, vertical=(double)b.Top+b.Bottom;
        if (horizontal>0) scale=Math.Min(scale,target.Width/horizontal);
        if (vertical>0) scale=Math.Min(scale,target.Height/vertical);
        if (horizontal==0 && vertical==0 || target.Width/scale>float.MaxValue || target.Height/scale>float.MaxValue)
        {
            DrawLattice(canvas,image,source,target,default);
            return;
        }
        int saved=canvas.Save();
        try
        {
            canvas.Translate(target.Left,target.Top);
            canvas.Scale((float)scale);
            DrawLattice(canvas,image,source,SKRect.Create(0,0,(float)(target.Width/scale),(float)(target.Height/scale)),b);
        }
        finally { canvas.RestoreToCount(saved); }
    }
}
