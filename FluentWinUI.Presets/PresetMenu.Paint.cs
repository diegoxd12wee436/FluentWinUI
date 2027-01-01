using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
namespace FluentWinUI.Presets;

public sealed partial class PresetMenu
{
    SKPaint? ink;
    SKPaint Ink(SkiaDrawingContext c,byte alpha=255)
    {
        var p=ink??=new(){IsAntialias=true,StrokeCap=SKStrokeCap.Round};
        var color=c.Palette[ThemeColor.AccentText];p.Color=new(color.Red,color.Green,color.Blue,alpha);p.StrokeWidth=2.5f;return p;
    }
    void PaintHandle(SkiaDrawingContext c)
    {
        if(detached||c.Width<80)return;
        var p=Ink(c);float x=20,y=c.Height/2,t=opening;
        if(Pattern==MenuMotion.KebabPop)
        {
            for(int i=-1;i<=1;i++)c.Canvas.DrawCircle(x+i*5*t,y+i*5*(1-t),2,p);
            return;
        }
        c.Canvas.DrawLine(x-7,y-5-2*t,x+7,y-5+12*t,p);
        if(t<.99f){p=Ink(c,(byte)(255*(1-t)));c.Canvas.DrawLine(x-7,y,x+7,y,p);}
        p=Ink(c);c.Canvas.DrawLine(x-7,y+5+2*t,x+7,y+5-12*t,p);
    }
    void PaintOption(SkiaDrawingContext c,int i)
    {
        if(detached || c.Width<=0 || c.Height<=0)return;
        float w=c.Width,h=c.Height,t=progress,e=t*t*(3-2*t),pulse=MathF.Sin(MathF.PI*t);
        float sel=i==selected?1-(previous==selected?0:1-e):i==previous?1-e:0;
        var p=Ink(c);var cn=c.Canvas;
        void Pill(float x,float y,float ww,float hh,byte alpha)
        {if(ww<=0||hh<=0)return;cn.DrawRoundRect(new(x,y,x+ww,y+hh),hh/2,hh/2,Ink(c,alpha));}
        switch(Pattern)
        {
            case MenuMotion.BubbleTabBar:
                float bubble=(previous<0?selected:previous)+(selected-(previous<0?selected:previous))*e;
                float bx=(bubble-i)*w; if(bx<w && bx+w>0)Pill(bx+1,2,w-2,h-4,82);break;
            case MenuMotion.LabelTabExpand:
                if(sel>0)Pill(w*.08f,h-5,w*.84f*sel,3,(byte)(220*sel));break;
            case MenuMotion.WormPagination:
                cn.DrawCircle(w*.5f,h-7,2,Ink(c,70));
                int oldIndex=previous<0?selected:previous;
                float tail=oldIndex+(selected-oldIndex)*(e*e),head=oldIndex+(selected-oldIndex)*(1-(1-e)*(1-e));
                float left=(.5f+Math.Min(tail,head)-i)*w,right=(.5f+Math.Max(tail,head)-i)*w;
                if(right+4>0&&left-4<w)Pill(left-4,h-10,right-left+8,6,230);break;
            case MenuMotion.BouncyTabIcons:
                cn.DrawCircle(Math.Min(w*.15f,18),h*.60f-(i==selected?pulse*7:0),3+2*sel,p);break;
            case MenuMotion.SideRailMarker:
                Pill(3,h*(1-sel)*.48f+3,4,(h-6)*sel,245);break;
            case MenuMotion.DockMagnify:
                float d=hover<0?0:Math.Max(0,1-Math.Abs(i-hover)*.52f);
                float old=previous<0?0:Math.Max(0,1-Math.Abs(i-previous)*.52f);
                float magnify=old+(d-old)*e;cn.DrawCircle(w*.5f,h-8,2+5*magnify,Ink(c,(byte)(100+135*magnify)));break;
            case MenuMotion.FlipMenu3D:
                // Perspective projection of each whole row about its top hinge, in local DIPs.
                // Semantic label and native keyboard activation remain on the Fluent button.
                float a=(1-opening)*1.32f,k=MathF.Sin(a)/Math.Max(220,Math.Max(w,h)*1.5f);
                var transform=new SKMatrix {ScaleX=1,SkewX=w*.5f*k,ScaleY=MathF.Cos(a),Persp1=k,Persp2=1};
                int save=cn.Save();
                try{
                    cn.Concat(transform);
                    var bg=c.Palette[ThemeColor.Button];p.Color=new(bg.Red,bg.Green,bg.Blue);cn.DrawRoundRect(new(0,0,w,h),9,9,p);
                    if(opening<.999f){var fg=c.Foreground;c.DrawLabel(entries[i].Label,12,h/2+4.5f,14,new SKColor(fg.Red,fg.Green,fg.Blue,fg.Alpha));}
                }finally{cn.RestoreToCount(save);}break;
            case MenuMotion.RadialMenu:
                if(opening<1)cn.DrawCircle(w/2,h/2,Math.Max(1,opening*w*.46f),Ink(c,(byte)(75*(1-opening))));break;
            case MenuMotion.CascadeDropdown:
                float cascade=Math.Clamp(opening*1.5f-Math.Min(i,6)*.07f,0,1);Pill(0,h-3,w*cascade,2,120);break;
            case MenuMotion.BottomSheetMenu:
                if(i==0)Pill(w*.43f,3,w*.14f,3,190);break;
            case MenuMotion.SidebarCollapse:
                Pill(2,3,3,(h-6)*opening,190);break;
            case MenuMotion.BreadcrumbExpand:
                if(i>0){float x=8;cn.DrawLine(x,15,x+4,20,p);cn.DrawLine(x+4,20,x,25,p);}break;
            case MenuMotion.ChipScroller: case MenuMotion.SwipeTabs:
                Pill(w*.12f*(1-e),h-4,w*(i==selected?.8f:.18f),2,160);break;
            case MenuMotion.KebabPop:
                if(progress<1)cn.DrawCircle(13,h/2,2+3*pulse,p);break;
            case MenuMotion.CommandPalette:
                if(c.IsFocused)Pill(2,6,3,h-12,215);break;
            case MenuMotion.DrillDownMenu:
                if(branches.Contains(i)){cn.DrawLine(w-12,h/2-3,w-8,h/2,p);cn.DrawLine(w-8,h/2,w-12,h/2+3,p);}break;
            case MenuMotion.HideOnScrollBar:
                Pill(0,h-3,w*opening,2,200);break;
            case MenuMotion.ContextMenu:
                if(c.IsHovered||c.IsFocused)Pill(3,5,3,h-10,235);break;
            case MenuMotion.HamburgerToX:
                if(i==selected)Pill(3,6,3,h-12,230);break;
        }
    }
}
