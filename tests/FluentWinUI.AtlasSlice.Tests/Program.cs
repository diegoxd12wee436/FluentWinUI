using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;
using System.Reflection;

const int atlasW=64,atlasH=48, left=6,top=5,right=9,bottom=7,regionX=4,regionY=3,regionW=36,regionH=30;
var gray=new byte[]{40,62,84,106,128,150,172,194,216};
int checks=0, failures=0;
void Need(bool ok,string caption)
{
    checks++;
    if(!ok){failures++;if(failures<=20)Console.WriteLine("FAIL "+caption);}
}
string TestFolder=Directory.CreateTempSubdirectory("FW-AtlasSlice").FullName;
string atlas=Path.Combine(TestFolder,"atlas.png");
string missing=Path.Combine(TestFolder,"future.png");
string svg=Path.Combine(TestFolder,"vector.svg");
string badOrientation=Path.Combine(TestFolder,"rotated.jpg");
string wide=Path.Combine(TestFolder,"wide.png");
void Write(string path,SKBitmap b){using var encoded=b.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(path,encoded.ToArray());}
using var renderer=new SkiaRenderer();
try
{
    // Three by three tiles over adversarial magenta padding and another green sprite.
    using(var b=new SKBitmap(atlasW,atlasH))
    {
        b.Erase(SKColors.Magenta);
        for(int y=0;y<regionH;y++)
        for(int x=0;x<regionW;x++)
        {
            int col=x<left?0:x>=regionW-right?2:1,row=y<top?0:y>=regionH-bottom?2:1;
            byte c=gray[row*3+col]; b.SetPixel(regionX+x,regionY+y,new(c,c,c));
        }
        for(int y=34;y<44;y++)for(int x=44;x<54;x++)b.SetPixel(x,y,SKColors.Lime);
        Write(atlas,b);
        using var jpeg=b.Encode(SKEncodedImageFormat.Jpeg,100);
        byte[] raw=jpeg.ToArray();
        byte[] exif=[0xff,0xe1,0,0x22,0x45,0x78,0x69,0x66,0,0,0x49,0x49,0x2a,0,8,0,0,0,1,0,0x12,1,3,0,1,0,0,0,6,0,0,0,0,0,0,0];
        File.WriteAllBytes(badOrientation,[..raw.AsSpan(0,2),..exif,..raw.AsSpan(2)]);
    }
    File.WriteAllText(svg,"""<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><rect width="16" height="16" fill="#00ff00"/></svg>""");
    using(var b=new SKBitmap(4097,8)){ b.Erase(SKColors.Lime); Write(wide,b); }
    using var gl=args.Contains("--gl")?new GlContext():null;
    if(gl is not null)Console.WriteLine("OpenGL software device: "+gl.Device);
    RenderScene Scene(FluentElement panel)
    {
        var scene=new RenderScene();scene.Mount(Panel("test-surface").Size(200,180).Overlay().Child(panel));scene.Arrange(200,180,renderer);return scene;
    }
    SKBitmap Render(RenderScene scene,float dpi=1)
    {
        var info=new SKImageInfo((int)(200*dpi),(int)(180*dpi),SKColorType.Rgba8888,SKAlphaType.Premul);
        using var surface=gl is null ? SKSurface.Create(info) : SKSurface.Create(gl.Context,false,info);
        var canvas=surface.Canvas;
        canvas.Clear(SKColors.Transparent); canvas.Scale(dpi);
        var count=canvas.SaveCount;renderer.Draw(canvas,scene);Need(count==canvas.SaveCount,"balanced clips");
        var bmp=new SKBitmap(info);
        Need(surface.ReadPixels(info,bmp.GetPixels(),bmp.RowBytes,0,0),"surface readback");
        return bmp;
    }
    FluentElement Sprite(string id="frame")=>Image(atlas,ImageFit.Stretch,id).Atlas(regionX,regionY,regionW,regionH);
    SKColor ColorAt(SKBitmap b,float dpi, float x,float y)=>b.GetPixel((int)(x*dpi),(int)(y*dpi));
    int pure=0;
    foreach(var dpi in new[]{1f,1.25f,1.5f,2f})
    foreach(var density in new[]{1d,2d})
    foreach(var (w,h) in new[]{(112f,82f),(11f,9f),(12f,70f),(84f,10f)})
    {
        var element=Sprite().NineSlice(left,top,right,bottom,density).Size(w,h).Place(left:6.25,top:7.5);
        var scene=Scene(element); using var image=Render(scene,dpi);
        var box=scene.Boxes[1].Bounds;
        double factor=Math.Min(1/density,Math.Min(w/(left+right),h/(top+bottom)));
        double x1=box.X+left*factor,x2=box.Right-right*factor,y1=box.Y+top*factor,y2=box.Bottom-bottom*factor;
        for(int y=0;y<image.Height;y++)
        for(int x=0;x<image.Width;x++)
        {
            var c=image.GetPixel(x,y); double lx=(x+.5)/dpi,ly=(y+.5)/dpi;
            if(lx<=box.X+1/dpi || lx>=box.Right-1/dpi || ly<=box.Y+1/dpi || ly>=box.Bottom-1/dpi)continue;
            // Ignore a half-physical-pixel uncertainty at a fractional division, never the interiors.
            if(Math.Abs(lx-x1)<.55/dpi || Math.Abs(lx-x2)<.55/dpi || Math.Abs(ly-y1)<.55/dpi || Math.Abs(ly-y2)<.55/dpi)continue;
            int i=(ly<y1?0:ly>=y2?2:1)*3+(lx<x1?0:lx>=x2?2:1);
            byte v=gray[i];Need(c.Alpha==255 && Math.Abs(c.Red-v)<=1 && c.Red==c.Green && c.Green==c.Blue,
                $"nine slice density {density} dpi {dpi} size {w}x{h} at {x},{y} expected {v} got {c}");pure++;
        }
    }
    Console.WriteLine($"Nine-slice: {pure} fixed-corner/core/edge pixel checks; 32 frames.");
    // Atlas region uniform green: stretching by very different factors never samples hostile neighbors.
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
    foreach(var fit in Enum.GetValues<ImageFit>())
    {
        var scene=Scene(Image(atlas,fit).Atlas(44,34,10,10).Size(140,75).Place(left:7.375,top:9.625));
        using var image=Render(scene,dpi);
        var box=scene.Boxes[1].Bounds;
        float minX=fit==ImageFit.Contain?box.X+(box.Width-box.Height)/2:box.X;
        float maxX=fit==ImageFit.Contain?minX+box.Height:box.Right;
        // Examine all fully interior centers, right up to a fraction of a source texel.
        for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++)
        {
            float lx=(x+.5f)/dpi,ly=(y+.5f)/dpi;
            if(lx<minX+1/dpi||lx>maxX-1/dpi||ly<box.Y+1/dpi||ly>box.Bottom-1/dpi)continue;
            Need(image.GetPixel(x,y)==SKColors.Lime,"uniform sprite: no magenta bleeding or wrong region");
        }
    }
    // Zero margins and one-texel sprites must not trigger a silent whole-atlas fallback.
    foreach(var panel in new[]{
        Image(atlas,ImageFit.Stretch).Atlas(44,34,1,1).Size(70),
        Image(atlas,ImageFit.Stretch).Atlas(44,34,10,1).NineSlice(0).Size(70),
        Image(atlas,ImageFit.Stretch).Atlas(44,34,10,10).NineSlice(0,2,3,0).Size(70),
        Image(atlas,ImageFit.Stretch).Atlas(44,34,10,10).NineSlice(2,0,0,3).Size(70)})
    {
        using var b=Render(Scene(panel),1.25f);
        for(int y=2;y<86;y++)for(int x=2;x<86;x++)Need(b.GetPixel(x,y)==SKColors.Lime,"zero border / one texel sprite");
    }
    // Rounded clip, nonrectangular group clip and projected pointer geometry all still apply.
    int visible=0;
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
    foreach(bool tilted in new[]{false,true})
    {
        var element=Sprite("active").NineSlice(left,top,right,bottom).Size(90,68).BorderRadius(12).OnClick(()=>{});
        var root=Panel("root").Size(90,68).Mask(GroupMask.Diamond).Place(left:22,top:18).Child(element);
        if(tilted)root.Rotate(x:-10,y:32).Perspective(260);
        var scene=Scene(root);using var image=Render(scene,dpi);
        for(int y=3;y<image.Height-3;y+=4)
        for(int x=3;x<image.Width-3;x+=4)
        {
            var c=image.GetPixel(x,y);
            if(c.Alpha>0&&c.Alpha<255||c.Alpha!=image.GetPixel(x+2,y).Alpha||c.Alpha!=image.GetPixel(x-2,y).Alpha||
                c.Alpha!=image.GetPixel(x,y+2).Alpha||c.Alpha!=image.GetPixel(x,y-2).Alpha)continue;
            scene.MovePointer((x+.5f)/dpi,(y+.5f)/dpi,false);
            // Parent diamond has no rounded corner; it wholly covers the child's clipped outline at its tips.
            if(c.Alpha==255){Need(scene.Hovered?.Id=="active","painted projected mask is interactive");visible++;}
            if(c.Alpha==0)Need(scene.Hovered is null||!tilted&&x<5,"transparent masked sample cannot click");
            Need(c.Alpha==0||c.Red==c.Green&&c.Green==c.Blue,"no projected atlas bleeding");
        }
    }
    Need(visible>500,"meaningful projection proof");
    renderer.TrimImageCache(0,TimeSpan.Zero);
    // Many different sprites and sizes share one full immutable atlas, not one texture per region.
    var grid=Panel("grid").Size(200,180).Overlay();
    for(int i=0;i<80;i++)
    {
        var sprite=Image(atlas,ImageFit.Stretch).Atlas(i%8+1,i%5+1,20,20)
            .Size(25+i%7,19+i%5).Place(left:i%8*20,top:i/8*16);
        grid.Child(i%2==0?sprite.NineSlice(3):sprite);
    }
    var crowded=Scene(grid);
    using(var image=Render(crowded)){}
    Need(renderer.RasterImageCacheBytes==atlasW*atlasH*4,"80 sprites, one decoded raster");
    using(var bitmap=new SKBitmap(200,180))
    using(var c=new SKCanvas(bitmap))
    {
        for(int i=0;i<256;i++)renderer.Draw(c,crowded);
        long allocated = 0;
        for(int batch=0;batch<3;batch++)
        {
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<512;i++)renderer.Draw(c,crowded);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            Console.WriteLine($"Warm batch {batch}: {bytes} B");
            if(batch>0)allocated+=bytes;
        }
        Console.WriteLine($"Warm atlas/nine-slice: {allocated} managed B/(2 x 512 stable frames) x80 sprites; decoded bytes {renderer.RasterImageCacheBytes}.");
        Need(allocated==0,"no per-frame managed allocations");
    }
    // Failed source mode is isolated from ordinary thumbnail; bad ROI neither paints nor poisons another sprite.
    foreach(var invalid in new[]{
        Image(atlas).Atlas(63,47,4,4),Sprite().NineSlice(int.MaxValue),Image(svg).Atlas(0,0,8,8),
        Image(badOrientation).NineSlice(1),Image(wide).NineSlice(1)})
    {
        using var image=Render(Scene(invalid.Size(50,50)));
        Need(ColorAt(image,1,25,25).Alpha==0,"invalid exact source paints no image");
    }
    foreach(string file in new[]{atlas,wide,svg,badOrientation})
    {
        using var image=Render(Scene(Image(file,ImageFit.Stretch).Size(50,50)));
        Need(ColorAt(image,1,25,25).Alpha==255,"ordinary image remains usable");
    }
    // Image builder snapshots and invalidation including after an unavailable source was cached.
    var reusable=Image(atlas,ImageFit.Stretch).Atlas(44,34,10,10).Size(40);
    var original=Scene(reusable);reusable.Atlas(regionX,regionY,regionW,regionH);var next=Scene(reusable);
    using(var image=Render(original))Need(ColorAt(image,1,20,20)==SKColors.Lime,"snapshot unchanged after mutation");
    using(var image=Render(next))Need(ColorAt(image,1,20,20).Red==ColorAt(image,1,20,20).Green,"new snapshot");
    var future=Scene(Image(missing,ImageFit.Stretch).Atlas(0,0,16,16).Size(50));
    using(var image=Render(future))Need(ColorAt(image,1,25,25).Alpha==0,"missing");
    using(var b=new SKBitmap(16,16)){b.Erase(SKColors.Blue);Write(missing,b);}
    renderer.InvalidateImage(missing);using(var image=Render(future))Need(ColorAt(image,1,25,25)==SKColors.Blue,"newly appeared asset is decoded");
    using(var b=new SKBitmap(16,16)){b.Erase(SKColors.Red);Write(missing,b);}
    renderer.InvalidateImage(missing);using(var image=Render(future))Need(ColorAt(image,1,25,25)==SKColors.Red,"same filename invalidated");
    void Invalid(Action action)
    {
        try{action();Need(false,"invalid arguments accepted");}
        catch(ArgumentException){Need(true,"rejected invalid arguments");}
        catch(InvalidOperationException){Need(true,"rejected absent source");}
    }
    Invalid(()=>Panel().Atlas(0,0,1,1));Invalid(()=>Panel().NineSlice(2));
    Invalid(()=>Image(atlas).Atlas(0,0,0,5));Invalid(()=>Image(atlas).Atlas(-1,0,2,2));
    Invalid(()=>Image(atlas).Atlas(int.MaxValue,0,2,2));Invalid(()=>Image(atlas).NineSlice(-2));
    Invalid(()=>Image(atlas).NineSlice(2,double.NaN));Invalid(()=>Image(atlas).NineSlice(2,double.Epsilon));

    // Keep actual resource owners alive to verify invalidate and eviction release their handles.
    renderer.TrimImageCache(0,TimeSpan.Zero);
    using(var image=Render(Scene(Sprite().Size(70)))){}
    var cache=(System.Collections.IDictionary)typeof(SkiaRenderer).GetField("_imageCache",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(renderer)!;
    SKImage Owner()
    {
        object value=cache.Values.Cast<object>().First();
        object entry=value.GetType().GetProperty("Value")!.GetValue(value)!;
        return (SKImage)entry.GetType().GetProperty("Image")!.GetValue(entry)!;
    }
    var retained=Owner();
    renderer.InvalidateImage(atlas);
    Need(retained.Handle==0&&renderer.RasterImageCacheBytes==0,"invalidation releases native owner once");
    SKImage? first=null;
    for(int i=0;i<3;i++)
    {
        string file=Path.Combine(TestFolder,$"asset{i}.png");
        using(var b=new SKBitmap(1800,1800)){b.Erase(SKColors.Lime);Write(file,b);}
        using(var image=Render(Scene(Image(file,ImageFit.Stretch).Atlas(16,16,20,20).Size(40))))
            Need(ColorAt(image,1,20,20)==SKColors.Lime,"large atlas retained within budget");
        if(i==0)first=Owner();
        Need(renderer.RasterImageCacheBytes<=32L*1024*1024,"atlas obeys existing shared 32 MiB budget");
    }
    Need(first is not null&&first.Handle==0&&renderer.RasterImageCacheBytes==2L*1800*1800*4,"native LRU owns exactly two surviving full atlases");
    renderer.TrimImageCache(0,TimeSpan.Zero);
    Need(renderer.RasterImageCacheBytes==0&&cache.Count==0,"trim releases all atlases");
    Console.WriteLine($"AtlasSlice: {checks} checks; {visible} projected masked painted samples; {failures} failures.");
}
finally { Directory.Delete(TestFolder,true); }
return failures==0?0:1;
