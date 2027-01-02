using FluentWinUI.Core;
using FluentWinUI.Skia;
using HarfBuzzSharp;
using SkiaSharp;

string system = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
string path = OperatingSystem.IsWindows() ? Path.Combine(system,"arial.ttf") : "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf";
if (!File.Exists(path)) throw new InvalidOperationException("Install the fixture font to certify this test.");
using var face=SKTypeface.FromFile(path) ?? throw new InvalidOperationException("Fixture unreadable.");
using var font=new SKFont(face,32){Edging=SKFontEdging.Antialias};
using var renderer=new SkiaRenderer();
int checks=0;
Check("ABC السلام 123",[("ABC ",false),("123",false),("السلام ",true)]);
Check("السلام 123 ABC",[("ABC",false),(" ",true),("123",false),("السلام ",true)]);
Check("שלום 123 ABC",[("ABC",false),(" ",true),("123",false),("שלום ",true)]);
Check("ABC (السلام) 123",[("ABC (",false),("السلام",true),(") ",false),("123",false)]);
Check("ABC a\u0301 السلام 123",[("ABC a\u0301 ",false),("123",false),("السلام ",true)]);
Check("ABC \u2067שלום 123\u2069 X",[("ABC ",false),("123",false),("שלום ",true),(" X",false)]);
CheckFallback();
CheckProofReuseAndControls();
Console.WriteLine($"Mixed bidi/fallback: {checks} glyph/reference/scale/fitting/cache checks.");

