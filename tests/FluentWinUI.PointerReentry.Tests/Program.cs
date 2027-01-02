using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;

var failures = new List<string>();
int checks = 0;
void Check(bool ok,string name)
{
    checks++;
    if(!ok){failures.Add(name);Console.Error.WriteLine("FAIL: "+name);}
}
RenderNode Find(RenderScene s,string id)
{
    foreach(var b in s.Boxes)if(b.Node.Id==id)return b.Node;
    throw new Exception("Missing "+id);
}
(float X,float Y) Centre(RenderScene s,string id)
{
    foreach(var b in s.Boxes)if(b.Node.Id==id)return (b.Bounds.X+b.Bounds.Width/2,b.Bounds.Y+b.Bounds.Height/2);
    throw new Exception("Missing "+id);
}
void Arrange(RenderScene s)=>s.Arrange(300,140);
bool Click(RenderScene s,(float X,float Y) p)
{
    if(!s.PressPointer(p.X,p.Y))return false;
    var activation=s.ReleasePointer(p.X,p.Y);
    activation?.Invoke();return activation!=null;
}
void LogHover(List<string> trace,string id,ElementPointerEvent e)
{
    if(e.Kind is ElementPointerEventKind.Entered or ElementPointerEventKind.Exited)trace.Add($"{id}:{e.Kind}");
}

