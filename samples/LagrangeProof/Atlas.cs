using SkiaSharp;

/// <summary>Small, authored 224x96 PNG; generated once, no per-frame asset construction.</summary>
internal static class Atlas
{
    public static string Generate(string path)
    {
        using var surface=SKSurface.Create(new SKImageInfo(224,96,SKColorType.Rgba8888,SKAlphaType.Premul));
        var c=surface.Canvas;c.Clear(SKColors.Transparent);
        using var p=new SKPaint{IsAntialias=true,StrokeWidth=1};
        void Box(float x,float y,float w,float h,string color){p.Style=SKPaintStyle.Fill;p.Color=SKColor.Parse(color);c.DrawRect(x,y,w,h,p);}
        void Line(float x,float y,float xx,float yy,string color,float width=1)
        {p.Style=SKPaintStyle.Stroke;p.Color=SKColor.Parse(color);p.StrokeWidth=width;c.DrawLine(x,y,xx,yy,p);}
        // Nine-slice transparent center: hairline, reinforced brass corners.
        p.Style=SKPaintStyle.Stroke;p.Color=SKColor.Parse("3D5963");p.StrokeWidth=1;
        c.DrawRect(.5f,.5f,95,95,p);
        foreach(int x in new[]{3,93})foreach(int y in new[]{3,93})
        {
            int dx=x<40?1:-1,dy=y<40?1:-1;
            Line(x,y,x+dx*10,y,"DBAE69",2);Line(x,y,x,y+dy*10,"DBAE69",2);
        }
        // Refraction crystal, relay, sample and socket. Fully original geometry.
        void Poly(string color,float[] pts)
        {using var builder=new SKPathBuilder();builder.MoveTo(pts[0],pts[1]);for(int i=2;i<pts.Length;i+=2)builder.LineTo(pts[i],pts[i+1]);builder.Close();
            using var polygon=builder.Detach();p.Style=SKPaintStyle.Fill;p.Color=SKColor.Parse(color);c.DrawPath(polygon,p);}
        Poly("9AE9DC",[112,1,124,9,124,23,112,31,100,23,100,9]);
        Poly("3A99A6",[112,1,124,9,112,17,100,9]);
        Poly("529DAC",[112,17,124,23,112,31]);
        Line(112,17,112,31,"EBFFFF",.8f);
        Box(132,7,24,19,"506D78");Box(136,4,16,20,"9BBFBC");Box(137,8,14,8,"1F3C47");
        Line(136,26,136,30,"D9B377",2);Line(151,26,151,30,"D9B377",2);
        Box(165,8,22,18,"A88F66");Box(167,5,18,6,"E3BD7A");Box(169,12,14,10,"705C48");Box(172,15,8,3,"F1DCB4");
        p.Color=SKColor.Parse("AFD0CC");p.Style=SKPaintStyle.Stroke;p.StrokeWidth=1.5f;c.DrawRoundRect(SKRect.Create(197,5,22,22),4,4,p);
        Line(202,16,214,16,"AFD0CC",1.5f);Line(208,10,208,22,"AFD0CC",1.5f);
        using var img=surface.Snapshot();using var data=img.Encode(SKEncodedImageFormat.Png,100);
        File.WriteAllBytes(path,data.ToArray());return path;
    }
}
