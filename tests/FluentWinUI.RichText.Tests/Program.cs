using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks=0,failures=0;
void Check(bool ok,string name){checks++;if(!ok){failures++;Console.WriteLine("FAIL "+name);}}
void Throws(Action run,string name){try{run();Check(false,name);}catch(ArgumentException){Check(true,name);}catch(InvalidOperationException){Check(true,name);}}
using var r=new SkiaRenderer();const int W=360,H=200;
var s=new RenderScene();var font=OperatingSystem.IsWindows()?"Segoe UI":"DejaVu Sans";
void Mount(FluentElement el){s.Mount(el);s.Arrange(W,H,r);}
SKBitmap Draw(float dpi=1){var b=new SKBitmap((int)(W*dpi),(int)(H*dpi));using var c=new SKCanvas(b);c.Clear(SKColors.Transparent);c.Scale(dpi);r.Draw(c,s);return b;}
LayoutBox Box(string id)=>s.Boxes.ToArray().Single(b=>b.Node.Id==id);
void Click(float x,float y){s.PressPointer(x,y);s.ReleasePointer(x,y)?.Invoke();}
int Ink(SKBitmap b,SKColor color){int total=0;for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){var p=b.GetPixel(x,y);if(p.Alpha>=220&&p.Red==color.Red&&p.Green==color.Green&&p.Blue==color.Blue)total++;}return total;}

Throws(()=>RichText(Span("a"),Span("\u0301")),"no boundary inside combining cluster");
Throws(()=>RichText(Span("\uD800")),"invalid UTF-16 rejected");
Throws(()=>RichText(Span("👩"),Span("\u200D💻")),"no boundary inside emoji ZWJ");
Throws(()=>RichText(Span("Hello العربية")),"mixed directional span requires explicit isolates");
Throws(()=>RichText(Span("العربية 100")),"RTL numerals explicitly isolated");
Throws(()=>RichText(Span("مرح",weight:TextWeight.Bold),Span("با")),"no joining word split");
Throws(()=>RichText(Span("foo\u202Ebar")),"no unsupported controls");
Throws(()=>Mount(RichText(Link("a",()=>{})).Translate(10,0)),"unsafe flat transform with link rejected");
Throws(()=>Mount(RichText(Span("a")).Child(Panel())),"not an HStack/container");
Throws(()=>Mount(RichText(Span("a")).Text("b")),"not mutable native input");
int immutableClicks=0;
Mount(RichText("immutable",Span("Original "),Link("click me",()=>immutableClicks++,"#FF0000")).Font(font,20).Size(300,100));
using var beforeImmutable=Draw();
Throws(()=>s.UpdateText("immutable","Replacement without link",r),"UpdateText does not mutate a read-only rich paragraph");
Throws(()=>s.UpdateText("inline-link-0","X",r),"UpdateText does not mutate the generated inline link");
s.Arrange(W,H,r);
using var afterImmutable=Draw();
Check(Box("immutable").Node.Text=="Original click me" && Box("inline-link-0").Node.Text=="" &&
    beforeImmutable.Bytes.AsSpan().SequenceEqual(afterImmutable.Bytes),"rejected rich updates preserve text, link and pixels");
Check(s.FocusNode(Box("inline-link-0").Node)&&s.ActivateFocused(FluentKey.Enter)&&immutableClicks==1,"rejected update preserves original link activation");
// An ordinary element is not a generated rich link solely because of its ID.
Mount(Text("A",id:"inline-link-0").Width(100));
Check(s.UpdateText("inline-link-0","B",r).Changed && Box("inline-link-0").Node.Text=="B","ordinary link-like ID remains updatable");
foreach(char separator in new[]{'\r','\n','\f','\u0085','\u2028','\u2029'})
{
    Throws(()=>RichText(Link($"A{separator}B",()=>{})),$"atomic link rejects U+{(int)separator:X4}");
    Mount(RichText("break",Span($"A{separator}B")).Font(font,20).Width(300));
    float h=Box("break").ContentHeight;
    using var separated=Draw();
    Mount(RichText("break",Span("A\nB")).Font(font,20).Width(300));
    using var lf=Draw();
    Check(h==Box("break").ContentHeight && separated.Bytes.AsSpan().SequenceEqual(lf.Bytes),
        $"rich hard break U+{(int)separator:X4} matches LF");
}