// A novice can rebuild a menu/card from an Exited handler. The intermediate
// hover that never received Entered must not receive Exited; replacement enters once.
{
    var s=new RenderScene();var trace=new List<string>();
    s.Mount(Panel("row").Size(280,80).HStack(8).Child(
        Button("a").Size(80,48).OnPointer(e=>
        {
            LogHover(trace,"a",e);
            if(e.Kind==ElementPointerEventKind.Exited)
            {
                s.Mount(Button("new").Size(280,80).OnPointer(n=>LogHover(trace,"new",n)));
                Arrange(s);
            }
        }),
        Button("b").Size(80,48).OnPointer(e=>LogHover(trace,"b",e))));
    Arrange(s);var a=Centre(s,"a");var b=Centre(s,"b");
    s.MovePointer(a.X,a.Y);s.MovePointer(b.X,b.Y);
    Check(trace.SequenceEqual(["a:Entered","a:Exited","new:Entered"]),"hover remount event order: "+string.Join(',',trace));
    Check(s.Hovered?.Id=="new","replacement hover matches live scene");
    s.LeavePointer();
    Check(trace.Count(x=>x=="new:Exited")==1,"one exit for replacement");
}
// Capture may be canceled while the hit element is entering, before it is pressed.
{
    var s=new RenderScene();var kinds=new List<ElementPointerEventKind>();int clicks=0;bool cancel=true;
    s.Mount(Button("a").Size(140,48).OnPointer(e=>
    {
        kinds.Add(e.Kind);
        if(e.Kind==ElementPointerEventKind.Entered&&cancel){cancel=false;s.CancelPointer();}
    }).OnClick(()=>clicks++));
    Arrange(s);var p=Centre(s,"a");bool consumed=s.PressPointer(p.X,p.Y);
    s.ReleasePointer(p.X,p.Y)?.Invoke();
    Check(!consumed&&s.Pressed is null&&s.Focused is null&&clicks==0,"cancel while entering must not subsequently focus/capture");
    Check(!kinds.Contains(ElementPointerEventKind.Canceled)&&!kinds.Contains(ElementPointerEventKind.Pressed),"no canceled event without a preceding press: "+string.Join(',',kinds));
    Check(Click(s,p)&&clicks==1,"fresh press after early cancellation");
}
// Focus observers can cancel an interaction before a control writes its value.
{
    var s=new RenderScene();var changes=new List<double>();
    s.Mount(ValueSlider("v",10).Size(180,40).OnChange(changes.Add));Arrange(s);
    var n=Find(s,"v");bool cancel=true;
    s.FocusChanged+=()=>{if(cancel){cancel=false;s.CancelPointer();}};
    var p=Centre(s,"v");bool consumed=s.PressPointer(p.X+50,p.Y);
    Check(!consumed&&s.Pressed is null&&n.Control!.Value==10&&changes.Count==0,
        $"canceled focus observer still mutated slider: {n.Control!.Value}; {string.Join(',',changes)}");
    Check(s.ReleasePointer(p.X+50,p.Y) is null,"canceled slider cannot reactivate");
    s.PressPointer(p.X+50,p.Y);s.ReleasePointer(p.X+50,p.Y)?.Invoke();
    Check(n.Control!.Value>10&&changes.Count==1,"next valid slider action");
}
// Raw Released can reject a click, even if its node remains available.
{
    var s=new RenderScene();int clicks=0;bool cancel=true;
    s.Mount(Button("a").Size(160,40).OnPointer(e=>
    {
        if(e.Kind==ElementPointerEventKind.Released&&cancel){cancel=false;s.CancelPointer();}
    }).OnClick(()=>clicks++));Arrange(s);
    var p=Centre(s,"a");s.PressPointer(p.X,p.Y);var result=s.ReleasePointer(p.X,p.Y);result?.Invoke();
    Check(result==null&&clicks==0,"cancel from release callback leaked click");
    Check(Click(s,p)&&clicks==1,"next valid release after callback cancel");
}
// A Released callback can start another interaction on a still-mounted node.
// The old action may not activate after this newer pointer sequence starts.
{
    var s=new RenderScene();int first=0,second=0;bool nested=true;
    s.Mount(Panel("row").Size(280,65).HStack(8).Child(
        Button("a").Size(90,48).OnPointer(e=>
        {
            if(e.Kind==ElementPointerEventKind.Released&&nested)
            {nested=false;var q=Centre(s,"b");s.PressPointer(q.X,q.Y);}
        }).OnClick(()=>first++),
        Button("b").Size(90,48).OnClick(()=>second++)));Arrange(s);
    var a=Centre(s,"a");var b=Centre(s,"b");s.PressPointer(a.X,a.Y);
    var result=s.ReleasePointer(a.X,a.Y);result?.Invoke();
    Check(result==null&&first==0&&s.Pressed?.Id=="b","newer press did not supersede old released activation");
    s.ReleasePointer(b.X,b.Y)?.Invoke();
    Check(first==0&&second==1,"only newer press activates");
}
// Nested pointer move supersedes the earlier event. The outer drag may not
// overwrite the final position or replay a stale sample after the inner one.
{
    var s=new RenderScene();var deltas=new List<float>();var ends=new List<float>();bool nested=true;
    s.Mount(Button("drag").Size(180,60).OnPointer(e=>
    {
        if(e.Kind==ElementPointerEventKind.Moved&&nested&&s.Pressed is not null)
        {nested=false;s.MovePointer(e.SceneX+55,e.SceneY);}
    }).OnDrag(d=>deltas.Add(d.DeltaX),d=>ends.Add(d.DeltaX)));Arrange(s);
    var p=Centre(s,"drag");s.PressPointer(p.X,p.Y);s.MovePointer(p.X+15,p.Y);
    Check(deltas.SequenceEqual([70f]),"nested move stale drag samples: "+string.Join(',',deltas));
    Check(s.ReleasePointer(p.X+70,p.Y) is null&&ends.SequenceEqual([70f]),"drag ends at newest input");
}
// End and swipe can coexist when unmodified. An End handler that cancels
// the input sequence prevents the following swipe callback from escaping.
{
    var s=new RenderScene();int ends=0,swipes=0,cancels=0,clicks=0;bool cancel=true;
    s.Mount(Button("drag").Size(180,60).OnClick(()=>clicks++)
        .OnDrag(_=>{},_=>{ends++;if(cancel){cancel=false;s.CancelPointer();}},()=>cancels++)
        .OnSwipe(SwipeDirection.Right,()=>swipes++,minimumDistance:24));Arrange(s);
    var p=Centre(s,"drag");s.PressPointer(p.X,p.Y);s.MovePointer(p.X+35,p.Y);
    Check(s.ReleasePointer(p.X+35,p.Y) is null&&ends==1&&swipes==0&&cancels==0&&clicks==0,
        $"End cancellation allowed stale swipe: end={ends}, swipe={swipes}, cancel={cancels}, click={clicks}");
    s.PressPointer(p.X,p.Y);s.MovePointer(p.X+35,p.Y);s.ReleasePointer(p.X+35,p.Y);
    Check(ends==2&&swipes==1&&cancels==0,"unmodified drag+swipe still coexists");
}
// Single-pointer contract: a raw second press while capture is down is ignored,
// as in the native host. Original gesture receives its terminal event.
{
    var s=new RenderScene();int ends=0,cancels=0,bClicks=0;
    s.Mount(Panel("row").Size(280,65).HStack(8).Child(
        Button("a").Size(90,48).OnDrag(_=>{},_=>ends++,()=>cancels++),
        Button("b").Size(90,48).OnClick(()=>bClicks++)));Arrange(s);
    var a=Centre(s,"a");var b=Centre(s,"b");
    s.PressPointer(a.X,a.Y);s.MovePointer(a.X+20,a.Y);
    Check(!s.PressPointer(b.X,b.Y)&&s.Pressed?.Id=="a","duplicate press stole active capture");
    Check(s.ReleasePointer(a.X+25,a.Y) is null&&ends==1&&cancels==0&&bClicks==0,"original gesture receives one end");
    Check(Click(s,b)&&bClicks==1,"fresh independent click");
}
// The old geometry still exists in the cancellation callback of Mount.
// Starting a new press on those doomed nodes is not allowed.
{
    var s=new RenderScene();int oldClicks=0,newClicks=0;bool attempted=false;
    s.Mount(Button("old").Size(160,48).OnPointer(e=>
    {
        if(e.Kind!=ElementPointerEventKind.Canceled)return;
        attempted=s.PressPointer(e.SceneX,e.SceneY);
        s.ReleasePointer(e.SceneX,e.SceneY)?.Invoke();
    }).OnClick(()=>oldClicks++));Arrange(s);
    var p=Centre(s,"old");s.PressPointer(p.X,p.Y);
    s.Mount(Button("new").Size(160,48).OnClick(()=>newClicks++));Arrange(s);
    Check(!attempted&&oldClicks==0&&s.Pressed is null,"cancellation during Mount re-pressed and activated doomed node");
    Check(Click(s,Centre(s,"new"))&&newClicks==1,"fresh mounted node accepts input");
}
// A nested move is not itself a cancellation: it may update hover, but cannot
// deliver raw Moved before raw Pressed or change the original press coordinates.
{
    var s=new RenderScene();var trace=new List<(ElementPointerEventKind Kind,float X)>();bool nested=true;
    s.Mount(Button("a").Size(160,48).OnPointer(e=>
    {
        trace.Add((e.Kind,e.SceneX));
        if(e.Kind==ElementPointerEventKind.Entered&&nested)
        {nested=false;s.MovePointer(e.SceneX+20,e.SceneY);}
    }));Arrange(s);
    var p=Centre(s,"a");Check(s.PressPointer(p.X,p.Y),"nested movement did not cancel the original press");
    s.ReleasePointer(p.X+20,p.Y);
    int i=trace.FindIndex(e=>e.Kind==ElementPointerEventKind.Pressed);
    Check(i>=0&&trace[i].X==p.X&&!trace.Take(i).Any(e=>e.Kind==ElementPointerEventKind.Moved),
        "nested Entered move preceded Pressed or changed its coordinates: "+string.Join(',',trace));
}
// Re-layout during raw movement preserves a visible capture and reports its
// current local coordinates. Hiding that captured node then cancels it once.
{
    var s=new RenderScene();bool above=true,visible=true;int steps=0,cancels=0,ends=0,rawCancels=0;
    var points=new List<ElementPointerPosition>();
    s.Mount(Panel("root").Size(220,100).VStack(0).Child(
        Panel("above").Size(180,20).Visible(()=>above),
        Button("drag").Size(180,60).Visible(()=>visible).OnPointer(e=>
        {
            if(e.Kind==ElementPointerEventKind.Canceled)rawCancels++;
            if(e.Kind!=ElementPointerEventKind.Moved||s.Pressed is null)return;
            if(++steps==1)above=false;else visible=false;
            Arrange(s);
        }).OnDrag(d=>points.Add(d.Position),_=>ends++,()=>cancels++)));
    Arrange(s);var p=Centre(s,"drag");s.PressPointer(p.X,p.Y);
    s.MovePointer(p.X+20,p.Y);
    Check(s.Pressed?.Id=="drag"&&points.Count==1&&Math.Abs(points[0].Y-p.Y)<.1f,
        "visible re-layout must preserve capture with refreshed local position");
    s.MovePointer(p.X+30,p.Y);
    Check(s.Pressed is null&&cancels==1&&rawCancels==1&&points.Count==1,
        "hidden target cancels raw/drag once during re-layout");
    Check(s.ReleasePointer(p.X+30,p.Y) is null&&ends==0,"canceled gesture cannot end or click later");
}
// A successful wheel or direct scroll used to drop the pressed bit only. A
// captured drag on a still-visible row could then continue and end/swipe.
// Both scroll kinds must terminate that same interaction; no-op scrolls do not.
foreach(bool virtualRows in new[]{false,true})
foreach(bool wheel in new[]{false,true})
{
    var s=new RenderScene();int motion=0,ends=0,cancels=0,rawCancels=0,rawReleases=0,swipes=0,clicks=0,nextClicks=0;
    FluentElement Drag()=>Button("drag").Size(160,60).OnClick(()=>clicks++)
        .OnPointer(e=>
        {
            if(e.Kind==ElementPointerEventKind.Canceled)rawCancels++;
            if(e.Kind==ElementPointerEventKind.Released)rawReleases++;
        }).OnDrag(_=>motion++,_=>ends++,()=>cancels++).OnSwipe(SwipeDirection.Right,()=>swipes++,minimumDistance:24);
    FluentElement Next()=>Button("next").Size(160,60).OnClick(()=>nextClicks++);
    var root=virtualRows
        ?VirtualList("list",6,60,i=>i==0?Drag():i==1?Next():Panel($"tail-{i}").Height(60)).Size(220,100)
        :Panel("list").Size(220,100).VStack(0).Scroll().Child(Drag(),Next(),Panel("tail").Height(240));
    s.Mount(root);Arrange(s);
    var owner=s.ScrollViewports[0].Node;var p=Centre(s,"drag");string tag=$"{(virtualRows?"virtual":"ordinary")}/{(wheel?"wheel":"direct")}";
    var q=(X:p.X+30,Y:p.Y);
    Check(s.PressPointer(p.X,p.Y)&&s.MovePointer(q.X,q.Y)&&motion==1,"recognized scroll test drag "+tag);
    Check(!s.ScrollTo(owner,0)&&!s.ScrollBy(q.X,q.Y,-15)&&s.Pressed?.Id=="drag"&&cancels==0&&rawCancels==0,
        "no-op/clamped scroll preserves capture "+tag);
    bool changed=wheel?s.ScrollBy(q.X,q.Y,15):s.ScrollTo(owner,15);
    Check(changed&&s.Pressed is null&&cancels==1&&rawCancels==1,
        $"scroll failed to terminate immediately {tag}: drag cancel={cancels}, raw cancel={rawCancels}");
    Arrange(s);
    Check(s.Hovered?.Id=="drag","scroll refresh retains actual pointer position "+tag);
    s.MovePointer(q.X+5,q.Y);
    var activation=s.ReleasePointer(q.X+5,q.Y);activation?.Invoke();
    Check(activation==null&&motion==1&&ends==0&&cancels==1&&rawCancels==1&&rawReleases==0&&clicks==0&&swipes==0,
        $"stale gesture after scroll {tag}: moves={motion}, ends={ends}, swipe={swipes}, releases={rawReleases}");
    Check(Click(s,Centre(s,"next"))&&nextClicks==1,"fresh visible row activates after scroll "+tag);
}
// A canceled callback can place the pointer elsewhere synchronously. The old
// wheel event must not replace those newer coordinates at the end of ScrollBy.
{
    var s=new RenderScene();int cancel=0;
    var list=Panel("list").Size(140,100).VStack(0).Scroll().Child(
        Button("drag").Size(120,60).OnPointer(e=>
        {
            if(e.Kind==ElementPointerEventKind.Canceled)
            {cancel++;var outside=Centre(s,"outside");s.MovePointer(outside.X,outside.Y);}
        }).OnDrag(_=>{}),
        Panel("tail").Height(240));
    s.Mount(Panel("row").Size(290,110).HStack(10).Child(list,Button("outside").Size(120,60)));
    Arrange(s);var p=Centre(s,"drag");
    s.PressPointer(p.X,p.Y);s.MovePointer(p.X+20,p.Y);
    Check(s.ScrollBy(p.X+20,p.Y,18)&&cancel==1,"wheel must cancel captured handler");
    Arrange(s);
    Check(s.Hovered?.Id=="outside"&&s.Pressed is null,"reentrant wheel cancellation must preserve newest pointer");
    Check(s.ReleasePointer(p.X+20,p.Y) is null,"old release after redirected wheel is harmless");
}
// Page scroll transfers focus to a real viewport, but if cancel callback
// replaces the tree it must never assign logical focus to that removed owner.
{
    var s=new RenderScene();int cancel=0;
    s.Mount(Panel("list").Size(220,100).VStack(0).Scroll().Child(
        Button("drag").Size(160,60).OnPointer(e=>
        {
            if(e.Kind!=ElementPointerEventKind.Canceled)return;
            cancel++;
            s.Mount(Button("replacement").Size(170,55));
            Arrange(s);s.FocusNode(Find(s,"replacement"));
        }).OnDrag(_=>{}),
        Panel("tail").Height(350)));
    Arrange(s);var p=Centre(s,"drag");
    s.PressPointer(p.X,p.Y);s.MovePointer(p.X+25,p.Y);
    Check(s.ScrollFocusedPage(true)&&cancel==1&&s.Focused?.Id=="replacement"&&s.VisibleFocus?.Id=="replacement",
        "page scroll cannot refocus owner removed by cancellation callback");
}

