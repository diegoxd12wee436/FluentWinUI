using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int checks=0, failures=0, frames=0;
void Need(bool ok,string what)
{
    checks++;
    if(!ok){failures++;if(failures<=20)Console.WriteLine("FAIL "+what);}
}
void Invalid(Action action)
{
    try{action();Need(false,"invalid input accepted");}
    catch(ArgumentException){Need(true,"invalid argument rejected");}
    catch(InvalidOperationException){Need(true,"invalid operation rejected");}
}
ColorRef violet="#5F43E8";
ColorRef outline=ThemeColor.Border;
ColorRef ripple="#66FFFFFF";
var brandLight=FluentPalette.Light.With((ThemeColor.Surface,"#F1EFFA"),(ThemeColor.AccentButton,"#5F43E8"),
    (ThemeColor.AccentButtonHover,"#785CF5"),(ThemeColor.AccentButtonPressed,"#4731B8"),(ThemeColor.OnAccent,"#FFFFFF"));
var brandDark=FluentPalette.Dark.With((ThemeColor.Surface,"#151020"),(ThemeColor.AccentButton,"#B4A2FF"),
    (ThemeColor.AccentButtonHover,"#C6B8FF"),(ThemeColor.AccentButtonPressed,"#9986F2"),(ThemeColor.OnAccent,"#22114C"));
var design=new FluentThemeSet(brandLight,brandDark);
var contrast=FluentPalette.CreateHighContrast(UiColor.Parse("#000000"),UiColor.Parse("#FFFFFF"),UiColor.Parse("#FFFF00"),
    UiColor.Parse("#000000"),UiColor.Parse("#888888"));
Need(ReferenceEquals(design.Resolve(false),brandLight)&&ReferenceEquals(design.Resolve(true),brandDark),"theme pair selects reference");
Need(ReferenceEquals(brandLight.With(),brandLight),"empty batch returns same palette");
var select=typeof(FluentThemeSet).GetMethod("ResolveEffective", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!;
FluentPalette Effective(bool dark,FluentThemeSet? themes,FluentPalette? fixedPalette,FluentPalette? systemContrast)=>
    (FluentPalette)select.Invoke(null,[dark,themes,fixedPalette,systemContrast])!;
foreach(bool dark in new[]{false,true})
{
    Need(ReferenceEquals(Effective(dark,design,FluentPalette.Dark,contrast),contrast),"system contrast wins over fixed and ThemeSet");
    Need(ReferenceEquals(Effective(dark,design,FluentPalette.Light,null),FluentPalette.Light),"fixed override wins over ThemeSet");
    Need(ReferenceEquals(Effective(dark,design,null,null),design.Resolve(dark)),"mode selects ThemeSet");
    Need(ReferenceEquals(Effective(dark,null,null,null),dark?FluentPalette.Dark:FluentPalette.Light),"no custom palette defaults");
}
Need(FluentPalette.Light[ThemeColor.Surface]!=brandLight[ThemeColor.Surface]&&
    FluentPalette.Dark[ThemeColor.AccentButton]!=brandDark[ThemeColor.AccentButton],"no default palette mutation");
var copied=FluentPalette.Light.With((ThemeColor.Surface,ThemeColor.AccentButton),(ThemeColor.AccentButton,"#550044"),
    (ThemeColor.AccentButton,ThemeColor.AccentText));
Need(copied[ThemeColor.Surface]==FluentPalette.Light[ThemeColor.AccentButton],"alias resolves against original source");
Need(copied[ThemeColor.AccentButton]==FluentPalette.Light[ThemeColor.AccentText],"last duplicate wins");
var patches=new (ThemeColor,ColorRef)[]{(ThemeColor.Surface,violet),(ThemeColor.Text,"#EEEEEE")};
var independent=FluentPalette.Dark.With(patches);patches[0]=(ThemeColor.Surface,"#000000");
Need(independent[ThemeColor.Surface]==UiColor.Parse("#5F43E8"),"array mutation cannot mutate palette");
Invalid(()=>new FluentThemeSet(brandDark,brandLight));
Invalid(()=>new FluentThemeSet(brandLight,contrast));
Invalid(()=>contrast.With((ThemeColor.Surface,"#FFFF00")));
Invalid(()=>brandDark.With(((ThemeColor)999,"#000000")));

var primary=new FluentStyle
{
    Button=FluentButtonVariant.Accent, Bg=ThemeColor.AccentButton, Color=ThemeColor.OnAccent,
    Hover=ThemeColor.AccentButtonHover, HoverScale=1.02, Pressed=ThemeColor.AccentButtonPressed,
    Ripple=ripple, Border=outline, BorderWidth=1.5, Round=12, Padding=8,
    FontSize=13, Weight=TextWeight.SemiBold
};
var danger=primary with
{
    Button=FluentButtonVariant.Danger, Bg=ThemeColor.DangerButton, Color=ThemeColor.OnDanger,
    Hover=ThemeColor.DangerButtonHover, Pressed=ThemeColor.DangerButtonPressed
};
var chip=new FluentStyle{Bg=ThemeColor.SurfaceRaised,Color=ThemeColor.Text,Round=9,Padding=8,Gap=6};

FluentElement Legacy(string label,string id,bool destructive) => Button(label,()=>{},id)
    .UseButtonTheme(destructive?FluentButtonVariant.Danger:FluentButtonVariant.Accent)
    .Bg(destructive?ThemeColor.DangerButton:ThemeColor.AccentButton)
    .Color(destructive?ThemeColor.OnDanger:ThemeColor.OnAccent)
    .Hover(destructive?ThemeColor.DangerButtonHover:ThemeColor.AccentButtonHover,scale:1.02)
    .Pressed(destructive?ThemeColor.DangerButtonPressed:ThemeColor.AccentButtonPressed)
    .Ripple("#66FFFFFF").Border(ThemeColor.Border,1.5).Round(12).Padding(8).Font(13,TextWeight.SemiBold);
FluentElement Styled(string label,string id,bool destructive) =>
    Button(label,()=>{},id).UseStyle(destructive?danger:primary);

FluentElement Page(bool compact,bool projected)
{
    var button=compact?Styled("Save","save",false):Legacy("Save","save",false);
    var remove=compact?Styled("Remove","remove",true):Legacy("Remove","remove",true);
    var offline=compact?Styled("Offline","offline",false):Legacy("Offline","offline",false);
    var inner=VStack("content",8,button.Size(105,44),remove.Size(105,44),offline.Size(105,44).Enabled(false));
    if(compact)inner.UseStyle(chip).Gap(8);
    else inner.Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text).Round(9).Padding(8).Gap(8);
    var beside=Panel("fixed").Size(55,55).Place(left:160,top:12).Bg("#39496D");
    if(compact)beside.UseStyle(new FluentStyle{Round=5,Color=violet}).Bg("#39496D");
    else beside.Round(5).Color("#5F43E8");
    if(projected)inner.Rotate(x:-7,y:18).Perspective(300);
    return Overlay("root",inner.Place(left:8,top:9),beside).Bg(ThemeColor.Surface);
}