foreach(var word in new[]{"مرحبا","שלום","日本","👩‍💻","e\u0301"})
{
    Mount(RichText(Span(word,"#FFFFFF")).Font(font,24).Width(300));
    using var rich=Draw();
    int count=0;for(int y=0;y<rich.Height;y++)for(int x=0;x<rich.Width;x++)if(rich.GetPixel(x,y).Alpha!=0)count++;
    Check(count>10,$"visible shaped/fallback run {word}");
    if(word is "مرحبا" or "שלום" or "e\u0301")
    {
        Mount(Text(word,color:"#FFFFFF").Font(font,24).Width(300));
        using var plain=Draw();
        Check(rich.Bytes.AsSpan().SequenceEqual(plain.Bytes),$"existing shaped/plain parity {word}");
    }
}
Mount(RichText(Span("Hola ","#FF0000"),Span("العربية ","#00FF00"),Span("日本 👩‍💻","#0000FF"))
    .Font(font,24).Width(300));
using(var mix=Draw())
{
    Check(Ink(mix,SKColors.Red)>30,"Latin span ink");
    Check(Ink(mix,SKColors.Lime)>30,"RTL span ink");
    Check(Ink(mix,SKColors.Blue)>10,"CJK/emoji span ink");
}
Mount(RichText(ReadingDirection.RightToLeft,Span("A","#FF0000"),Span("مرحبا","#00FF00"),Span("B","#0000FF"))
    .Font(font,24).Width(300));
using(var rtl=Draw())
{
    int red=-1,blue=-1;
    for(int x=0;x<rtl.Width;x++)for(int y=0;y<rtl.Height;y++){var p=rtl.GetPixel(x,y);if(p.Alpha==255&&p.Red==255&&p.Green==0&&p.Blue==0)red=Math.Max(red,x);if(p.Alpha==255&&p.Blue==255&&p.Red==0&&p.Green==0)blue=Math.Max(blue,x);}
    Check(red>blue&&blue>=0,"RTL authored isolate ordering");
}
int a=0,bclick=0;
FluentElement Linked(float width,bool enabled=true)=>RichText("p",Span("Read ","#FFFFFF"),Link("first",()=>a++,"#00FF00"),
    Span(" something else "),Link("second",()=>bclick++,"#FF0000")).Font(font,18).Width(width).Enabled(enabled);
Mount(Linked(110));
var one=Box("inline-link-0");var two=Box("inline-link-1");
Check(two.Bounds.Y>one.Bounds.Y,"wrapped links have independent line geometry");
Check(Box("p").ContentHeight>40,"paragraph natural height includes wrapped lines");
float x1=one.Bounds.X+one.Bounds.Width/2,y1=one.Bounds.Y+one.Bounds.Height/2;
float x2=two.Bounds.X+two.Bounds.Width/2,y2=two.Bounds.Y+two.Bounds.Height/2;
Click(x1,y1);Click(x2,y2);Click(2,2);
Check(a==1&&bclick==1,"link rects activate, ordinary text does not");
Check(s.FocusNode(one.Node)&&s.ActivateFocused(FluentKey.Enter),"keyboard activates link");
Check(a==2&&bclick==1,"one keyboard click");
Check(s.MoveFocus(false)&&s.Focused==two.Node,"next link is one tab stop");
Mount(Linked(110,false));one=Box("inline-link-0");Click(x1,y1);
Check(a==2&&!s.FocusNode(one.Node),"disabled link cannot click/focus");
Mount(RichText(Span("A very long intro "),Link("hidden",()=>a++)).Font(font,18).Width(70).Wrap(false).Ellipsis());
Check(!s.Boxes.ToArray().Any(z=>z.Node.Id=="inline-link-0"),"ellipsized-away link has no hit/focus box");
using(var label=Draw())Check(label.GetPixel(340,10).Alpha==0,"ellipsis clipped to text bounds");
Mount(RichText(Link("unbreakably long link",()=>a++)).Font(font,18).Width(18).Ellipsis());
Check(!s.Boxes.ToArray().Any(z=>z.Node.Id=="inline-link-0"),"oversize atomic link never leaves partial click target");
FluentElement Short(TextAlignment align)=>RichText(Span("A "),Link("Go",()=>a++,"#FF0000"))
    .Font(font,18).Width(300).TextAlign(align);
