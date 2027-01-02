using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

int passed=0,failed=0;
void Need(bool value,string name){if(!value)throw new Exception(name);}
void Run(string name,Action action){try{action();passed++;Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+" "+e.Message+"\n"+e.StackTrace);}}
RenderNode Node(RenderScene scene,string id){foreach(var b in scene.Boxes)if(b.Node.Id==id)return b.Node;throw new Exception(id);}
LayoutBox Box(RenderScene scene,string id){foreach(var b in scene.Boxes)if(b.Node.Id==id)return b;throw new Exception(id);}
RenderScene Deck(Action<int> onDrop,Action? cancel=null,Func<int,bool>? accepts=null,string? preview=null){
    var s=new RenderScene();
    s.Mount(HStack("row",0,Button("origin").Text("Pick").Size(80,60).DragSource(7,preview,cancel),
        Panel("dest").Size(80,60).DropTarget(onDrop,accepts)).Size(160,60));s.Arrange(160,60);return s;
}
void Pick(RenderScene s){Need(s.PressPointer(20,20),"press");s.MovePointer(30,20);Need(s.IsDragging,"drag started");}
void Release(RenderScene s,float x,float y){s.ReleasePointer(x,y)?.Invoke();}

Run("typed transfer, predicate and no click-through",()=>{
    int amount=0,cancel=0,checks=0;
    var s=Deck(i=>amount=i,()=>cancel++,i=>{checks++;return i==7;},"Move");
    Pick(s);s.MovePointer(110,20);
    Need(s.AcceptedDropTarget==Node(s,"dest") && s.DragPreview is {Accepted:true},"target accepted");
    Release(s,110,20);
    Need(amount==7 && cancel==0 && checks>=2 && !s.IsDragging && s.DragPreview is null,"commit once");
    Release(s,110,20);Need(amount==7,"duplicate release ignored");
});
Run("small motion clicks; large release alone can drop",()=>{
    int clicks=0,drops=0,cancel=0;var s=new RenderScene();
    s.Mount(HStack(0,Button("drag").Size(80,60).OnClick(()=>clicks++).DragSource("text",onCancel:()=>cancel++),
        Panel("drop").Size(80,60).DropTarget<string>(_=>drops++)).Size(160,60));s.Arrange(160,60);
    s.PressPointer(20,20);s.MovePointer(23,20);Release(s,23,20);
    Need(clicks==1 && drops==0 && cancel==0,"ordinary tap");
    s.PressPointer(20,20);Release(s,110,20);
    Need(clicks==1 && drops==1 && cancel==0,"release-only crossing");
});
Run("empty, rejected, wrong type and self reject",()=>{
    int cancel=0,drop=0;
    var s=Deck(_=>drop++,()=>cancel++,_=>false);Pick(s);s.MovePointer(110,20);
    Need(s.AcceptedDropTarget is null,"reject predicate");Release(s,110,20);
    Pick(s);Release(s,-10,20);Need(cancel==2 && drop==0,"outside canceled");
    s.Mount(HStack(0,Panel("origin").Size(80,60).DragSource(7,onCancel:()=>cancel++).DropTarget<int>(_=>drop++),
        Panel("other").Size(80,60).DropTarget<double>(_=>drop++)).Size(160,60));s.Arrange(160,60);
    Pick(s);Release(s,110,20);Pick(s);Release(s,20,20);
    Need(cancel==4 && drop==0,"type and self");
});
Run("destination nested children receives data, never their click",()=>{
    int target=0,click=0,cancel=0;
    var s=new RenderScene();s.Mount(HStack(0,Panel().Size(80,60).DragSource(4,onCancel:()=>cancel++),
        Panel("slot").Size(80,60).Overlay().DropTarget<int>(v=>target=v)
            .Child(Button("detail").Size(50,50).OnClick(()=>click++))).Size(160,60));s.Arrange(160,60);
    Pick(s);Release(s,100,20);Need(target==4 && click==0 && cancel==0,"ancestor owns");
});
Run("opaque cover, group mask, transparent pass-through",()=>{
    int drop=0,cancel=0;var s=new RenderScene();
    FluentElement Base()=>Panel().Size(180,100).Overlay().Child(
        Panel("source").Size(50,50).Place(left:0,top:0).DragSource(7,onCancel:()=>cancel++),
        Panel("mask").Size(80,80).Place(left:80,top:0).Mask(GroupMask.Diamond).Overlay()
            .Child(Panel("drop").Size(80,80).DropTarget<int>(_=>drop++).Background("#FF0022")));
    s.Mount(Base());s.Arrange(180,100);
    Pick(s);Release(s,82,2);Need(cancel==1 && drop==0,"mask corner not a target");
    Pick(s);Release(s,120,40);Need(drop==1 && cancel==1,"diamond center");
    s.Mount(Base().Child(Panel("cover").Size(80,80).Place(left:80,top:0).Background("#001122")));s.Arrange(180,100);
    Pick(s);Release(s,120,40);Need(drop==1 && cancel==2,"opaque cover blocks even flat destination");
    s.Mount(Base().Child(Panel("cover").Size(80,80).Place(left:80,top:0).Background("#00000000")));s.Arrange(180,100);
    Pick(s);Release(s,120,40);Need(drop==2 && cancel==2,"transparent cover does not block");
});
Run("keyboard navigation, cancel, no repeats",()=>{
    int drops=0,cancel=0;var s=Deck(_=>drops++,()=>cancel++);
    Need(s.FocusNode(Node(s,"origin")),"focus source");
    Need(s.HandleKey(FluentKey.Space) && s.IsDragging && s.DragPreview is null,"pickup");
    Need(s.HandleKey(FluentKey.Space,true) && s.IsDragging,"repeat not drop");
    Need(s.MoveFocus(false) && s.Focused?.Id=="dest","Tab target");
    Need(s.HandleKey(FluentKey.Enter) && drops==1 && !s.IsDragging,"drop by key");
    s.FocusNode(Node(s,"origin"));s.HandleKey(FluentKey.Space);
    Need(s.MoveFocus(false),"focused another destination");
    Need(s.HandleKey(FluentKey.Escape) && cancel==1 && !s.IsDragging && s.Focused?.Id=="origin","escape restores the source focus");
    s.FocusNode(Node(s,"origin"));s.HandleKey(FluentKey.Space);s.MoveFocus(false);
    s.SetActionsAttached(false);Need(cancel==2 && !s.IsDragging,"host teardown");
});
Run("cancel capture, detach, disabled, replacement",()=>{
    int cancel=0,drops=0;var s=Deck(_=>drops++,()=>cancel++);Pick(s);
    Need(s.CancelPointer() && cancel==1 && !s.IsDragging,"capture lost");
    s.CancelPointer();Need(cancel==1,"no duplicate cancel");
    Pick(s);s.Unmount();Need(cancel==2 && !s.IsDragging,"unmount");
    bool enabled=true;
    s.Mount(HStack(0,Panel("source").Size(80,60).Enabled(()=>enabled).DragSource(7,onCancel:()=>cancel++),
        Panel("dest").Size(80,60).DropTarget<int>(_=>drops++)).Size(160,60));s.Arrange(160,60);
    Pick(s);enabled=false;s.RefreshEnabled();Need(cancel==3 && !s.IsDragging,"disabled source cancels");
    Release(s,110,20);Need(drops==0,"no stale release");
    enabled=true;s.RefreshEnabled();Pick(s);s.SetActionsAttached(false);
    Need(cancel==4 && !s.IsDragging,"detached capture");
});
Run("modal blocks old target and restores focus when closed",()=>{
    int drops=0,cancel=0;var s=Deck(_=>drops++,()=>cancel++);Pick(s);s.MovePointer(110,20);
    s.ShowPopup(Panel("dialog").Size(55,40));s.Arrange(160,60);
    Need(cancel==1&&!s.IsDragging,"popup cancels capture");
    Release(s,110,20);Need(drops==0,"no underlying drop");
    Need(s.DismissPopup(),"close");s.Arrange(160,60);
    Need(s.Focused?.Id=="origin","restored popup anchor focus");
    Pick(s);Release(s,110,20);Need(drops==1 && cancel==1,"new pointer interaction");
});
Run("acceptance callback remounts during move and release",()=>{
    int drop=0,cancel=0;RenderScene s=null!;bool armed=true;
    s=Deck(_=>drop++,()=>cancel++,i=>{if(armed){armed=false;s.Mount(Panel("new").Size(40));s.Arrange(160,60);}return true;});
    Pick(s);s.MovePointer(110,20);
    Need(!s.IsDragging && cancel==1 && Node(s,"new") is not null,"move remount");
    Release(s,110,20);Need(drop==0,"no stale release");
    armed=true;s=Deck(_=>drop++,()=>cancel++,i=>{if(armed){armed=false;s.Unmount();}return true;});
    Pick(s);Release(s,110,20);Need(drop==0 && cancel==2 && !s.IsDragging,"release remount");
});
Run("acceptance callback cancellation and disable on release",()=>{
    int drop=0,cancel=0;RenderScene s=null!;
    s=Deck(_=>drop++,()=>cancel++,i=>{s.CancelPointer();return true;});Pick(s);Release(s,110,20);
    Need(drop==0 && cancel==1 && !s.IsDragging,"reentry cancels pending drop");
    bool enabled=true;s=new RenderScene();s.Mount(HStack(0,Panel().Size(80,60).DragSource(6,onCancel:()=>cancel++),
        Panel().Size(80,60).Enabled(()=>enabled).DropTarget<int>(_=>drop++,i=>{enabled=false;s.RefreshEnabled();return true;})).Size(160,60));
    s.Arrange(160,60);Pick(s);Release(s,110,20);
    Need(drop==0 && cancel==2 && !s.IsDragging,"predicate disables the destination");
});
Run("throwing predicate ends capture; next sample cannot resurrect",()=>{
    int drops=0,cancel=0,attempts=0;var s=Deck(_=>drops++,()=>cancel++,i=>{attempts++;throw new InvalidOperationException("predicate");});
    Pick(s);bool threw=false;
    try{s.MovePointer(110,20);}catch(InvalidOperationException e)when(e.Message=="predicate"){threw=true;}
    Need(threw && cancel==1 && attempts==1 && !s.IsDragging && s.Pressed is null,"payload and capture cleared");
    s.MovePointer(112,20);Release(s,110,20);
    Need(drops==0 && cancel==1 && attempts==1 && !s.IsDragging,"failed data drag cannot restart");
});
Run("throwing acceptance + cancel preserve both errors, also on release",()=>{
    foreach(bool onRelease in new[]{false,true}){
        int cancel=0;var s=Deck(_=>{},()=>{cancel++;throw new ArgumentException("cleanup");},
            _=>throw new InvalidOperationException("predicate"));
        Pick(s);bool both=false;
        try{if(onRelease) Release(s,110,20);else s.MovePointer(110,20);}
        catch(AggregateException ex){
            both=ex.InnerExceptions.Count==2 && ex.InnerExceptions[0].Message=="predicate" && ex.InnerExceptions[1].Message=="cleanup";
        }
        Need(both && cancel==1 && s.Pressed is null && !s.IsDragging,"both exceptions preserved and ownership clean");
        s.MovePointer(112,20);Release(s,110,20);
        Need(cancel==1 && !s.IsDragging,"no duplicate terminal notification");
    }
});
Run("cancel callback remounts after failed predicate without old release",()=>{
    int cancel=0,drops=0;RenderScene s=null!;
    s=Deck(_=>drops++,()=>{cancel++;s.Mount(Panel("replacement").Size(100,60));s.Arrange(160,60);},
        _=>throw new InvalidOperationException("predicate"));
    Pick(s);try{s.MovePointer(110,20);}catch(InvalidOperationException e)when(e.Message=="predicate"){}
    Need(cancel==1 && !s.IsDragging && s.Pressed is null && Node(s,"replacement") is not null,"remount from cancellation");
    Release(s,110,20);Need(drops==0 && cancel==1,"old release cannot target replacement");
});
Run("actual reorder and swap in user state; callback can remount",()=>{
    var slots=new List<string>{"A","B","C"};var s=new RenderScene();int transfers=0;
    FluentElement Slot(int i)=>Panel("slot"+i).Size(60,60).Text(slots[i]).DragSource(i)
        .DropTarget<int>(from=>{(slots[i],slots[from])=(slots[from],slots[i]);transfers++;Build();});
    void Build(){s.Mount(HStack(0,Slot(0),Slot(1),Slot(2)).Size(180,60));s.Arrange(180,60);}
    Build();Pick(s);Release(s,145,20);
    Need(slots.SequenceEqual(["C","B","A"]) && transfers==1&&!s.IsDragging,"swap 0->2");
    s.FocusNode(Node(s,"slot0"));s.HandleKey(FluentKey.Space);s.MoveFocus(false);s.HandleKey(FluentKey.Enter);
    Need(slots.SequenceEqual(["B","C","A"])&&transfers==2&&!s.IsDragging,"keyboard reorder");
});
Run("scroll while dragging; clipped target then visible, source retained",()=>{
    int drop=0,cancel=0;var s=new RenderScene();var p=new ScrollPosition();
    s.Mount(VStack("page",0,HStack("rail",0,
        Panel("source").Size(70,50).DragSource(7,onCancel:()=>cancel++),
        Panel().Size(150,50),
        Panel("dest").Size(80,50).DropTarget<int>(v=>drop=v)).Size(120,60).Scroll(ScrollAxis.Horizontal,p),
        Panel().Height(350)).Size(160,100).Scroll());s.Arrange(160,100);Pick(s);
    Need(s.ScrollBy(30,30,200,ScrollAxis.Horizontal),"wheel");s.Arrange(160,100);
    Need(s.IsDragging && p.Offset==180 && cancel==0,"captured source remains mounted offscreen");
    s.MovePointer(70,20);Release(s,70,20);
    Need(drop==7 && !s.IsDragging && cancel==0,"drop on newly visible content");
});
Run("virtual source eviction cannot resurrect a dragged row",()=>{
    int cancel=0,drop=0;var s=new RenderScene();
    s.Mount(HStack(0,VirtualList("rows",1000,40,i=>Panel("row"+i).Height(40).DragSource(i,onCancel:()=>cancel++))
        .Size(80,100),Panel("dest").Size(80,100).DropTarget<int>(_=>drop++)).Size(160,100));
    s.Arrange(160,100);Pick(s);
    var origin=s.DraggedNode;Need(s.ScrollBy(20,20,800),"scroll virtual list");
    s.Arrange(160,100);Need(!s.IsDragging && cancel==1,"source eviction cancels exactly once");
    Release(s,110,20);Need(drop==0 && cancel==1,"old payload cannot leak");
    Need(!s.IsAvailable(origin!),"old row unavailable");
});
Run("keyboard acceptance changes focus, so old intended destination cannot receive",()=>{
    int cancel=0,drop=0;RenderScene s=null!;
    s=Deck(_=>drop++,()=>cancel++,i=>{s.FocusNode(Node(s,"origin"));return true;});
    s.FocusNode(Node(s,"origin"));s.HandleKey(FluentKey.Space);s.MoveFocus(false);s.HandleKey(FluentKey.Enter);
    Need(drop==0 && cancel==1 && s.Focused?.Id=="origin","keyboard focus reentry cancels");
});
Run("resize re-evaluates destination",()=>{
    int drops=0,cancel=0;var s=Deck(_=>drops++,()=>cancel++);Pick(s);s.MovePointer(110,20);
    Need(s.AcceptedDropTarget is not null,"initial target");
    s.Arrange(60,60);Need(s.AcceptedDropTarget is null,"hidden outside reduced viewport");
    Release(s,110,20);Need(drops==0 && cancel==1,"drop is clipped");
});
Run("projected target uses actual hit region",()=>{
    int val=0,cancel=0;var s=new RenderScene();s.SetHardwareCardsEnabled(true);
    s.Mount(Panel().Size(240,180).Overlay().Child(
        Panel("source").Size(50,50).Place(left:0,top:0).DragSource(7,onCancel:()=>cancel++),
        Panel("target").Size(110,90).Place(left:100,top:60).Rotate(y:35).Perspective(300).Background("#224466").DropTarget<int>(v=>val=v)));
    s.Arrange(240,180);var box=Box(s,"target");
    Pick(s);Release(s,box.ProjectedBounds.X+box.ProjectedBounds.Width/2,box.ProjectedBounds.Y+box.ProjectedBounds.Height/2);
    Need(val==7 && cancel==0,"plane projected center");
});
Run("preview is real pixels at four scales, no retained ghost",()=>{
    using var renderer=new SkiaRenderer();var s=Deck(_=>{},preview:"ABC");Pick(s);s.MovePointer(100,10);
    foreach(float dpi in new[]{1f,1.25f,1.5f,2f}){
        using var image=new SKBitmap((int)(160*dpi),(int)(60*dpi));using var canvas=new SKCanvas(image);
        canvas.Clear(SKColors.Transparent);canvas.Scale(dpi);renderer.Draw(canvas,s);
        // Badge constrained within bounds. A known green edge proves actual rendering.
        bool green=false;for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++){var c=image.GetPixel(x,y);green|=c.Green==96&&c.Red==17&&c.Blue==65;}
        Need(green,"preview pixels "+dpi);
        Need(!s.CanRedrawRegion,"active preview disables partial region");
    }
    s.CancelPointer();
    using var img=new SKBitmap(160,60);using var cv=new SKCanvas(img);cv.Clear(SKColors.Transparent);renderer.Draw(cv,s);
    for(int y=0;y<60;y++)for(int x=0;x<160;x++){var c=img.GetPixel(x,y);Need(!(c.Green==96&&c.Red==17&&c.Blue==65),"ghost pixel");}
});
Run("no steady pointer move allocations or animation clock",()=>{
    var s=Deck(_=>{},preview:"Move");Pick(s);
    void moves(){for(int i=0;i<4096;i++)s.MovePointer(90+i%10,20);}
    moves();moves();long before=GC.GetAllocatedBytesForCurrentThread();moves();long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
    Need(bytes==0,"warm move allocated "+bytes+" B");
    s.CancelPointer();Need(!s.HasActiveAnimations&&!s.NeedsBindingPoll,"no idle demand");
    Console.WriteLine("4096 warm pointer moves: "+bytes+" B");
});
Run("invalid contracts and typed value validation",()=>{
    bool a=false,b=false,c=false;
    try{Panel().DragSource(1,threshold:float.NaN);}catch(ArgumentOutOfRangeException){a=true;}
    try{new RenderScene().Mount(Panel().DragSource(1).OnDrag(_=>{}));}catch(InvalidOperationException){b=true;}
    try{Panel().DropTarget<int>(null!);}catch(ArgumentNullException){c=true;}
    Need(a&&b&&c,"bad API inputs rejected");
});
Console.WriteLine($"DragDrop tests: {passed} passed, {failed} failed.");return failed==0?0:1;