void Check(string logical,(string Text,bool Rtl)[] expected)
{
    using var builder=new SKTextBlobBuilder();
    float x=0;
    foreach(var r in expected) x+=Append(builder,r.Text,r.Rtl,font,x);
    using var blob=builder.Build(); using var paint=new SKPaint{Color=SKColors.Black,IsAntialias=true};
    using(var fresh=new SkiaRenderer())
    {
        var scene=new RenderScene();scene.Mount(Fluent.Text(logical,size:32).FontFile(path).WrapText().TextEllipsis());
        scene.Arrange(40,120,fresh);
        var style=scene.Boxes[0].Node.Style.Typography;
        _=fresh.MeasureText(logical,style,40,120);
        // The accurate advance may be much narrower than Skia's legacy sum.
        // A cached narrow result must not suppress shaping precisely at fit.
        Require(Math.Abs(fresh.MeasureText(logical,style,x+.0625f,120).Width-x)<.02,
            "Narrow-first cache prevented a fitting contextual run.");
    }
    foreach(var dpi in new[]{1f,1.25f,1.5f})
    for(int mode=0;mode<3;mode++)
    {
        const int w=720,h=120;
        var s=new RenderScene();s.Mount(Fluent.Text(logical,size:32,color:"#000000").Size(w,h).FontFile(path)
            .WrapText(mode==1).TextEllipsis(mode==2));
        s.Arrange(w,h,renderer);
        var b=s.Boxes[0];var m=renderer.MeasureText(logical,b.Node.Style.Typography,w,h);
        Require(Math.Abs(m.Width-x)<.02,$"Mixed width: {logical}: expected {x}, actual {m.Width}, mode {mode}");
        Require(b.Node.AutomationName==logical && b.Node.Text==logical,"Logical string must stay intact");
        using var actual=new SKBitmap((int)(w*dpi),(int)(h*dpi));using var oracle=new SKBitmap(actual.Info);
        using var ca=new SKCanvas(actual);using var ce=new SKCanvas(oracle);
        ca.Clear(SKColors.White); ce.Clear(SKColors.White);ca.Scale(dpi);ce.Scale(dpi);
        renderer.Draw(ca,s);
        var rect=b.ContentBounds;
        var fm=font.Metrics; float y=rect.Y+(rect.Height-(fm.Descent-fm.Ascent))/2-fm.Ascent;
        ce.ClipRect(SKRect.Create(rect.X,rect.Y,rect.Width,rect.Height));
        ce.DrawText(blob,rect.X,y,paint);
        Require(actual.GetPixelSpan().SequenceEqual(oracle.GetPixelSpan()),$"Mixed visual order: {logical}, mode {mode}, scale {dpi}");
        for(int n=0;n<32;n++)renderer.Draw(ca,s);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int n=0;n<128;n++)renderer.Draw(ca,s);
        Require(GC.GetAllocatedBytesForCurrentThread()==before,"Mixed cached draw allocations");
    }
}
void CheckFallback()
{
    const string hindi="क्षि", emoji="👩‍💻";
    const string logical="A क्षि 👩‍💻 Z";
    if(font.GetGlyphs(hindi).All(id=>id!=0) || font.GetGlyphs(emoji).All(id=>id!=0))
        throw new InvalidOperationException("Fixture primary must lack at least one glyph in each fallback group.");
    using var hindiFace=Match(hindi);
    using var emojiFace=Match(emoji);
    if(hindiFace is null || emojiFace is null)throw new InvalidOperationException("Install system Hindi and emoji fallback fonts.");
    using var hi=new SKFont(hindiFace,32){Edging=SKFontEdging.Antialias};
    using var em=new SKFont(emojiFace,32){Edging=SKFontEdging.Antialias};
    using var builder=new SKTextBlobBuilder();
    float w=0;w+=Append(builder,"A ",false,font,w);w+=Append(builder,hindi,false,hi,w);
    w+=Append(builder," ",false,font,w);w+=Append(builder,emoji,false,em,w);w+=Append(builder," Z",false,font,w);
    using var reference=builder.Build();
    var m=font.Metrics;
    float ink=m.Descent-m.Ascent,first=Math.Max(ink,font.Spacing);
    float baseline=(first-ink)/2-m.Ascent;
    float maxAscent=Math.Max(baseline,Math.Max(-hi.Metrics.Ascent,-em.Metrics.Ascent));
    float maxDescent=Math.Max(first-baseline,Math.Max(hi.Metrics.Descent,em.Metrics.Descent));
    float height=maxAscent+maxDescent;
    using var r=new SkiaRenderer();using var paint=new SKPaint{Color=SKColors.Black,IsAntialias=true};
    const int viewport=520;
    var node=Fluent.Text(logical,size:32,color:"#000000").Size(viewport,100).FontFile(path).WrapText().TextEllipsis();
    var scene=new RenderScene();scene.Mount(node);scene.Arrange(viewport,100,r);
    var b=scene.Boxes[0];var style=b.Node.Style.Typography;
    var measured=r.MeasureText(logical,style,viewport,100);
    Require(Math.Abs(measured.Width-w)<.02 && Math.Abs(measured.Height-height)<.02,
        $"Fallback faces should share ascent/descent: expected {w}x{height}, got {measured}.");
    using var actual=new SKBitmap(viewport,100);using var expected=new SKBitmap(viewport,100);
    using var ca=new SKCanvas(actual);using var ce=new SKCanvas(expected);
    ca.Clear(SKColors.White);ce.Clear(SKColors.White);r.Draw(ca,scene);
    var rect=b.ContentBounds;ce.ClipRect(SKRect.Create(rect.X,rect.Y,rect.Width,rect.Height));
    ce.DrawText(reference,rect.X,rect.Y+(rect.Height-height)/2+maxAscent,paint);
    Require(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),"Multi-font grapheme shaping must match native glyphs/pixels.");

    // Cold, different labels that reuse exact fallback graphemes must
    // preserve the same font choice, metrics and pixels as a fresh renderer.
    foreach(string suffix in new[]{"A क्षि 👩‍💻 Z","XY क्षि 👩‍💻 end","שלום क्षि 👩‍💻 123",
        "A 👩‍💻 क्षि Z","A 🇨🇷 😀 こんにちは","A क्षि 👨‍👩‍👧‍👦 Z"})
    {
        using var fresh=new SkiaRenderer();
        float view=520;
        Require(r.MeasureText(suffix,style,view,100)==fresh.MeasureText(suffix,style,view,100),
            "Direct fallback memo changed a cold label's measurements.");
        var warmScene=new RenderScene();var coldScene=new RenderScene();
        warmScene.Mount(Fluent.Text(suffix,size:32,color:"#000000").Size(view,100).FontFile(path).WrapText().TextEllipsis());
        coldScene.Mount(Fluent.Text(suffix,size:32,color:"#000000").Size(view,100).FontFile(path).WrapText().TextEllipsis());
        warmScene.Arrange(view,100,r);coldScene.Arrange(view,100,fresh);
        using var ab=new SKBitmap((int)view,100);using var eb=new SKBitmap(ab.Info);
        using var ac=new SKCanvas(ab);using var ec=new SKCanvas(eb);
        ac.Clear(SKColors.White);ec.Clear(SKColors.White);r.Draw(ac,warmScene);fresh.Draw(ec,coldScene);
        Require(ab.GetPixelSpan().SequenceEqual(eb.GetPixelSpan()),"Fallback memo changed a cold label's raster.");
    }
    const System.Reflection.BindingFlags privateFlags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    var memoField=typeof(SkiaRenderer).GetField("_fallbackFonts",privateFlags)!;
    var memo=(System.Collections.IDictionary?)memoField.GetValue(r);
    Require(memo is not null&&memo.Count>0&&memo.Count<=4,"Exact fallback memo must be bounded and used.");
    foreach(System.Collections.DictionaryEntry entry in memo!)
        Require(entry.Value is SKFont && entry.Key is string key && key.Length<=16,"Only bounded positive exact fallback results.");

    ca.Clear(SKColors.White);
    for(int i=0;i<64;i++)r.Draw(ca,scene);
    long warmAlloc=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<128;i++)r.Draw(ca,scene);
    Require(GC.GetAllocatedBytesForCurrentThread()==warmAlloc,"Mixed multi-face cached draws must allocate zero.");

    // Repeated wide sizes must share a single blob even when a narrow fit
    // has populated the old interval cache. Eviction cannot free a live run twice.
    var narrow=r.MeasureText(logical,style,30,100);
    Require(narrow.Width<measured.Width,"A narrow fitting viewport may not reuse the unbroken cached run.");
    int before=r.CachedTextRunCount;
    for(int n=0;n<128;n++) Require(r.MeasureText(logical,style,viewport+n,100)==measured,"Wide resize changed measured shaping.");
    Require(r.CachedTextRunCount==before,"Wide resize allocated duplicate blob owners.");
    for(int n=0;n<700;n++)r.MeasureText($"evict {n}",style);
    Require(r.CachedTextRunCount<=512 && r.MeasureText(logical,style,viewport,100)==measured,"Text cache eviction altered fallback metrics.");
    ca.Clear(SKColors.White);r.Draw(ca,scene);
    Require(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),"Fallback raster changed after LRU eviction.");

    using(var styleSource=new SkiaRenderer())
    {
        var styles=new RenderScene();
        for(int i=0;i<80;i++)
        {
            styles.Mount(Fluent.Text("font",size:50+i).FontFile(path));
            styles.Arrange(400,200,styleSource);
            r.MeasureText("font eviction",styles.Boxes[0].Node.Style.Typography);
        }
    }
    Require(((System.Collections.IDictionary?)memoField.GetValue(r))?.Count is 0 or null,
        "Primary font eviction must dispose retained direct fallback results.");
    Require(r.MeasureText(logical,style,viewport,100)==measured,"Fallback metrics changed after primary eviction.");
    ca.Clear(SKColors.White);r.Draw(ca,scene);
    Require(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),"Fallback raster changed after primary-font eviction.");

    var owner=new SkiaRenderer();
    try
    {
        _=owner.MeasureText(logical,style,viewport,100);
        var previous=(System.Collections.IDictionary?)memoField.GetValue(owner);
        Require(previous is not null&&previous.Count>0,"Expected direct fallback cache in fresh renderer.");
        var oldFonts=previous!.Values.Cast<SKFont>().ToArray();
        using var sizing=new SkiaRenderer();
        var smaller=new RenderScene();smaller.Mount(Fluent.Text(logical,size:24).FontFile(path).WrapText().TextEllipsis());
        smaller.Arrange(viewport,100,sizing);
        var changed=smaller.Boxes[0].Node.Style.Typography;
        using var clean=new SkiaRenderer();
        Require(owner.MeasureText(logical,changed,viewport,100)==clean.MeasureText(logical,changed,viewport,100),
            "Changed primary font/size must use fresh fallback.");
        var current=(System.Collections.IDictionary?)memoField.GetValue(owner);
        Require(current is not null&&current.Values.Cast<SKFont>().All(f=>!oldFonts.Any(old=>ReferenceEquals(old,f))),
            "Primary font change kept stale fallback fonts.");
    }
    finally { owner.Dispose(); }
    Require(((System.Collections.IDictionary?)memoField.GetValue(owner))?.Count is 0 or null,
        "Renderer disposal retained fallback fonts.");

    static SKTypeface? Match(string cluster)
    {
        // Resolve actual system fixture using the font manager, independently
        // position the native glyphs below. A missing fixture fails, not passes.
        foreach(var rune in cluster.EnumerateRunes())
        {
            var candidate=SKFontManager.Default.MatchCharacter("Segoe UI",400,(int)SKFontStyleWidth.Normal,
                SKFontStyleSlant.Upright,null,rune.Value);
            if(candidate is null)continue;
            using var f=new SKFont(candidate,32);
            int i=0;var ids=f.GetGlyphs(cluster);bool ok=true;
            foreach(var ch in cluster.EnumerateRunes())
            {
                if(ids[i++]==0 && ch.Value is not (0x200D or 0x200C or 0xFE0F or 0xFE0E)){ok=false;break;}
            }
            if(ok)return candidate;candidate.Dispose();
        }
        return null;
    }
}