LayoutBox Box(RenderScene scene,string id)
{
    foreach(var b in scene.Boxes)if(b.Node.Id==id)return b;
    throw new InvalidOperationException("not found: "+id);
}
(float X,float Y) CenterOf(LayoutBox b)
{
    float x=b.Bounds.X+b.Bounds.Width/2,y=b.Bounds.Y+b.Bounds.Height/2;
    return b.Node.TryProject(x,y,out float px,out float py)?(px,py):(x,y);
}

using var renderer=new SkiaRenderer();
RenderScene Make(FluentElement page,FluentPalette palette,FakeClock clock)
{
    var scene=new RenderScene(clock){Palette=palette};scene.Mount(page);scene.Arrange(238,194,renderer);return scene;
}
foreach(var palette in new[]{brandLight,brandDark,contrast})
foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
foreach(bool tilted in new[]{false,true})
{
    var clock=new FakeClock();
    var before=Make(Page(false,tilted),palette,clock);
    var after=Make(Page(true,tilted),palette,clock);
    using var a=new SKBitmap((int)(238*dpi),(int)(194*dpi));using var b=new SKBitmap(a.Info);
    using var ca=new SKCanvas(a);using var cb=new SKCanvas(b);ca.Scale(dpi);cb.Scale(dpi);
    foreach(string target in new[]{"idle","hover","press","release","focus"})
    {
        foreach(var scene in new[]{before,after})
        {
            var (x,y)=CenterOf(Box(scene,"save"));
            switch(target)
            {
                case "hover": scene.MovePointer(x,y,false);break;
                case "press": scene.PressPointer(x,y);break;
                case "release":scene.ReleasePointer(x,y)?.Invoke();break;
                case "focus":scene.FocusNode(Box(scene,"remove").Node);break;
            }
        }
        clock.Advance(200);
        before.AdvanceAnimations();after.AdvanceAnimations();
        ca.Clear(SKColors.Transparent);cb.Clear(SKColors.Transparent);
        renderer.Draw(ca,before);renderer.Draw(cb,after);
        Need(a.Bytes.AsSpan().SequenceEqual(b.Bytes),$"direct/style pixel equality {palette.IsDark}/{palette.IsHighContrast} {dpi} DPI tilted={tilted}, state={target}");
        frames++;
    }
}
var cardLook=new FluentStyle
{
    Bg=ThemeColor.SurfaceRaised, Color=ThemeColor.Text, Round=14,
    Padding=8, FontSize=13, Border=ThemeColor.Border
};
foreach(var palette in new[]{brandLight,brandDark,contrast})
{
    var legacy=VStack("cards",4);var compact=VStack("cards",4);
    foreach(var label in new[]{"Profile","Settings","Sync","Inbox","Files"})
    {
        legacy.Child(Card(label).Text(label).Size(180,34).Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
            .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border));
        compact.Child(Card(label).Text(label).Size(180,34).UseStyle(cardLook));
    }
    var aScene=Make(legacy,palette,new());var bScene=Make(compact,palette,new());
    using var a=new SKBitmap(238,194);using var b=new SKBitmap(a.Info);
    using var ca=new SKCanvas(a);using var cb=new SKCanvas(b);
    ca.Clear(SKColors.Transparent);cb.Clear(SKColors.Transparent);
    renderer.Draw(ca,aScene);renderer.Draw(cb,bScene);
    Need(a.Bytes.AsSpan().SequenceEqual(b.Bytes),"5 reused cards exactly equal their explicitly configured counterparts");
    frames++;
}
Console.WriteLine($"Literal/typed style parity: {frames} byte-identical raster frames, including controls and 5-card layouts.");

