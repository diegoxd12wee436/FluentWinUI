using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Cryptography;
using static FluentWinUI.Core.Fluent;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
bool baseline=args.Contains("--baseline",StringComparer.Ordinal);
int checks=0;
void Check(bool ok,string label){checks++;if(!ok)throw new InvalidOperationException(label);}
(int entries,List<SKTextBlob> blobs) OwnedLabels(SkiaRenderer renderer)
{
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var cache=typeof(SkiaRenderer).GetField("_chartLabels",flags)!.GetValue(renderer)!;
    var entries=(IDictionary)cache.GetType().GetField("_entries",flags)!.GetValue(cache)!;
    var blobs=new List<SKTextBlob>();
    foreach(DictionaryEntry pair in entries)
    {
        var node=pair.Value!;var tuple=node.GetType().GetProperty("Value")!.GetValue(node)!;
        var label=tuple.GetType().GetField("Item2")!.GetValue(tuple)!;
        if(label.GetType().GetProperty("Blob")!.GetValue(label) is SKTextBlob blob && blob.Handle!=IntPtr.Zero)blobs.Add(blob);
    }
    return (entries.Count,blobs);
}
(int entries,int blobs) LabelCache(SkiaRenderer renderer)
{
    var owned=OwnedLabels(renderer);return (owned.entries,owned.blobs.Count);
}
FluentElement Build(int variant,int id=0)
{
    int points=variant==4?4:64;
    double lo=10_000_000d+id*10_000;
    double[] series=Enumerable.Range(0,points).Select(i=>lo+i*3.625).ToArray();
    string[] labels=Enumerable.Range(0,points).Select(i=>variant==4
        ? new[]{"j","A\u0301","東京","(Å)"}[i] : $"{id:D4}/{i:D2} " + new string('W',i%2==0?136:60)).ToArray();
    var chart=Chart("chart",series).Line(width:1.5).Points(radius:1.5)
        .Domain(lo,lo+2000).GridLines(variant==4?4:64).Axes(labels);
    switch(variant)
    {
        case 0:return chart.Size(20,20).PlotInsets(14,14,14,14); // impossible plot: no label can draw.
        case 1:return chart.Size(80,80); // auto numeric labels suppressed.
        case 2:return chart.Size(160,68).PlotInsets(35,5,10,15); // crowded ticks + categories.
        case 3:return chart.Size(200,102).PlotInsets(18,5,10,15).Rotate(8).Opacity(.7);
        case 4:return chart.Size(400,188).Axes(labels).GridLines(4); // normal visible labels.
        case 5:return chart.Size(180,80).Axes(false);
        case 6:return Chart("empty",Array.Empty<double>()).Size(100,60);
        default:return chart.Size(160,68).PlotInsets(35,5,10,15);
    }
}
(int width,int height) View(int variant)=>variant switch
{
    0=>(40,40),1=>(96,96),2=>(176,84),3=>(220,122),4=>(416,204),5=>(196,96),_=>(116,76)
};
(string hash,(int entries,int blobs) resources) RunImage(int variant,float dpi,FluentPalette palette)
{
    using var renderer=new SkiaRenderer();var scene=new RenderScene{Palette=palette};var v=View(variant);
    scene.Mount(Build(variant));scene.Arrange(v.width,v.height,renderer);
    using var surface=SKSurface.Create(new SKImageInfo((int)Math.Ceiling(v.width*dpi),(int)Math.Ceiling(v.height*dpi)));
    surface.Canvas.Scale(dpi);surface.Canvas.Clear(SKColors.Transparent);renderer.Draw(surface.Canvas,scene);
    using var p=surface.PeekPixels();
    return (Convert.ToHexString(SHA256.HashData(p.GetPixelSpan())),LabelCache(renderer));
}