Mount(Short(TextAlignment.Left));float leftX=Box("inline-link-0").Bounds.X;
Mount(Short(TextAlignment.Right));
one=Box("inline-link-0");Check(one.Bounds.X>leftX+200,"right-aligned link uses painted offset");
Click(one.Bounds.X+one.Bounds.Width/2,one.Bounds.Y+one.Bounds.Height/2);
Check(a==3,"right-aligned link activates only its actual bounds");
Mount(RichText(Span("AAAAAAAAAAAA")).Font(font,18).Width(55).Wrap(false));
using var noMarker=Draw();
Mount(RichText(Span("AAAAAAAAAAAA")).Font(font,18).Width(55).Wrap(false).Ellipsis());
using var withMarker=Draw();
Check(!noMarker.Bytes.AsSpan().SequenceEqual(withMarker.Bytes),"ellipsis actually changes glyph output");
Mount(RichText(Span("A long "),Span("colored word",color:"#FFFFFF")).Font(font,20).Width(300));
float shortHeight=Box("@auto:0").ContentHeight;
s.Arrange(70,200,r);
Check(Box("@auto:0").ContentHeight>shortHeight,"same rich node reflows across span boundaries when viewport narrows");

foreach(float dpi in new[]{1,1.25f,1.5f})
{
    Mount(Overlay(Overlay("mask",RichText("tilted",Link("LINK",()=>a++,"#FF0000",weight:TextWeight.Bold))
        .Font(font,32).Size(150,45).TextAlign(TextAlignment.Center).Place(left:15,top:30))
        .Size(180,100).Place(left:30,top:30).Mask(GroupMask.Diamond).Rotate(y:28).Perspective(260)));
    using var frame=Draw(dpi);var l=Box("inline-link-0");int hit=0,bad=0;
    // Every opaque red interior sample must identify the real visible link.
    for(int py=3;py<frame.Height-2;py+=2)for(int px=3;px<frame.Width-2;px+=2)
    {
        var c=frame.GetPixel(px,py);if(c.Red<230||c.Green>10||c.Blue>10||c.Alpha<220)continue;
        s.MovePointer((px+.5f)/dpi,(py+.5f)/dpi,false);hit++;if(s.Hovered!=l.Node)bad++;
    }
    Check(hit>25&&bad==0,$"mask+projected link pixels align with hit at DPI {dpi}: hit={hit} bad={bad}");
    Console.WriteLine($"DPI {dpi}: verified {hit} red link interior samples");
    var corner=Box("mask").ProjectedBounds;
    s.MovePointer(corner.X+2,corner.Y+2,false);
    Check(s.Hovered!=l.Node,"transparent mask corner cannot hit link");
}
Mount(RichText(Span("A "),Link("reenter",()=>Mount(Text("new page")))).Font(font,18));
var old=Box("inline-link-0").Node;Check(s.FocusNode(old)&&s.ActivateFocused(FluentKey.Enter),"reentrant link action");
Check(s.Boxes[0].Node.Text=="new page"&&!s.Activate(old),"stale link cannot activate after remount");

string folder=Directory.CreateTempSubdirectory("FW-Rich").FullName;
try{
    string icon=Path.Combine(folder,"icon.png");
    using(var b=new SKBitmap(12,12)){b.Erase(SKColors.Magenta);using var d=b.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(icon,d.ToArray());}
    Mount(RichText(Span("A "),InlineIcon(icon,16,"icon"),Span(" B")).Font(font,18));
    using var painted=Draw();Check(Ink(painted,SKColors.Magenta)>100,"inline image uses real image raster");
    Check(Box("@auto:0").ContentHeight>=18,"icon participates in baseline measurement");
}finally{Directory.Delete(folder,true);}
Mount(Linked(180));
using(var bmp=new SKBitmap(W,H))using(var canvas=new SKCanvas(bmp))
{
    for(int i=0;i<24;i++){canvas.Clear(SKColors.Transparent);r.Draw(canvas,s);}
    int cached=r.CachedTextRunCount;
    long begin=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<128;i++){canvas.Clear(SKColors.Transparent);r.Draw(canvas,s);}
    long bytes=GC.GetAllocatedBytesForCurrentThread()-begin;
    Check(bytes==0&&cached==r.CachedTextRunCount,$"steady rich drawing {bytes} B; no reshape keys");
    Console.WriteLine($"steady drawing allocated {bytes} B/128 draws, text cache {cached} keys");
}
for(int i=0;i<180;i++){Mount(RichText(Span($"item{i} "),Span($"value{i}",color:"#FFFFFF")));using var scratch=Draw();}
s.Unmount();Check(r.CachedTextRunCount<=512&&s.Boxes.Length==0,"rich unmount and bounded shared text cache");
Console.WriteLine($"RichText {checks-failures}/{checks}");return failures>0?1:0;