{
    // The same authored style participates in two window scenes without copying or mutating it.
    var clock=new FakeClock();
    var dark=Make(Panel("swatch").UseStyle(chip).Size(64),brandDark,clock);
    var light=Make(Panel("swatch").UseStyle(chip).Size(64),brandLight,clock);
    var old=Box(dark,"swatch").Node;
    using var bitmap=new SKBitmap(238,194);using var canvas=new SKCanvas(bitmap);
    SKColor Paint(RenderScene scene){canvas.Clear(SKColors.Transparent);renderer.Draw(canvas,scene);return bitmap.GetPixel(20,20);}
    var darkPixel=Paint(dark);var lightPixel=Paint(light);
    Need(darkPixel!=lightPixel,"two palette modes render independently");
    dark.Palette=design.Light;
    Need(Paint(dark)==lightPixel&&ReferenceEquals(old,Box(dark,"swatch").Node),"theme switch without recomposing");
    Need(Paint(light)==lightPixel,"changing one scene did not affect another");
    dark.Palette=contrast;
    Need(Paint(dark)==SKColors.Black,"system contrast palette still resolves themed fills");
    Need(chip.Bg==new ColorRef(ThemeColor.SurfaceRaised),"style unchanged");
}
{
    // Last explicit modifier or later style wins, absent properties do not erase a setting.
    var builder=Button("Alpha",()=>{},"manual")
        .Bg(()=>UiColor.Parse("#FF0000")).Color(()=>UiColor.Parse("#FF0000"))
        .UseStyle(primary).UseStyle(new FluentStyle{Color=violet})
        .Bg("#345678").Round(3).Padding(5).Hover(violet,1.05)
        .Pressed(outline,.92).Border(violet,2).Ripple(ripple);
    var s=Make(builder.Size(104,50),brandDark,new());
    var n=Box(s,"manual").Node;
    var style=n.ResolvePaintStyle(s.Palette);
    Need(style.Background==UiColor.Parse("#345678")&&style.Foreground==UiColor.Parse("#5F43E8")&&style.Corners.TopLeft==3,
        "explicit override and second sparse style");
    Need(style.HoverBackground==UiColor.Parse("#5F43E8")&&style.PressedBackground==s.Palette[ThemeColor.Border]&&
         style.Border.Color==UiColor.Parse("#5F43E8")&&style.PressedScale==.92f,"typed ColorRef modifiers");
    Need(n.ResolveRippleColor(s.Palette)==UiColor.Parse("#66FFFFFF"),"literal ripple");
    builder.UseStyle(new FluentStyle{Pressed=violet});
    Need(Box(Make(builder,s.Palette,new()),"manual").Node.Style.PressedScale==.92f,
        "sparse pressed color does not erase previously chosen interaction scale");
    builder.UseStyle(new FluentStyle{PressedScale=.8});
    var scaleOnly=Box(Make(builder,s.Palette,new()),"manual").Node.ResolvePaintStyle(s.Palette);
    Need(scaleOnly.PressedScale==.8f&&scaleOnly.PressedBackground==UiColor.Parse("#5F43E8"),
        "sparse pressed scale does not alter the color");
    builder.UseStyle(new FluentStyle{Bg=ThemeColor.AccentButton,Color=ThemeColor.OnAccent});
    var revised=Make(builder,s.Palette,new());
    Need(Box(revised,"manual").Node.ResolvePaintStyle(s.Palette).Background==s.Palette[ThemeColor.AccentButton],
        "new builder style resolves new token");
    Need(n.ResolvePaintStyle(s.Palette).Background==UiColor.Parse("#345678"),"captured node unaffected by builder changes");
}
{
    // Compile-time typed controls retain the concrete OnChange/Variant API after applying a style.
    int changes=0;
    FluentCheckbox control=Checkbox("A","same").UseStyle(primary).Bg(violet).Color(outline)
        .Hover(violet).Pressed(outline).Ripple(ripple).Border(outline).OnChange(_=>changes++);
    var scene=Make(control.Size(110,40),design.Dark,new());
    var old=Box(scene,"same").Node;
    Need(scene.FocusNode(old)&&scene.Activate(old),"checkbox focus/activation");
    Need(old.Control?.IsChecked==true&&changes==1,"control event once");
    var fresh=Make(Checkbox("B","same").UseStyle(danger).OnChange(_=>changes++).Size(110,40),design.Light,new());
    scene.ReplaceComposition(fresh);scene.Arrange(238,194,renderer);
    var current=Box(scene,"same").Node;
    Need(current!=old&&current.Control?.IsChecked==true&&scene.Focused==current,"recomposition retains checked state/focus");
    Need(changes==1&&ReferenceEquals(scene.Palette,design.Dark),"state retention does not trigger event or replace theme");
    Need(current.ResolvePaintStyle(scene.Palette).Background==design.Dark[ThemeColor.DangerButton],"variant updated after hot reload-style replacement");
}
Invalid(()=>Panel().UseStyle(null!));
Invalid(()=>Panel().UseStyle(new FluentStyle{Round=double.NaN}));
Invalid(()=>Panel().UseStyle(new FluentStyle{FontSize=0}));
Invalid(()=>Panel().UseStyle(new FluentStyle{HoverScale=-1}));
Invalid(()=>Panel().UseStyle(new FluentStyle{Weight=(TextWeight)999}));

