using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Diagnostics;
using System.Security.Cryptography;
using static FluentWinUI.Core.FluentElement;

const int Frames=720,RowHeight=38,Count=100_000;
const float Scale=1.25f;
string Font=OperatingSystem.IsWindows()?"Segoe UI":"DejaVu Sans";
string[] words=["الطاقة","الجدول","الموعد","المشروع","الشمال","المكتب","اليوم","غدا","مراجعة","المنطقة","القاهرة","الاجتماع","المدينة","السجل","التاريخ","المهمة"];
bool verify=!args.Contains("--benchmark");
var tests= args.Contains("--quick")?new[]{"arabic-scroll"}:new[]{"latin-scroll","arabic-scroll","arabic-updates","arabic-wrapped-updates"};
using var face=SKTypeface.FromFamilyName(Font);
using var coverage=new SKFont(face,15);
bool covers=coverage.GetGlyphs("الطاقة").All(g=>g!=0);
Console.WriteLine($"font={face.FamilyName} ArabicCoverage={covers} runner={typeof(Program).Module.ModuleVersionId}");
foreach(string kind in tests)
{
    if(kind.StartsWith("arabic")&&!covers){Console.WriteLine("SKIP "+kind+": requested font lacks Arabic glyphs");continue;}
    using var renderer=new SkiaRenderer();
    bool scroll=kind.EndsWith("scroll"), arabic=kind.StartsWith("arabic"), wrap=kind.Contains("wrapped");
    int steps=scroll?Frames:120;int x=528,y=448;
    using var surface=SKSurface.Create(new SKImageInfo((int)(x*Scale),(int)(y*Scale),SKColorType.Bgra8888,SKAlphaType.Premul));
    using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var canvas=surface.Canvas;canvas.Scale(Scale);
    var scene=new RenderScene { Palette=FluentPalette.Light };
    int clicked=-1;
    string Label(int i)=>arabic?$"{words[i&15]} {words[(i>>4)&15]} {words[(i>>8)&15]} {words[(i>>12)&15]} {words[(i>>16)&15]}":$"Elemento {i+1:D6}";
    if(scroll)
    {
        FluentElement Row(string color)=>Button("row").TextAlign(arabic?TextAlignment.Right:TextAlignment.Left)
            .Font(Font,15).TextColor("#202020").Background(color);
        scene.Mount(VirtualTextList("activity",Count,RowHeight,Label,Row("#FFFFFF"),Row("#F2F2F2"),i=>clicked=i).Margin(24).Height(400));
    }
    else
    {
        // Dashboard: fixed update among stable sibling elements. The wrapped case fits the same scripts in a fixed slot.
        var root=Panel("dashboard").VStack(4).Child(Panel("label").Size(300,wrap?60:38).Text(Label(0))
            .Font(Font,15).WrapText(wrap).TextColor("#202020").TextAlign(TextAlignment.Right));
        for(int i=0;i<12;i++)root.Child(Panel("row"+i).HStack(2).Child(Enumerable.Range(0,8).Select(j=>Panel($"cell-{i}-{j}").Size(56,22).Text("OK").Font(Font,12)).ToArray()));
        scene.Mount(root);
    }
    scene.Arrange(x,y,renderer);var owner=scene.Boxes[0].Node;
    bool Paint(bool incremental,UiRect? damage)
    {
        if(incremental && damage is { } r && renderer.TryDrawUpdated(canvas,scene,r,SKColors.White,out _,null,true))return true;
        canvas.Clear(SKColors.White);renderer.Draw(canvas,scene);return false;
    }
    Paint(false,null);
    // Same finite trajectory as archived WinUI scroll: warm before starting from origin.
    for(int i=0;i<32;i++)
    {
        if(scroll){scene.ScrollTo(owner,(i+1)*RowHeight);scene.Arrange(x,y,renderer);}
        else {var change=scene.UpdateText("label",Label(i+4096),renderer);if(change.Changed&&change.Damage is null)scene.Arrange(x,y,renderer);}
        Paint(false,null);
    }
    if(scroll){scene.ScrollTo(owner,0);scene.Arrange(x,y,renderer);Paint(false,null);}
    long prep=0,layout=0,draw=0,bytes=GC.GetAllocatedBytesForCurrentThread();int inc=0;
    int maxCache=0,peakBoxes=0;
    for(int i=1;i<=steps;i++)
    {
        long s=Stopwatch.GetTimestamp();SceneUpdate change=default;
        if(scroll){if(!scene.ScrollTo(owner,i*RowHeight))throw new Exception("scroll request");}
        else {change=scene.UpdateText("label",Label(i+8192),renderer);if(!change.Changed)throw new Exception("label update");}
        long a=Stopwatch.GetTimestamp();if(scroll||change.Damage is null)scene.Arrange(x,y,renderer);
        long b=Stopwatch.GetTimestamp();if(Paint(!scroll,change.Damage))inc++;
        long c=Stopwatch.GetTimestamp();prep+=a-s;layout+=b-a;draw+=c-b;
        maxCache=Math.Max(renderer.CachedTextRunCount,maxCache);peakBoxes=Math.Max(scene.Boxes.Length,peakBoxes);
        if(!verify)continue;
        using(var pixels=surface.PeekPixels())digest.AppendData(pixels.GetPixelSpan());
        if(scroll)
        {
            var v=scene.ScrollViewports[0];
            if(v.Bounds.Width!=480 || v.Bounds.Height!=400 || v.Offset!=i*RowHeight||scene.Boxes.Length>15)throw new Exception("viewport/geometry changed");
            foreach(ref readonly var row in scene.Boxes[1..])if(row.Node.Text!=Label(int.Parse(row.Node.Id.AsSpan(4))))throw new Exception("label mismatch");
            if(i%60==0)
            {
                clicked=-1;float px=180,py=24+RowHeight/2;
                scene.MovePointer(px,py);if(!scene.PressPointer(px,py))throw new Exception("press lost");
                (scene.ReleasePointer(px,py)??throw new Exception("click lost"))();
                if(clicked!=i)throw new Exception($"wrong hit expected {i}, got {clicked}");
                scene.LeavePointer();scene.ClearFocus();scene.FinishAnimations();
            }
        }
    }
    bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
    if(verify)Console.WriteLine($"{kind} SHA256={Convert.ToHexString(digest.GetHashAndReset())} frames={steps} peakBoxes={peakBoxes} retainedUpdates={inc}");
    else Console.WriteLine(FormattableString.Invariant($"{kind} frames={steps} request_ms={prep*1000d/Stopwatch.Frequency:F3} layout_ms={layout*1000d/Stopwatch.Frequency:F3} raster_ms={draw*1000d/Stopwatch.Frequency:F3} whole_ms={(prep+layout+draw)*1000d/Stopwatch.Frequency:F3} managed_bytes={bytes} peak_runs={maxCache} fonts={renderer.CachedFontCount} peak_boxes={peakBoxes} retained={inc}"));
    scene.Unmount();
}

if(verify&&covers)
{
    ShaperLifetime.Run(Font);
    if(!args.Contains("--compare"))CacheContract.Run(Font);
}