// Only the same raster implementation and exact font bytes are eligible for
// the historical pixel oracle. Other environments still run the independent
// label-geometry check below with their actual engine font.
SKFont ChartFont(SkiaRenderer renderer)
{
    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var scene=new RenderScene();scene.Mount(Text("probe").Font(11));scene.Arrange(100,100,renderer);
    var style=scene.Boxes[0].Node.Style.Typography;
    var data=typeof(SkiaRenderer).GetMethod("GetFont",flags)!.Invoke(renderer,[style])!;
    scene.Unmount();
    return (SKFont)data.GetType().GetProperty("Font")!.GetValue(data)!;
}
bool KnownRaster()
{
    using var r=new SkiaRenderer();
    var font=ChartFont(r);
    var face=font.Typeface;
    if(!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture!=Architecture.X64)
    {
        Console.WriteLine($"Raster environment {RuntimeInformation.OSDescription}/{RuntimeInformation.ProcessArchitecture}; Skia {SkiaSharpVersion.Native}; {SKImageInfo.PlatformColorType}; font {face.FamilyName}");
        return false;
    }
    string fontHash="unavailable",nativeHash="unavailable";
    using var stream=face.OpenStream(out int index);
    if(stream is not null && stream.Length is >0 and <=16777216)
    {
        var bytes=new byte[checked((int)stream.Length)];
        if(stream.Read(bytes,bytes.Length)==bytes.Length)fontHash=Convert.ToHexString(SHA256.HashData(bytes));
    }
    using var process=Process.GetCurrentProcess();
    var module=process.Modules.Cast<ProcessModule>().FirstOrDefault(m=>m.ModuleName=="libSkiaSharp.so");
    if(module is not null && File.Exists(module.FileName))
    {
        using var native=File.OpenRead(module.FileName);
        nativeHash=Convert.ToHexString(SHA256.HashData(native));
    }
    Console.WriteLine($"Raster environment {RuntimeInformation.OSDescription}/{RuntimeInformation.ProcessArchitecture}; Skia {SkiaSharpVersion.Native}; {SKImageInfo.PlatformColorType}; font {face.FamilyName}[{index}]={fontHash}; native={nativeHash}");
    return SKImageInfo.PlatformColorType==SKColorType.Bgra8888 && index==0 && face.FamilyName=="Liberation Sans" &&
        fontHash=="BADE59D822652F76E6941AA87B40A87C13D1CC70DB98EDEDB5011127EFAFD1D3" &&
        nativeHash=="23A1050D2F4DB0859E59F1664473EC802FBA1466A9D84A8E664D2DCCAB6716AA";
}

// Font-independent geometry oracle: render a two-point chart with explicit
// 40/10/20/20 insets. The axes-off image provides ONLY the plot background;
// separately place four glyph blobs at the specified axis anchors. No chart
// label-layout, label-cache, or DrawChartLabel implementation is reused.
void CheckLabelGeometry(float dpi,FluentPalette palette)
{
    const int width=200,height=100;
    var info=new SKImageInfo((int)(width*dpi),(int)(height*dpi));
    using var renderer=new SkiaRenderer();
    using var actual=SKSurface.Create(info);
    using var expected=SKSurface.Create(info);
    void Draw(SKSurface surface,bool axes)
    {
        var scene=new RenderScene{Palette=palette};
        var chart=Chart("geometry",25,75).Size(width,height).Line(width:1.5)
            .Domain(0,100).GridLines(2).PlotInsets(40,10,20,20).Axes("A","B");
        scene.Mount(chart.Axes(axes));scene.Arrange(width,height,renderer);
        surface.Canvas.Scale(dpi);surface.Canvas.Clear(SKColors.Transparent);
        renderer.Draw(surface.Canvas,scene);scene.Unmount();
    }
    Draw(actual,true);Draw(expected,false);
    using var actualPixels=actual.PeekPixels();using var expectedPixels=expected.PeekPixels();
    Check(!actualPixels.GetPixelSpan().SequenceEqual(expectedPixels.GetPixelSpan()),"Chart geometry fixture painted no visible labels.");
    var font=ChartFont(renderer);
    var color=palette[ThemeColor.SecondaryText];
    using var paint=new SKPaint{IsAntialias=true,Color=new SKColor(color.Red,color.Green,color.Blue,color.Alpha)};
    void Label(string label,float x,float y)
    {
        using var blob=SKTextBlob.Create(label.AsSpan(),font);
        expected.Canvas.DrawText(blob,x,y,paint);
    }
    // Numeric right edge is 36 DIP; baselines are grid Y + 4.
    Label("100",36-font.MeasureText("100".AsSpan()),14);
    Label("0",36-font.MeasureText("0".AsSpan()),84);
    // Categories are centered at the two datum centers (40 and 180), y=94.
    Label("A",40-font.MeasureText("A".AsSpan())/2,94);
    Label("B",180-font.MeasureText("B".AsSpan())/2,94);
    Check(actualPixels.GetPixelSpan().SequenceEqual(expectedPixels.GetPixelSpan()),
        $"Chart axis anchors changed at {dpi}x/{(palette.IsDark?"dark":"light")} (portable geometry reference).");
}


