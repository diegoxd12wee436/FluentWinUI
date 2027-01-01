using FluentWinUI.Core;
using SkiaSharp;
namespace FluentWinUI.TextPresets;

internal sealed partial class AnimatedRun
{
    void Render(SKCanvas c, float t)
    {
        float q = Ease(t), tail = 1-q, em = (float)look.Size, mid = height/2, right = left+length;
        float floor = Math.Min(height-1, mid + em*.39f);
        var accent = palette![ThemeColor.AccentText];
        var hi = new SKColor(accent.Red,accent.Green,accent.Blue);
        switch (effect)
        {
            case TextMotion.Typewriter:
                if (cellSafe) Part(c,final,0,edges[(int)(t*(edges.Length-1))],0,height);
                else Pic(c, final, q); // One intact shaped unit, never a broken surrogate/ligature.
                break;
            case TextMotion.MaskRise:
                Part(c,final,0,width,0,height*q,dy:em*.7f*tail,alpha:q); break;
            case TextMotion.ScrambleDecode:
                if (cellSafe && label.Length <= 64) Pic(c, Alternate(Math.Min(23,(int)(t*24)),true));
                else Pic(c,final,q);
                break;
            case TextMotion.GradientFlow:
            {
                // Paint the moving gradient inside the native alpha mask, not over the component background.
                Pic(c,final);
                int save = c.SaveLayer();
                try {
                    Pic(c,final); var p = Paint;
                    gradient ??= SKShader.CreateLinearGradient(new SKPoint(0,0),new SKPoint(Math.Max(em,length),0),
                        [new SKColor(39,199,183),new SKColor(152,90,235),new SKColor(253,158,75),new SKColor(39,199,183)],
                        null,SKShaderTileMode.Repeat);
                    p.Color = SKColors.White; p.Shader = gradient; p.BlendMode = SKBlendMode.SrcIn;
                    try {
                        c.Translate(q*length,0); c.DrawRect(-q*length,0,width,height,p);
                    } finally { p.Shader = null; p.BlendMode = SKBlendMode.SrcOver; }
                    if (t>.72f) { p.BlendMode=SKBlendMode.DstOut; p.Color=SKColors.White.WithAlpha(A((t-.72f)/.28f));
                        try { c.DrawRect(-q*length,0,width,height,p); } finally { p.BlendMode=SKBlendMode.SrcOver; } }
                } finally { c.RestoreToCount(save); }
                break;
            }
            case TextMotion.WordStagger:
                for(int i=0;i<words.Length;i++){
                    var (x0,x1)=words[i]; float p=Ease((t-.48f*i/Math.Max(1,words.Length-1))/.52f);
                    Part(c,final,x0,x1,0,height,dy:em*.42f*(1-p),alpha:p);
                } break;
            case TextMotion.BlurIn:
            {
                int n=(int)MathF.Round(tail*8); blur??=new SKImageFilter?[9];
                var f=n==0?null:(blur[n]??=SKImageFilter.CreateBlur(n*.5f,n*.5f)); Pic(c,final,.15f+.85f*q,filter:f);break;
            }
            case TextMotion.LetterBounce:
            case TextMotion.TrackingExpand:
            case TextMotion.Wave:
            case TextMotion.LetterFlip:
            {
                int count=edges.Length-1;
                for(int i=0;i<count;i++){
                    float phase=(float)i/Math.Max(1,count-1), p=Sat((t-phase*.34f)/.66f);
                    float dx=0,dy=0,sy=1,sx=1,a=1;
                    switch(effect){
                        case TextMotion.LetterBounce: dy=(1-p)*em*.48f-em*.4f*Sin(p*2)*(1-p); a=Ease(p);break;
                        case TextMotion.TrackingExpand:
                            if(cellSafe) dx=((count-1)*.5f-i)*Math.Min(4,em*.12f)*tail;
                            else sx=.85f+.15f*q;
                            break;
                        case TextMotion.Wave: dy=em*.22f*Sin(2*t-phase*1.4f)*Sin(t);break;
                        case TextMotion.LetterFlip: sy=MathF.Cos((1-p)*MathF.PI*.83f); a=.2f+.8f*Ease(p);break;
                    }
                    Part(c,final,edges[i],edges[i+1],0,height,dx,dy,sx,sy,a);
                } break;
            }
            case TextMotion.MarkerHighlight:
                Fill(c,left,mid-em*.42f,left+length*Ease(t/.66f),mid+em*.45f,hi.WithAlpha(A(.34f*(1-Ease((t-.68f)/.32f)))));
                Pic(c,final);break;
            case TextMotion.NumberCountUp:
                Pic(c,Alternate(Math.Min(59,(int)(q*60)),false));break;
            case TextMotion.RotatingWord:
            {
                float p=Ease(t);
                Part(c,old,0,width,0,height,dy:-em*.6f*p,sy:1-p,alpha:1-p);
                Part(c,final,0,width,0,height,dy:em*.55f*(1-p),sy:p,alpha:p);break;
            }
            case TextMotion.OutlineToFill:
            {
                // 8 translated native masks yield an ink outline, including ligatures and colored glyphs.
                int save=c.SaveLayer();
                try {
                    float r=Math.Max(.7f,Math.Min(2,em*.045f))*tail;
                    for(int i=0;i<8;i++){float angle=i*MathF.PI/4;
                        Part(c,final,0,width,0,height,MathF.Cos(angle)*r,MathF.Sin(angle)*r);}
                    var p=Paint;p.Color=SKColors.White;p.BlendMode=SKBlendMode.DstOut;
                    try{c.DrawPicture(final!,p);}finally{p.BlendMode=SKBlendMode.SrcOver;}
                }finally{c.RestoreToCount(save);}
                Pic(c,final,Ease((t-.22f)/.78f));break;
            }
            case TextMotion.RgbGlitch:
            {
                red??=SKColorFilter.CreateBlendMode(new SKColor(245,65,127),SKBlendMode.SrcIn);
                blue??=SKColorFilter.CreateBlendMode(new SKColor(12,197,210),SKBlendMode.SrcIn);
                float d=em*.16f*tail;
                Part(c,final,0,width,0,height,dx:-d,alpha:.70f*tail,tint:blue);
                Part(c,final,0,width,0,height,dx:d,alpha:.70f*tail,tint:red);
                Part(c,final,0,width,0,mid,dx:-d*.5f);
                Part(c,final,0,width,mid,height,dx:d*.5f);break;
            }
            case TextMotion.SquiggleUnderline:
            {
                Pic(c,final); int seg=Math.Clamp((int)(length/3),2,160);
                float reveal=Ease(t/.5f), a=1-Ease((t-.7f)/.3f), y=Math.Min(height-2,floor+em*.10f);
                var b=Paint; b.StrokeWidth=Math.Max(1,em*.06f); b.Color=hi.WithAlpha(A(a)); b.StrokeCap=SKStrokeCap.Round;
                float px=left,py=y;
                for(int i=1;i<=seg;i++){float u=(float)i/seg;
                    float x=left+length*reveal*u, yy=y+MathF.Sin((x-left)/(Math.Max(1,em*.09f)))*Math.Min(2,em*.055f);
                    c.DrawLine(px,py,x,yy,b); px=x;py=yy;}
                break;
            }
            case TextMotion.Extrude3D:
                shadow??=SKColorFilter.CreateBlendMode(new SKColor(86,81,165),SKBlendMode.SrcIn);
                for(int i=6;i>0;i--) Part(c,final,0,width,0,height,dx:i*em*.023f*tail,dy:i*em*.032f*tail,alpha:.66f*tail,tint:shadow);
                Pic(c,final);break;
            case TextMotion.ZoomPunch:
            {
                float s=.64f+.36f*q+.30f*Sin(t)*Sin(t);
                Part(c,final,0,width,0,height,sx:s,sy:s,alpha:Math.Min(1,.6f+q));break;
            }
            case TextMotion.StrikeReplace:
            {
                float swap=Ease((t-.48f)/.52f); Pic(c,old,1-swap);
                var target=old is null?final:old;
                if(old is null) Pic(c,target,.48f*(1-swap));
                float span=old is null?length:oldLength, start=old is null?left:oldLeft;
                Fill(c,start,mid-em*.045f,start+span*Ease(t/.48f),mid+em*.025f,hi.WithAlpha(A(1-swap)));
                Part(c,final,0,width,0,height,dy:em*.23f*(1-swap),alpha:swap);break;
            }
            case TextMotion.SplitHalves:
            {
                float d=Math.Min(width*.30f,em*.76f)*tail;
                Part(c,final,0,width,0,mid,dx:-d);
                Part(c,final,0,width,mid,height,dx:d);break;
            }
        }
    }
    float oldLength, oldLeft;
}

