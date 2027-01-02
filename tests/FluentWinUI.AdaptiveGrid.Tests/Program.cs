using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int passed=0,failed=0;
void Need(bool b,string name){if(!b)throw new Exception(name);}
void Run(string name,Action action){try{action();passed++;Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+" "+e.Message+"\n"+e.StackTrace);}}
LayoutBox Find(RenderScene s,string id){foreach(var b in s.Boxes)if(b.Node.Id==id)return b;throw new Exception("missing "+id);}
bool Has(RenderScene s,string id){foreach(var b in s.Boxes)if(b.Node.Id==id)return true;return false;}
bool Near(double a,double b)=>Math.Abs(a-b)<.03;
void Click(RenderScene s,float x,float y){s.PressPointer(x,y);s.ReleasePointer(x,y)?.Invoke();}
using var renderer=new SkiaRenderer();

Run("ordinary AutoGrid compact helper reuses adaptive layout",()=>{
    var s=new RenderScene();
    s.Mount(AutoGrid("cards",100,10,Panel("a").Height(40),Panel("b").Height(40),Panel("c").Height(40),Panel("d").Height(40)));
    s.Arrange(330,250);
    Need(Near(Find(s,"a").Bounds.Width,103.33333)&&Near(Find(s,"b").Bounds.X,113.33333)&&Near(Find(s,"d").Bounds.Y,50),"three columns");
    s.Arrange(210,250);Need(Find(s,"b").Bounds.X==110 && Find(s,"c").Bounds.Y==50,"two columns, no breakpoints");
    s.Arrange(72,250);Need(Find(s,"b").Bounds.X==0 && Find(s,"b").Bounds.Y==50 && Find(s,"a").Bounds.Width==72,"single column soft minimum");
});
Run("100k virtual tiles, equal slots, gaps, raster and hit at four DPI",()=>{
    var s=new RenderScene();int created=0,selected=-1;
    s.Mount(VirtualGrid("gallery",100_000,100,40,i=>{
        created++;return Panel($"tile{i}").Background(i%2==0?"#CC2233":"#1166CC").OnClick(()=>selected=i);},gap:10).Height(110));
    s.Arrange(340,110,renderer);
    var view=s.ScrollViewports[0];
    Need(created==12 && s.Boxes.Length==13,"visible 3 rows plus one overscan row, no N components");
    Need(view.MaximumOffset==1_666_580 && Near(Find(s,"tile0").Bounds.Width,106.66667) &&
        Near(Find(s,"tile2").Bounds.X,233.33333)&&Find(s,"tile3").Bounds.Y==50,"width, gap and extent");
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f}){
        using var image=new SKBitmap((int)(340*dpi),(int)(110*dpi));using var canvas=new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);canvas.Scale(dpi);renderer.Draw(canvas,s);
        SKColor Pixel(float x,float y)=>image.GetPixel((int)(x*dpi),(int)(y*dpi));
        Need(Pixel(10,15)==new SKColor(0xcc,0x22,0x33) && Pixel(145,15)==new SKColor(0x11,0x66,0xcc),"colored tile pixels / "+dpi);
        Need(Pixel(111,15).Alpha==0 && Pixel(25,45).Alpha==0,"actual gap pixels / "+dpi);
    }
    Click(s,145,15);Need(selected==1,"column 2 click");
    Click(s,111,15);Click(s,20,45);Need(selected==1,"gaps contain no clickable tiles");
    Need(s.ScrollBy(30,25,100),"wheel");s.Arrange(340,110,renderer);
    Click(s,15,15);Need(selected==6 && created<=18,"after scroll, correct row/column hit and bounded factory calls");
});
Run("deep resize retains first logical tile identity and inset",()=>{
    var s=new RenderScene();var p=VirtualGrid("deep",100_000,100,40,i=>Panel($"item{i}").OnClick(()=>{}),10).Height(130);
    s.Mount(p);s.Arrange(340,130);var v=s.ScrollViewports[0];
    Need(s.ScrollTo(v.Node,500007),"seek");s.Arrange(340,130);
    var first=Find(s,"item30000").Node;
    Need(Near(Find(s,"item30000").Bounds.Y,-7),"old top inset");
    s.Arrange(550,130);
    Need(s.ScrollViewports[0].Offset==300007 && ReferenceEquals(first,Find(s,"item30000").Node)&&Near(Find(s,"item30000").Bounds.Y,-7),"3 to 5 columns");
    s.Arrange(220,130);
    Need(s.ScrollViewports[0].Offset==750007 && ReferenceEquals(first,Find(s,"item30000").Node) && Near(Find(s,"item30000").Bounds.Y,-7),"5 to 2 columns");
    s.Arrange(0,0);Need(s.Boxes.Length<=1,"nothing realized at zero size");
    s.Arrange(340,130);Need(s.ScrollViewports[0].Offset==500007 && Has(s,"item30000"),"recovered after zero viewport");
});
Run("focused tile is brought back into view on narrow reflow",()=>{
    var s=new RenderScene();s.Mount(VirtualGrid("focus",100_000,100,40,i=>Panel($"item{i}").Child(Button("Action",()=>{},id:$"btn{i}").Height(32)),10).Height(100));
    s.Arrange(550,100);s.ScrollTo(s.ScrollViewports[0].Node,200000);s.Arrange(550,100);
    var focused=Find(s,"btn20004").Node;
    Need(s.FocusNode(focused),"focus final column row 4000");s.Arrange(105,100);
    Need(s.Focused==focused&&s.IsFocusable(Find(s,"btn20004")),"focus survives shrink to one column");
    Need(s.ScrollViewports[0].Offset>=1_000_100 && s.ScrollViewports[0].Offset<=1_000_200,"focus visible by bounded corrected offset");
});
Run("keyed reorder preserves anchor and matched focus state",()=>{
    var items=Enumerable.Range(0,120).ToList();var s=new RenderScene();
    FluentElement Grid()=>GridItems("items",items,i=>Panel().Child(Button($"Item {i}",()=>{},id:$"btn{i}").Height(32)),100,40,i=>i,10).Height(110);
    s.Mount(Grid());s.Arrange(340,110);s.ScrollTo(s.ScrollViewports[0].Node,1007);s.Arrange(340,110);
    Need(Has(s,"60")&&Near(Find(s,"60").Bounds.Y,-7),"initial anchored key 60");
    items.Remove(60);items.Insert(15,60);
    s.Mount(Grid());s.Arrange(340,110);
    Need(Near(s.ScrollViewports[0].Offset,257)&&Near(Find(s,"60").Bounds.Y,-7),"mapped key anchor");
    var focused=Find(s,"btn60").Node;Need(s.FocusNode(focused),"key focused");
    items.Remove(60);items.Insert(102,60);s.Mount(Grid());s.Arrange(340,110);
    Need(s.Focused?.Id=="btn60" && s.IsFocusable(Find(s,"btn60")), "key focus survives reorder");
});
Run("vertical keyboard, page, wheel, focus and final tile",()=>{
    var s=new RenderScene();int activated=-1;
    s.Mount(VirtualGrid("list",1000,100,40,i=>Button($"Item {i}",()=>activated=i,id:$"tile{i}"),10).Height(100));s.Arrange(340,100);
    Need(s.FocusNode(Find(s,"tile0").Node)&&s.MoveFocus(FluentKey.Right)&&s.Focused?.Id=="tile1","right moves focus in row");
    Need(s.MoveFocus(FluentKey.Down)&&s.Focused?.Id=="tile4","down moves by row (got "+s.Focused?.Id+")");
    Need(s.MoveFocus(FluentKey.Up)&&s.Focused?.Id=="tile1"&&s.MoveFocus(FluentKey.Left)&&s.Focused?.Id=="tile0","up and left use tiles, not owner");
    Need(s.MoveFocus(FluentKey.Right)&&s.MoveFocus(FluentKey.Down)&&s.Focused?.Id=="tile4","return to row 2");
    Need(s.ActivateFocused(FluentKey.Enter)&&activated==4,"keyboard activation");
    Need(s.ScrollFocusedPage(true),"PageDown");s.Arrange(340,100);
    Need(s.ScrollViewports[0].Offset==100 && s.Focused?.Id=="list","page height and owner focus");
    Need(s.ScrollTo(s.ScrollViewports[0].Node,double.PositiveInfinity),"last page");s.Arrange(340,100);
    var tile=Find(s,"tile999");Need(s.IsFocusable(tile)&&tile.Bounds.Width<150&&tile.Bounds.X==0,"last partially occupied row slot is reachable without stretching");
    Click(s,tile.Bounds.X+20,tile.Bounds.Y+15);Need(activated==999,"last clicked");
});
Run("int.MaxValue count and last tile reached without overflow",()=>{
    int maxIndex=-1,created=0;var s=new RenderScene();
    s.Mount(VirtualGrid("huge",int.MaxValue,100,40,i=>{maxIndex=Math.Max(maxIndex,i);created++;return Panel($"n{i}");},10).Height(100));
    s.Arrange(340,100);Need(created<=12,"cold bounded");
    s.ScrollTo(s.ScrollViewports[0].Node,double.PositiveInfinity);s.Arrange(340,100);
    Need(maxIndex==int.MaxValue-1 && Has(s,$"n{int.MaxValue-1}") && created<=24,"no overflow at final item");
    foreach(var b in s.Boxes)Need(float.IsFinite(b.Bounds.X)&&float.IsFinite(b.Bounds.Y)&&float.IsFinite(b.Bounds.Width),"finite bounds");
});
Run("Tab leaves grid at viewport end; arrows leave to visible outside control",()=>{
    var s=new RenderScene();
    s.Mount(VStack(0,VirtualGrid("grid",9,100,40,i=>Button($"Item {i}",()=>{},id:$"tile{i}"),10).Size(340,90),
        Button("Outside",()=>{},id:"outside").Height(40)).Size(340,140));s.Arrange(340,140);
    Need(s.FocusNode(Find(s,"tile5").Node)&&s.MoveFocus(false)&&s.Focused?.Id=="outside","Tab exits, overscan not focusable");
    Need(s.FocusNode(Find(s,"tile4").Node)&&s.MoveFocus(FluentKey.Down)&&s.Focused?.Id=="outside","outside controls remain reachable");
});
Run("zero gap, extreme finite gap and impossible viewport guard",()=>{
    var s=new RenderScene();int made=0;
    s.Mount(VirtualGrid("zero-gap",20,100,40,i=>Panel($"t{i}"),0).Height(80));s.Arrange(300,80);
    Need(Find(s,"t1").Bounds.X==100&&Find(s,"t3").Bounds.Y==40,"gap zero");
    s.Mount(VirtualGrid("big-gap",3,20,10,i=>Panel($"t{i}"),float.MaxValue).Height(60));s.Arrange(100,60);
    var view=s.ScrollViewports[0];Need(double.IsFinite(view.MaximumOffset)&&view.MaximumOffset>float.MaxValue,"wide double extent");
    s.ScrollTo(view.Node,double.PositiveInfinity);s.Arrange(100,60);Need(Has(s,"t2"),"last after enormous gap");
    foreach(var box in s.Boxes)Need(float.IsFinite(box.Bounds.X)&&float.IsFinite(box.Bounds.Y)&&float.IsFinite(box.Bounds.Height),"finite extreme geometry");
    s.Mount(VirtualGrid("tiny",int.MaxValue,1,1,i=>{made++;return Panel($"z{i}");},0));bool rejected=false;
    try{s.Arrange(float.MaxValue,float.MaxValue);}catch(InvalidOperationException e){rejected=e.Message.Contains("increase tile size");}
    Need(rejected&&made==0,"reject pathological visible allocation before factory");
    s.Arrange(8,5);Need(made<=56&&s.Boxes.Length<=57,"normal recovery");
});
Run("single auto-height with huge gap retains its tile height",()=>{
    var s=new RenderScene();
    s.Mount(VStack(0,VirtualGrid("single",1,20,10,i=>Panel("tile"),float.MaxValue),Panel("following").Height(20)).Size(100,100));
    s.Arrange(100,100);
    Need(Find(s,"following").Bounds.Y==10&&Find(s,"tile").Bounds.Height==10,"a trailing gap cannot erase the single row");
});
Run("rejected huge viewport does not overwrite an existing deep anchor",()=>{
    var s=new RenderScene();s.Mount(VirtualGrid("deep",100_000,100,40,i=>Panel($"t{i}"),10));s.Arrange(340,130);
    s.ScrollTo(s.ScrollViewports[0].Node,500007);s.Arrange(340,130);bool rejected=false;
    try{s.Arrange(float.MaxValue,float.MaxValue);}catch(InvalidOperationException){rejected=true;}
    s.Arrange(340,130);
    Need(rejected&&s.ScrollViewports[0].Offset==500007&&Has(s,"t30000"),"old anchor survived rejected geometry");
});
Run("bottom clipped viewport can bring final tile into visible area",()=>{
    var s=new RenderScene();int clicked=-1;
    s.Mount(Overlay(Panel("outer").Size(200,100).Overlay().Child(VirtualGrid("clipped",101,90,40,i=>Panel($"t{i}").OnClick(()=>clicked=i),10)
        .Size(200,100).Place(left:0,top:70))).Size(200,100));
    s.Arrange(200,100);var v=s.ScrollViewports[0];Need(v.Bounds.Height==30,"bottom viewport clip");
    Need(s.ScrollTo(v.Node,double.PositiveInfinity),"scroll last");s.Arrange(200,100);
    Click(s,20,85);Need(clicked==100,"last tile visible despite bottom clip");
});
Run("typed drag/drop across independent virtual grid tiles retains source and receiver identity",()=>{
    var s=new RenderScene();int target=-1;int payload=-1;
    s.Mount(VirtualGrid("drag",100_000,100,40,i=>Panel($"t{i}").DragSource(i).DropTarget<int>(from=>{target=i;payload=from;}),10).Height(90));
    s.Arrange(340,90);s.PressPointer(20,15);s.MovePointer(35,15);
    s.MovePointer(145,65);s.ReleasePointer(145,65)?.Invoke();
    Need(target==4&&payload==0&&!s.IsDragging,"actual grid transfer");
});
Run("bad api, no realization for empty / zero viewport / NaN",()=>{
    bool a=false,b=false,c=false,d=false,e=false;
    try{VirtualGrid("x",1,double.NaN,20,i=>Panel());}catch(ArgumentOutOfRangeException){a=true;}
    try{VirtualGrid("x",1,.5,20,i=>Panel());}catch(ArgumentOutOfRangeException){b=true;}
    try{VirtualGrid("x",1,100,0,i=>Panel());}catch(ArgumentOutOfRangeException){c=true;}
    try{VirtualGrid("x",1,100,20,i=>Panel(),double.PositiveInfinity);}catch(ArgumentOutOfRangeException){d=true;}
    try{VirtualGrid("x",1,100,20,null!);}catch(ArgumentNullException){e=true;}
    int enumerated=0;
    IEnumerable<int> Data(){enumerated++;yield return 1;}
    bool f=false;try{GridItems("wrong",Data(),i=>Panel(),100,double.NaN,i=>i);}catch(ArgumentOutOfRangeException){f=true;}
    Need(a&&b&&c&&d&&e&&f&&enumerated==0,"invalid dimensions before enumerating/factory");
    int created=0;var s=new RenderScene();s.Mount(VirtualGrid("empty",0,100,20,i=>{created++;return Panel($"n{i}");}));
    s.Arrange(300,150);Need(created==0 && s.ScrollViewports[0].MaximumOffset==0,"empty");
    s.Mount(VirtualGrid("zero",100,100,20,i=>{created++;return Panel($"n{i}");}));s.Arrange(float.NaN,float.PositiveInfinity);
    Need(created==0 && s.ScrollViewports.IsEmpty,"zero viewport");
});
Run("duplicate IDs, null tile and keyed duplicates reject atomically and retry",()=>{
    int phase=0;var s=new RenderScene();
    s.Mount(VirtualGrid("retry",100,100,30,i=> i==1&&phase==0? null!:
        Panel(phase==1?"same":$"item{i}")).Height(80));
    bool missing=false,duplicate=false,keyed=false;
    try{s.Arrange(330,80);}catch(InvalidOperationException){missing=true;}
    phase=1;s.Arrange(90,30); // only one-column rows; first existing ID and new same ID may coexist initially
    try{s.Arrange(330,80);}catch(InvalidOperationException){duplicate=true;}
    phase=2;s.Arrange(330,80);
    try{GridItems("k",new[]{1,1},i=>Panel(),100,30,i=>i);}catch(ArgumentException){keyed=true;}
    Need(missing&&duplicate&&keyed&&s.Boxes.Length>2,"retry after invalid factory and duplicate key");
});
Run("factory reentry defers composition and remounts safely",()=>{
    var s=new RenderScene();bool once=true;
    s.Mount(VirtualGrid("grid",100_000,100,40,i=>{
        if(once){once=false;s.Mount(Panel("replacement").Size(80));s.Arrange(340,100);}
        return Panel($"row{i}");
    }).Height(100));s.Arrange(340,100);
    Need(Has(s,"replacement")&&!Has(s,"grid")&&s.ScrollViewports.IsEmpty,"FIFO layout transaction");
});
Run("nested horizontal scroll and vertical virtual grid retain independent axes",()=>{
    var s=new RenderScene();int clicked=0;
    s.Mount(HStack(0,VirtualGrid("grid",1000,100,40,i=>Panel($"item{i}").OnClick(()=>clicked=i),10).Size(220,100),Panel().Size(300,100))
        .Size(300,100).Scroll(ScrollAxis.Horizontal));
    s.Arrange(300,100);Need(s.ScrollViewports.Length==2&&s.ScrollViewports[1].Axis==ScrollAxis.Vertical,"separate axes");
    Need(s.ScrollBy(20,20,50),"vertical inner");s.Arrange(300,100);
    Need(s.ScrollBy(20,20,60,ScrollAxis.Horizontal),"horizontal outer");s.Arrange(300,100);
    Need(s.ScrollViewports[0].Offset==60&&s.ScrollViewports[1].Offset==50,"no crossed axis offset");
    Click(s,80,15);Need(clicked==3,"visible tile after both scrolls");
});
Run("mask clips tile hits and projected viewport has actual geometry",()=>{
    var s=new RenderScene();int hits=0;
    s.Mount(VirtualGrid("mask",30,50,40,i=>Panel($"t{i}").Background("#FF0000").OnClick(()=>hits++),0).Size(100,80).Mask(GroupMask.Diamond));
    s.Arrange(100,80,renderer);Click(s,2,2);Need(hits==0,"diamond corner no hit");Click(s,45,25);Need(hits==1,"diamond center hit");
    s.Mount(Panel().Size(360,210).Overlay().Child(VirtualGrid("angled",100,90,40,i=>Panel($"t{i}").Background("#FF0000").OnClick(()=>hits++),10)
        .Size(300,100).Place(left:30,top:40).Rotate(y:22).Perspective(400)));
    s.Arrange(360,210,renderer);var box=Find(s,"t1");Click(s,box.ProjectedBounds.X+box.ProjectedBounds.Width/2,box.ProjectedBounds.Y+box.ProjectedBounds.Height/2);
    Need(hits==2,"projected tile picking");
});
Run("cold layout memory independent of logical count at same viewport",()=>{
    (long Bytes,int Live,int Created) Cold(int count){
        int created=0;long begin=GC.GetAllocatedBytesForCurrentThread();var s=new RenderScene();
        s.Mount(VirtualGrid("cold",count,100,40,i=>{created++;return Panel($"t{i}");},10).Height(110));s.Arrange(340,110);
        return (GC.GetAllocatedBytesForCurrentThread()-begin,s.Boxes.Length-1,created);
    }
    Cold(100);Cold(100_000);var small=Cold(100);var huge=Cold(100_000);
    Need(small.Live==huge.Live&&small.Created==huge.Created&&huge.Bytes<small.Bytes+1024,"cold allocations independent of logical count");
    Console.WriteLine($"cold 100 items: {small.Live} live tiles, {small.Bytes} B; cold 100k: {huge.Live} live tiles, {huge.Bytes} B");
});
Run("warm arrange + small scroll: bounded visible components and 0B managed",()=>{
    int created=0;var s=new RenderScene();
    s.Mount(VirtualGrid("hot",100_000,100,40,i=>{created++;return Panel($"t{i}");},10).Height(110));
    s.Arrange(340,110);var node=s.ScrollViewports[0].Node;
    s.ScrollTo(node,501);s.Arrange(340,110);
    void Sweep(){for(int i=0;i<512;i++){s.ScrollTo(node,i%2==0?502:501);s.Arrange(340,110);}}
    Sweep();Sweep();int beforeRows=created;long before=GC.GetAllocatedBytesForCurrentThread();
    Sweep();long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Need(bytes==0&&beforeRows==created&&!s.NeedsBindingPoll&&!s.HasActiveAnimations,"warm no allocation/creation/idle clock "+bytes);
    int high=0;int begin=created;long bytesBefore=GC.GetAllocatedBytesForCurrentThread();var watch=System.Diagnostics.Stopwatch.StartNew();
    for(int i=0;i<600;i++){s.ScrollTo(node,i*1130);s.Arrange(340,110);high=Math.Max(high,s.Boxes.Length);}
    var ms=watch.Elapsed.TotalMilliseconds;long movingBytes=GC.GetAllocatedBytesForCurrentThread()-bytesBefore;
    Need(high<=16 && created-begin<600*16,"bounded realized window");
    Console.WriteLine($"512 warm offset+arranges = {bytes} B; 600 jumps on 100k items: {high-1} peak live tiles, {created-begin} factory calls, {movingBytes} B thread allocations, {ms:F1} ms");
});
Console.WriteLine($"AdaptiveGrid: {passed} passed, {failed} failed.");return failed==0?0:1;