// FocusChanged is the same public event consumed by host automation. When a
// programmatic request follows pointer focus, observers must see the logical
// target with correct modality; a nested mouse press must not inherit its ring.
{
    var s=new RenderScene();
    s.Mount(Panel("row").Size(280,70).HStack(5).Child(
        Button("mouse").Size(80,40).OnClick(()=>{}),
        Button("requested").Size(80,40).OnClick(()=>{}),
        Button("disabled").Size(80,40).Enabled(false)));
    Arrange(s);var p=Centre(s,"mouse");Check(Click(s,p),"setup pointer focus");
    Check(s.Focused?.Id=="mouse"&&s.VisibleFocus is null,"mouse focus starts logical but not keyboard visible");
    Check(!s.FocusNode(Find(s,"disabled"))&&s.VisibleFocus is null,"rejected programmatic focus cannot change modality");
    bool redirect=true,observedProgrammatic=false,observedMouse=false;
    s.FocusChanged+=()=>
    {
        if(redirect&&s.Focused?.Id=="requested")
        {
            redirect=false;observedProgrammatic=s.VisibleFocus?.Id=="requested";
            Click(s,p);
        }
        else if(s.Focused?.Id=="mouse")observedMouse=s.VisibleFocus is null;
    };
    Check(s.FocusNode(Find(s,"requested"))&&observedProgrammatic&&observedMouse,
        "focus observer should see correct modality before each notification");
    Check(s.Focused?.Id=="mouse"&&s.VisibleFocus is null,"programmatic focus return overwrote newer mouse modality");
    Check(s.MoveFocus(false)&&s.Focused?.Id=="requested"&&s.VisibleFocus?.Id=="requested",
        "real keyboard navigation restores visible focus afterward");
}