void CheckProofReuseAndControls()
{
    using var reused=new SkiaRenderer();
    var styler=new RenderScene();using var styleRenderer=new SkiaRenderer();
    const string tail=" A searchable multilingual status summary and detailed notification";
    string[] labels=["ABC السلام "+tail,"Different שלום "+tail,"שלום 123 "+tail,
        "⁧⁩ ABC السلام 123","ABC السلام۝","ABC שלום؀","ABC؀שלום 123"];
    var normal=Style(32,0);var tracked=Style(32,.75);var negative=Style(32,-.5);
    _=reused.MeasureText(labels[0],normal,230,180);

    const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    var field=typeof(SkiaRenderer).GetField("_mixedWidths",flags)!;
    var entries=(Array?)field.GetValue(reused);
    Require(entries is not null && entries.Length<=8,"Bounded exact-advance cache must be populated.");
    object? oldFont=null;
    foreach(var item in entries!)
    {
        var t=item!.GetType();
        oldFont??=t.GetField("Font")!.GetValue(item);
        string? txt=(string?)t.GetField("Text")!.GetValue(item);
        Require(txt is null || txt.Length<=256,"Proof text must be bounded.");
    }
    Require(oldFont is not null,"Expected a live primary-font width proof.");

    foreach(string value in labels)
    foreach(var style in new[]{normal,tracked,negative,Style(24,0)})
    {
        using var natural=new SkiaRenderer();var whole=natural.MeasureText(value,style);
        Require(whole.Width>0 && float.IsFinite(whole.Width),"Unicode fixture has positive valid metrics.");
        // Arbitrary changed prefixes, direction, font size, tracking and widths:
        // no exact proof may reject a genuinely fitting complex label.
        foreach(float w in new[]{Math.Max(2,whole.Width*.42f),whole.Width+.0625f})
        {
            using var fresh=new SkiaRenderer();
            var expected=fresh.MeasureText(value,style,w,180);
            var actual=reused.MeasureText(value,style,w,180);
            Require(actual==expected,$"Stale advance proof changed fitting for {value} width {w}.");
            if(w>=whole.Width)
                Require(actual==whole,$"Fitting disabled native shaping for {value} at exact threshold.");
        }
    }
    for(int i=0;i<80;i++)reused.MeasureText($"evict {i}",Style(50+i,0));
    foreach(var item in (Array)field.GetValue(reused)!)
        Require(!ReferenceEquals(item!.GetType().GetField("Font")!.GetValue(item),oldFont),
            "Evicted font stays alive in proof cache.");
    using(var fresh=new SkiaRenderer())
        Require(reused.MeasureText(labels[0],normal,230,180)==fresh.MeasureText(labels[0],normal,230,180),
            "Font eviction altered fitted text.");

    // U+06DD is a Format-category Arabic end-of-ayah sign, not one of
    // Unicode's default-ignorable bidi controls. Shape the actual fixture
    // face and prove that the engine does not silently discard its glyph.
    const string sign="۝", logical="ABC السلام۝";
    using var signFace=font.GetGlyph(0x06DD)==0 ? SKFontManager.Default.MatchCharacter("Segoe UI",400,
        (int)SKFontStyleWidth.Normal,SKFontStyleSlant.Upright,null,0x06DD) : null;
    using var signFallback=signFace is null?null:new SKFont(signFace,32){Edging=SKFontEdging.Antialias};
    var signFont=signFallback??font;
    Require(signFont.GetGlyph(0x06DD)!=0,"System font fixture must actually cover end-of-ayah.");
    using var builder=new SKTextBlobBuilder();
    float x=Append(builder,"ABC ",false,font,0);
    x+=Append(builder,sign,false,signFont,x);x+=Append(builder,"السلام",true,font,x);
    using var blob=builder.Build();
    using var r=new SkiaRenderer();var scene=new RenderScene();
    scene.Mount(Fluent.Text(logical,size:32,color:"#000000").FontFile(path).WrapText().TextEllipsis().Size(520,100));
    scene.Arrange(520,100,r);
    Require(Math.Abs(r.MeasureText(logical,scene.Boxes[0].Node.Style.Typography,520,100).Width-x)<.02f,
        "Visible Format-category sign width must match independent native glyph shaping.");
    using var a=new SKBitmap(520,100);using var e=new SKBitmap(520,100);
    using var ca=new SKCanvas(a);using var ce=new SKCanvas(e);
    ca.Clear(SKColors.White);ce.Clear(SKColors.White);r.Draw(ca,scene);
    var rect=scene.Boxes[0].ContentBounds;ce.ClipRect(SKRect.Create(rect.X,rect.Y,rect.Width,rect.Height));
    var fm=font.Metrics;var sm=signFont.Metrics;
    float first=Math.Max(font.Spacing,fm.Descent-fm.Ascent);
    float baseline=(first-(fm.Descent-fm.Ascent))/2-fm.Ascent;
    float ascent=Math.Max(baseline,-sm.Ascent),descent=Math.Max(first-baseline,sm.Descent);
    using var paint=new SKPaint{Color=SKColors.Black,IsAntialias=true};
    ce.DrawText(blob,rect.X,rect.Y+(rect.Height-(ascent+descent))/2+ascent,paint);
    Require(a.GetPixelSpan().SequenceEqual(e.GetPixelSpan()),"Visible Format-category sign must paint exactly, not disappear.");

    TextStyle Style(int size,double spacing)
    {
        styler.Mount(Fluent.Text("fixture",size:size).FontFile(path).WrapText().TextEllipsis().LetterSpacing(spacing));
        styler.Arrange(800,200,styleRenderer);
        return styler.Boxes[0].Node.Style.Typography;
    }
}

