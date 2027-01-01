using SkiaSharp;

namespace FluentWinUI.Presets;

/// <summary>Original interpretations. Type presets deform the whole page, so a title-only page gives a type reveal.</summary>
public enum PageMotion { CurvedWipe, TornPaper, BlockWipe, GradientMelt, LabelCurtain, PanelSlide, ImageSlide, StretchType, SoftWipe, LiquidType }

/// <summary>Reusable compositor. Images are borrowed; coordinates are local DIPs. UI thread only.</summary>
public sealed class PagePainter : IDisposable
{
    readonly SKPaint paint = new() { IsAntialias = true };
    readonly SKPathBuilder pathBuilder = new();
    SKFont? captionFont;
    static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.None);
    bool disposed;

    public void Draw(SKCanvas canvas, SKImage before, SKImage after, float width, float height, PageMotion motion, float progress, string? label=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(canvas); ArgumentNullException.ThrowIfNull(before); ArgumentNullException.ThrowIfNull(after);
        if (!Enum.IsDefined(motion) || !float.IsFinite(progress)) throw new ArgumentOutOfRangeException();
        if (!float.IsFinite(width) || !float.IsFinite(height) || width < 0 || height < 0) throw new ArgumentOutOfRangeException();
        if(width == 0 || height == 0) return;
        float w=width, h=height, t=Math.Clamp(progress,0,1);
        var full = new SKRect(0,0,w,h);
        int save=canvas.Save();
        try
        {
            canvas.ClipRect(full);
            void Image(SKImage image, SKRect dst, float opacity=1)
            {
                byte a=(byte)Math.Clamp((int)Math.Round(opacity*255),0,255);
                // Compositing isolated page pixels (including transparent holes) must not resurrect the outgoing page.
                if(ReferenceEquals(image,after) && t>0 && t<1 && motion!=PageMotion.PanelSlide)
                {
                    if(a<255){paint.BlendMode=SKBlendMode.DstOut;paint.Color=SKColors.White.WithAlpha(a);canvas.DrawRect(dst,paint);}
                    paint.BlendMode=a==255?SKBlendMode.Src:SKBlendMode.Plus;
                }else paint.BlendMode=SKBlendMode.SrcOver;
                paint.Color = SKColors.White.WithAlpha(a);
                canvas.DrawImage(image,dst,Sampling,paint);
            }
            void Region(SKRect rect, SKRect dest, float alpha=1)
            {
                if(rect.Width<=0 || rect.Height<=0 || alpha<=0) return;
                int s=canvas.Save(); try { canvas.ClipRect(rect); Image(after,dest,alpha); } finally { canvas.RestoreToCount(s); }
            }
            if(t<=0 || t>=1) { Image(t==0?before:after,full); return; }
            // Save one bounded transparent layer so replacing a destination pixel never clears the caller surface.
            canvas.SaveLayer(full,null);
            float p=t*t*(3-2*t), wave=MathF.Sin(MathF.PI*p);
            if(motion!=PageMotion.PanelSlide) Image(before,full);
            switch(motion)
            {
                case PageMotion.PanelSlide:
                    // Slide two surfaces across the same boundary; clear the original backdrop first.

                    Image(before,new(-w*p,0,w*(1-p),h)); Image(after,new(w*(1-p),0,w*(2-p),h)); break;
                case PageMotion.ImageSlide:
                    Region(new(0,h*(1-p),w,h),new(-w*.07f*(1-p),h*.35f*(1-p),w*(1+.07f*(1-p)),h*(1+.35f*(1-p)))); break;
                case PageMotion.StretchType:
                    Image(after,new(w*(1-p)/2,-h*.08f*wave,w*(1+p)/2,h*(1+.08f*wave)),Math.Min(1,p*2)); break;
                case PageMotion.LiquidType:
                    for(int i=0;i<32;i++)
                    {
                        float y=h*i/32f, end=h*(i+1)/32f;
                        float dx=.115f*w*wave*MathF.Sin((float)i/32*9 + p*5);
                        Region(new(0,y,w,end),new(dx-w*.12f*wave,0,w+dx+w*.12f*wave,h),p);
                    }
                    break;
                case PageMotion.BlockWipe:
                    for(int row=0;row<5;row++) for(int col=0;col<8;col++)
                    {
                        int order=(col*7+row*11)%17;
                        float reveal=Math.Clamp((p*1.55f-order/16f*.55f),0,1);
                        Region(new(w*col/8,h*row/5,w*(col+reveal)/8,h*(row+1)/5),full);
                    }
                    break;
                case PageMotion.LabelCurtain:
                    for(int i=0;i<6;i++)
                    {
                        float local=Math.Clamp(p*1.24f-i*.048f,0,1), a=h*i/6f,b=h*(i+1)/6f;
                        var band=i%2==0?new SKRect(0,a,w*local,b):new SKRect(w*(1-local),a,w,b);
                        Region(band,full);
                        if(!string.IsNullOrWhiteSpace(label) && local>0 && local<1)
                        {
                            int localSave=canvas.Save();try{
                                canvas.ClipRect(band);
                                captionFont??=CreateCaptionFont();captionFont.Size=Math.Clamp((b-a)*.33f,10,32);
                                paint.BlendMode=SKBlendMode.SrcOver;paint.Color=new(25,33,42,(byte)(215*wave));
                                float x=i%2==0?band.Right-8:band.Left+8;
                                canvas.DrawText(label,x,(a+b)/2+captionFont.Size*.3f,i%2==0?SKTextAlign.Right:SKTextAlign.Left,captionFont,paint);
                            }finally{canvas.RestoreToCount(localSave);}
                        }
                    }
                    break;
                case PageMotion.SoftWipe:
                    float edge=w*(p*1.2f-.1f), feather=w*.10f;
                    Region(new(0,0,edge-feather,h),full);
                    for(int i=0;i<24;i++) Region(new(edge-feather+2*feather*i/24,0,edge-feather+2*feather*(i+1)/24,h),full,1-(i+.5f)/24);
                    break;
                case PageMotion.GradientMelt:
                    for(int i=0;i<40;i++)
                    {
                        float x0=w*i/40,x1=w*(i+1)/40;
                        float e=h*(p+.16f*wave*MathF.Sin(i*.24f+.6f)+.055f*wave*MathF.Sin(i*.90f)),f=h*.10f*wave;
                        Region(new(x0,0,x1,e-f),full);
                        for(int band=0;band<8;band++) Region(new(x0,e-f+2*f*band/8,x1,e-f+2*f*(band+1)/8),full,1-(band+.5f)/8);
                    }
                    break;
                case PageMotion.TornPaper:
                case PageMotion.CurvedWipe:
                    pathBuilder.Reset(); pathBuilder.MoveTo(-2,-2); pathBuilder.LineTo(w*p,-2);
                    if(motion==PageMotion.CurvedWipe)
                        pathBuilder.CubicTo(w*(p+.34f*wave),h*.27f,w*(p-.19f*wave),h*.72f,w*p,h+2);
                    else for(int i=1;i<=28;i++)
                    {
                        float offset=((i*37%19)/18f-.5f)*.125f*wave;
                        pathBuilder.LineTo(w*(p+offset),h*i/28f+1);
                    }
                    pathBuilder.LineTo(-2,h+2); pathBuilder.Close(); 
                    using(var clip=pathBuilder.Detach()) { canvas.ClipPath(clip, SKClipOperation.Intersect,true); Image(after,full); }
                    break;
            }
        } finally { canvas.RestoreToCount(save); }
    }

    static SKFont CreateCaptionFont()
    {
        foreach(var name in new[]{"Segoe UI","Liberation Sans","DejaVu Sans"})
        {
            using var face=SKTypeface.FromFamilyName(name);
            if(face==null)continue;var font=new SKFont(face,16);
            if(font.MeasureText("W")>0)return font;font.Dispose();
        }
        return new SKFont(SKTypeface.Default,16);
    }
    public void Dispose() { if(disposed)return; disposed=true; paint.Dispose(); pathBuilder.Dispose();captionFont?.Dispose(); }
}