// Release has already taken its local snapshot of capture when the raw
// callback runs. A scroll initiated at this boundary still invalidates that
// interaction, although the scene no longer has an active capture field.
{
    var s=new RenderScene();int clicks=0,scrolls=0;bool first=true;
    s.Mount(Panel("list").Size(220,100).VStack(0).Scroll().Child(
        Button("row").Size(160,60).OnClick(()=>clicks++).OnPointer(e=>
        {
            if(e.Kind!=ElementPointerEventKind.Released)return;
            var v=s.ScrollViewports[0];
            if(first){first=false;if(s.ScrollTo(v.Node,15))scrolls++;}
            else Check(!s.ScrollTo(v.Node,v.Offset),"no-op scroll from Released preserves pending click");
        }),
        Panel("tail").Height(300)));
    Arrange(s);var p=Centre(s,"row");s.PressPointer(p.X,p.Y);var action=s.ReleasePointer(p.X,p.Y);action?.Invoke();
    Check(scrolls==1&&action is null&&clicks==0,"scroll from raw Released must invalidate already-snapshotted click");
    Arrange(s);Check(Click(s,Centre(s,"row"))&&clicks==1,"next press after scroll from Released works");
}
// End may initiate programmatic viewport movement. This is a newer effective
// scroll transaction, so a swipe from the already-ended gesture must not escape.
{
    var s=new RenderScene();int ends=0,swipes=0,cancels=0;
    s.Mount(Panel("list").Size(220,100).VStack(0).Scroll().Child(
        Button("drag").Size(160,60).OnDrag(_=>{},_=>{ends++;s.ScrollTo(s.ScrollViewports[0].Node,15);},()=>cancels++)
            .OnSwipe(SwipeDirection.Right,()=>swipes++,minimumDistance:24),
        Panel("tail").Height(300)));
    Arrange(s);var p=Centre(s,"drag");s.PressPointer(p.X,p.Y);s.MovePointer(p.X+35,p.Y);
    Check(s.ReleasePointer(p.X+35,p.Y) is null&&ends==1&&swipes==0&&cancels==0,
        "scroll from drag End must not dispatch stale swipe after completed end");
}