var hidden=RunImage(0,1,FluentPalette.Light).resources;
var crowded=RunImage(2,1,FluentPalette.Light).resources;
var narrow=RunImage(1,1,FluentPalette.Light).resources;
Console.WriteLine($"Resource impossible plot entries={hidden.entries} blobs={hidden.blobs}; crowded entries={crowded.entries} blobs={crowded.blobs}; narrow entries={narrow.entries} blobs={narrow.blobs}");
if(baseline)Check(hidden.blobs>0 && crowded.blobs>=50,"Baseline did not reproduce wasted native label blobs.");
else {
    Check(hidden.entries==0 && hidden.blobs==0,"Impossible plot retained labels.");
    Check(crowded.blobs<=8 && crowded.entries<=40,"Crowded chart retained suppressed native labels.");
    Check(narrow.blobs<=2,"Narrow chart retained suppressed label blobs.");
}
// Approved pre-optimization R10 captures, ordered by variant, DPI, light/dark.
// Never regenerate them from the implementation under test.
string[] approved=[
    "56A43EF88DDFCD0F56F7DD973312C0E73D62F59655C01D7B4E59AAA3BE8B3FB6",
    "56A43EF88DDFCD0F56F7DD973312C0E73D62F59655C01D7B4E59AAA3BE8B3FB6",
    "95B532CC4381AFFDFF0D956E12520A04129ED49D37E154228368FE5621F0B9A2",
    "95B532CC4381AFFDFF0D956E12520A04129ED49D37E154228368FE5621F0B9A2",
    "9202E68FBE5587E30738F2F118E87E10202A6EABD7297E1299978ED53C3A8F46",
    "9202E68FBE5587E30738F2F118E87E10202A6EABD7297E1299978ED53C3A8F46",
    "C65206769723A13AFE80C0D925531639CEEF9C2EB97EEE3B1B542739EC40597F",
    "C65206769723A13AFE80C0D925531639CEEF9C2EB97EEE3B1B542739EC40597F",
    "A22F8535EDAA5529014AD4483A79E90EACF930E50305BB3702AB5D9248686EB5",
    "C91865D28EAC71757A9F975C30F9EAB12ED6DF395B47EBA63DB1089E4134C045",
    "426D35D6368644164962E98754B948B913421D06E0C369859F02F1DB85876B6F",
    "CD1A705CB397C52705E899CD03E5D341DF4827D34FC58F69847EB8CAD46FBC91",
    "0E1A955BA20952D29273010624F2548A4C2B486087C547DC1C956830829E5E3B",
    "0FE1154A2A06A37EF3F8347EC4DB3884BF6C9E31E06CAA93A7D3ED39CE60EF6E",
    "102762A780BE66B24BEF2E6AB7D0B00E686C4D07E6F6123D785034CE1D159FDA",
    "09B19C642850BDD981F447EBE68DEFFE0A10809D086057DA547F954B25B68BE5",
    "67F31B6712CA36ED4E523D611B0EECC2077C0035A2F47270F09A0F3681E257C9",
    "2B6841B460C35D72D2D51491B1254EA2503F6416B8E6790D3A9A92B8AEFF2519",
    "599E8B70554D243E3B77586C900FBCCD2B3B571750C124633166BD9CA94AA176",
    "E968BBAB81B5F490B84F5398D12FFC1FFEAFF00E9570D10D9F0B7132A1691B09",
    "0118C5D2B066E530494F392CE9638A59D919CC51C312C61C0AD0B07477B4414F",
    "D851BD7BD3BF64311A2CAC1A6866E320D02067C954DD483E618CBAAD4ACE17DF",
    "41F6B893B7D2319B5C5F857F0C14D51D114513BCF4372844AFC8E5217EB722A5",
    "9E4E8BC6DF709D4CD6A443591F1FFD081932C1B66B2E5A3218C09518723AFBD0",
    "A8312C7CA4B83A31279B5F4A9B1BE0067BACFEC9D68ADDCA399B6FEA2C3CBA30",
    "96F0BCA535143036C0817638E6D893C7EC1A6E78F75D5F95B4973BEDEB81A32E",
    "91D2DA580D81420BFB0B2728AC26D68C1A23C3D5831BA5911D2D2F1D63A6EFD4",
    "BEC85D85BC2B6E3B606A50E852DBB1A8A84DD1BA925EB8FEEB54A3E7FCE96BB5",
    "55E1AE7803494B3BF7AAD58A038E5CD34A3208EFF5F1F335AD0414BF486265CF",
    "C0FF61D682949878E467C2C05294BFA7C58DE96FE88C8B445B699CC609E3FFD4",
    "0E9EA25E5DA34627DD260F5A4E690264CA4A3ADE31B8175930BC99CB226F2B3C",
    "73674CFBB1FBAA1173CC815D2741AE36E686E7BEDF4681FC8C4000C4704CAF65",
    "0FC1529015DD95754FE06486DE27CAF9F18E3EA392E497DEEE402E2FC3C96E1B",
    "85D1E83B80D5C481AE829B50EC68B3395C8973874E851D93BD915D9CF80D20F2",
    "D205D117B77217D320F6336315D28D44DE6E0281A482C14A82628208AE10C036",
    "91465FFF69B64B06295B176276F95CF7DAD8C6FFD231610C7FEE22ADFFA026EB",
    "2E565A1B443C7587BD8C9B71094359E5AA37087830831A397E34FC51566B5344",
    "E7DAC7815CBE6201D004EC36925B21287C8894CE09F4622D19A564D1DC3D112D",
    "5FA77EEC9302B7BC030D24EB051C1DD8C837FBF7D62E08AD220DAB3C0F5DD2A9",
    "EF4C21B53886A93920BC5F59862C4F4F6736D2397DE84B8ACA9F40D9BA12FAE9",
    "E79F0C6AA0F31FB56A63434687382E22FB16E05A026EECA98203CB6D0B3F99CE",
    "C0A44E75CD46408EBCEF96153D76E3D4157651480624AD622666F97AB3B0C9AB",
    "FA2486D569FF4481145E8389A236EE65B65AEAB638981D536CCF5A83211FE15C",
    "5D92E07510B13AA9AC340EBDE060256EE8A11D09D2D96B76301A4725F3B37B62",
    "A6086493BC76CF652A6763FC9BF5A1AC9425AD3D41FFED179AC885E1F9BFE1AD",
    "09AFF2B4CB73EF237A895525E407802790CC622C0FE0F176C9AB44D50814FB69",
    "2D546607134CBE8D4337624B113BDCCABF0BECDC1F821BC622A07736AF8BE4D3",
    "90732319982F3B0084EA56AD5441882994BABB5F4C3872D196790572E9981F8D",
    "80BBB62204B51EA1DFE5AF9533C07EB099D72F244F02F9A8144EB68D0F39C2A9",
    "58BA57E15408202388F11FC16B98AA9DAC0B0AD74718F208D93306325A8323ED",
    "240266514D927570CCAFFE325DDB9975802B3B3C0190A6C6A8DC841883CF1464",
    "103918ACC03AA6ABEFA5BC1A9032A75C3CEA781046B41D554AD5668B53767E12",
    "188E9AE2E2239516D10DD24E9F3CFC10A3269B5459FDAA6AF05D7D08C2333EE2",
    "994F40D635F58F458F8AE7CE6047ED90C1916E52539DBDEA608448D47E2D7D28",
    "4E04E4C71D80B10142D19A0E8ACF7DC8DBA17B24F131447F21631C7662AAC224",
    "F7EC60BB49B49F9B82ABFC17143BE09FE21374AFA26F4378C5B9D01E223151AB",
];
bool exact=KnownRaster();
if(args.Contains("--require-pixel-oracle",StringComparer.Ordinal))
    Check(exact,"Approved raster environment unavailable; exact oracle explicitly required.");