float Append(SKTextBlobBuilder output,string str,bool rtl,SKFont sk,float origin)
{
    using var stream=sk.Typeface.OpenStream(out int index);
    using var data=SKData.Create(stream);
    using var hbData=new Blob(data.Data,(int)data.Size,MemoryMode.ReadOnly);
    using var hbFace=new Face(hbData,index);
    using var hb=new HarfBuzzSharp.Font(hbFace);
    hb.SetFunctionsOpenType();hb.SetScale(32*64,32*64);
    using var b=new HarfBuzzSharp.Buffer();b.AddUtf16(str);
    b.Direction=rtl?Direction.RightToLeft:Direction.LeftToRight;
    b.GuessSegmentProperties();hb.Shape(b);
    var info=b.GlyphInfos; var pos=b.GlyphPositions;
    var ids=info.Select(g=>(ushort)g.Codepoint).ToArray();
    Require(ids.All(i=>i!=0),"Fixture lacks required glyphs.");
    if(str=="👩‍💻" && OperatingSystem.IsLinux() && sk.Typeface.FamilyName.Contains("Noto Color Emoji",StringComparison.OrdinalIgnoreCase))
        Require(ids.Length==1,"Emoji ZWJ fixture must shape to one glyph, not individual pictograms.");
    var p=new SKPoint[ids.Length];float x=0,y=0;
    for(int j=0;j<ids.Length;j++)
    {
        p[j]=new(origin+x+pos[j].XOffset/64f,y-pos[j].YOffset/64f);
        x+=pos[j].XAdvance/64f;y-=pos[j].YAdvance/64f;
    }
    output.AddPositionedRun(ids,sk,p);return x;
}
void Require(bool ok,string error){if(!ok)throw new InvalidOperationException(error);checks++;}