// Another wheel step from a canceled callback is a newer scroll. Offsets
// accumulate, cancellation is delivered once, and the newest coords win.
{
    var s=new RenderScene();int rawCancels=0,dragCancels=0;bool nested=false;
    s.Mount(Panel("list").Size(220,100).VStack(0).Scroll().Child(
        Button("drag").Size(160,60).OnPointer(e=>
        {
            if(e.Kind!=ElementPointerEventKind.Canceled)return;
            rawCancels++;nested=s.ScrollBy(30,5,20);
        }).OnDrag(_=>{},onCancel:()=>dragCancels++),
        Button("next").Size(160,60),Panel("tail").Height(240)));
    Arrange(s);var p=Centre(s,"drag");
    s.PressPointer(p.X,p.Y);s.MovePointer(p.X+30,p.Y);
    Check(s.ScrollBy(p.X+30,p.Y,15)&&nested&&rawCancels==1&&dragCancels==1,
        "nested wheel scroll terminates old capture once");
    Arrange(s);
    Check(s.ScrollViewports[0].Offset==35&&s.Hovered?.Id=="drag"&&s.Pressed is null,
        "nested wheel composes offset while preserving its newest pointer coordinates");
}
// Nested PageDown from cancel similarly composes the scroll operation rather
// than re-terminating capture. Focus ends on the live scroll owner.
{
    var s=new RenderScene();int cancels=0;bool nested=false;
    s.Mount(Panel("list").Size(220,100).VStack(0).Scroll().Child(
        Button("drag").Size(160,60).OnPointer(e=>
        {
            if(e.Kind!=ElementPointerEventKind.Canceled)return;
            cancels++;nested=s.ScrollFocusedPage(true);
        }),
        Panel("tail").Height(420)));
    Arrange(s);var p=Centre(s,"drag");s.PressPointer(p.X,p.Y);
    Check(s.ScrollFocusedPage(true)&&nested&&cancels==1,"nested PageDown from raw cancel");
    Arrange(s);
    Check(s.ScrollViewports[0].Offset==200&&s.Focused?.Id=="list"&&s.VisibleFocus?.Id=="list"&&s.Pressed is null,
        "nested PageDown composes offsets and retains only live viewport focus");
}

Console.WriteLine($"pointer-reentry checks={checks}; failures={failures.Count}");
return failures.Count==0?0:1;