int imageIndex=0;
foreach(int variant in Enumerable.Range(0,7))
foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
foreach(var palette in new[]{FluentPalette.Light,FluentPalette.Dark})
{
    var image=RunImage(variant,dpi,palette);
    Console.WriteLine($"Hash {variant} {dpi} {(palette.IsDark?"dark":"light")} {image.hash}");
    if(exact)Check(image.hash==approved[imageIndex],$"Approved raster mismatch: variant={variant}, dpi={dpi}, palette={(palette.IsDark?"dark":"light")}; expected {approved[imageIndex]}, got {image.hash}");
    imageIndex++;
}
Console.WriteLine(exact?"Approved raster oracle: 56/56 matched.":"Approved raster oracle: not applicable to this font/backend; 56 diagnostic hashes only.");
foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
foreach(var palette in new[]{FluentPalette.Light,FluentPalette.Dark})
    CheckLabelGeometry(dpi,palette);
Console.WriteLine("Portable geometry oracle: 8/8 matched.");
// Confirm both real glyph owners and width-only entries retain normal eviction semantics.
{
    var r=new SkiaRenderer();
    using var surface=SKSurface.Create(new SKImageInfo(176,84));
    List<SKTextBlob> last=[];
    try
    {
        void Render(int id)
        {
            var sc=new RenderScene();sc.Mount(Build(2,id));sc.Arrange(176,84,r);
            surface.Canvas.Clear(SKColors.Transparent);r.Draw(surface.Canvas,sc);sc.Unmount();
        }
        Render(0);var first=OwnedLabels(r).blobs;
        Check(first.Count>0,"Ownership fixture must paint visible glyphs.");
        for(int i=1;i<=28;i++)Render(i);
        var owned=OwnedLabels(r);last=owned.blobs;
        Check(owned.entries<=512,"Label LRU exceeded its existing capacity.");
        Check(first.All(blob=>blob.Handle==IntPtr.Zero),"An evicted glyph owner was not released.");
    }
    finally{r.Dispose();}
    Check(last.Count>0&&last.All(blob=>blob.Handle==IntPtr.Zero),"Renderer disposal did not release remaining glyph owners.");
}