{
    var p=Panel();
    for(int i=0;i<512;i++)p.UseStyle(primary);
    long before=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<10_000;i++)p.UseStyle(primary);
    long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Console.WriteLine($"10,000 hot UseStyle applications: {bytes} managed bytes (builder reuse).");
    Need(bytes==0,"repeated style application does not allocate");
}
{
    var source=FluentPalette.Light;
    UiColor c=new(50,90,130);
    (ThemeColor,ColorRef)[] all=[(ThemeColor.Surface,c),(ThemeColor.Text,c),(ThemeColor.Border,c),(ThemeColor.AccentButton,c),(ThemeColor.Focus,c)];
    FluentPalette Batch()=>source.With(all);
    FluentPalette Separate()=>source.With(ThemeColor.Surface,c).With(ThemeColor.Text,c).With(ThemeColor.Border,c)
        .With(ThemeColor.AccentButton,c).With(ThemeColor.Focus,c);
    var one=Batch();var many=Separate();
    foreach(var token in Enum.GetValues<ThemeColor>())Need(one[token]==many[token],"batch same colors as chained With");
    for(int i=0;i<128;i++){Batch();Separate();}
    long Measure(Func<FluentPalette> make)
    {
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<1000;i++)GC.KeepAlive(make());
        return GC.GetAllocatedBytesForCurrentThread()-before;
    }
    long compact=Measure(Batch), chained=Measure(Separate);
    Need(compact<chained/2,"batch clones the overrides only once");
    Console.WriteLine($"1,000 palettes x5 overridden tokens, batch {compact} B vs chained {chained} B.");
}
{
    // Static controls using reusable styles are ordinary snapshots while painting.
    var scene=Make(Page(true,false),design.Dark,new());using var bitmap=new SKBitmap(238,194);using var canvas=new SKCanvas(bitmap);
    for(int i=0;i<256;i++)renderer.Draw(canvas,scene);
    long before=GC.GetAllocatedBytesForCurrentThread();
    for(int i=0;i<512;i++)renderer.Draw(canvas,scene);
    long warm=GC.GetAllocatedBytesForCurrentThread()-before;
    Console.WriteLine($"512 warm styled frames: {warm} managed bytes.");
    Need(warm==0,"hot rendering does not allocate style lookups");
}
Console.WriteLine($"ThemeStyle: {checks} assertions; {failures} failures.");
return failures==0?0:1;

sealed class FakeClock:TimeProvider
{
    long now;
    public override long TimestampFrequency=>1000;
    public override long GetTimestamp()=>now;
    internal void Advance(long ms)=>now+=ms;
}