if(args.Contains("--benchmark",StringComparer.Ordinal))
foreach(int variant in new[]{2,4})
{
    var v=View(variant);
    using var renderer=new SkiaRenderer();using var surface=SKSurface.Create(new SKImageInfo(v.width,v.height));
    var scenes=new RenderScene[128];
    for(int i=0;i<scenes.Length;i++){var sc=new RenderScene();sc.Mount(Build(variant,i));sc.Arrange(v.width,v.height,renderer);scenes[i]=sc;}
    void Draw(RenderScene sc){surface.Canvas.Clear(SKColors.White);renderer.Draw(surface.Canvas,sc);}
    using var process=Process.GetCurrentProcess();
    process.Refresh();var c0=process.TotalProcessorTime;long g0=GC.GetAllocatedBytesForCurrentThread(),t0=Stopwatch.GetTimestamp();
    foreach(var sc in scenes)Draw(sc);
    double cold=Stopwatch.GetElapsedTime(t0).TotalMilliseconds;long coldBytes=GC.GetAllocatedBytesForCurrentThread()-g0;
    process.Refresh();double coldCpu=(process.TotalProcessorTime-c0).TotalMilliseconds;
    using var p=surface.PeekPixels();string hash=Convert.ToHexString(SHA256.HashData(p.GetPixelSpan()));
    var cacheCold=LabelCache(renderer);
    for(int i=0;i<32;i++)Draw(scenes[^1]);
    double[] timings=new double[3];double[] cpu=new double[3];long bytes=0;
    for(int i=0;i<3;i++){
        process.Refresh();var ci=process.TotalProcessorTime;long gi=GC.GetAllocatedBytesForCurrentThread(),ti=Stopwatch.GetTimestamp();
        for(int j=0;j<160;j++)Draw(scenes[^1]);
        timings[i]=Stopwatch.GetElapsedTime(ti).TotalMilliseconds/160;bytes+=GC.GetAllocatedBytesForCurrentThread()-gi;
        process.Refresh();cpu[i]=(process.TotalProcessorTime-ci).TotalMilliseconds/160;
    }
    Array.Sort(timings);Array.Sort(cpu);
    Console.WriteLine($"Bench {variant} coldMs={cold:F3} coldCpu={coldCpu:F3} coldManaged={coldBytes} entries={cacheCold.entries} blobs={cacheCold.blobs} hotMedian={timings[1]:F6} hotCpuMedian={cpu[1]:F6} hotManaged={bytes} hash={hash}");
    foreach(var sc in scenes)sc.Unmount();
}
Console.WriteLine($"PASS {checks} resource and visual assertions; {(exact?56:0)} approved raster comparisons; 8 portable geometry comparisons.");
