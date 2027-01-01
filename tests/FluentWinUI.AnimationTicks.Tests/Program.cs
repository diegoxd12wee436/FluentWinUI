using FluentWinUI.Hosting;
using FluentWinUI.Presets;
using FluentWinUI.TextPresets;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;
using System.Diagnostics;

int checks = 0;
void Check(bool value, string name)
{
    checks++;
    if (!value) throw new InvalidOperationException(name);
}
const long Ticks = TimeSpan.TicksPerSecond;
long FrameAt(int i,int num,int den) => (long)((Int128)i*Ticks*den/num);

// Real stages under the SAME pacer/owner. The fake clock replaces only WinUI's
// opportunities. Both stage state machines and capture paths are production code.
foreach (var (num,den) in new[] {(60,1),(120,1),(144,1),(240,1),(60000,1001)})
foreach(bool battery in new[] {false,true})
{
    var clock=new TestTime(); var pacer=new FramePacer();
    int demandChanges=0, pageCalls=0, textCalls=0, finalMounts=0, activations=0;
    long pageElapsed=0, textElapsed=0, pageEnd=-1, textEnd=-1;
    var scene=new RenderScene();using var renderer=new SkiaRenderer();
    var owner=new AnimationTicks(clock,static ()=>{},()=>demandChanges++);
    owner.SetReady(true);
    using var page=new PresetStage(root=>{
        scene.Mount(root);scene.Arrange(180,90,renderer);
        if(scene.Boxes[0].Node.Id=="b")finalMounts++;
    },static ()=>{},static ()=>new PresetViewport(180,90));
    using var text=new TextPresetStage();
    using var pageLease=owner.Create(dt=>{pageCalls++;pageElapsed+=dt.Ticks;page.Advance(dt);});
    using var textLease=owner.Create(dt=>{textCalls++;textElapsed+=dt.Ticks;text.Advance(dt);});
    page.FrameDemand+=pageLease.SetActive;text.FrameDemand+=textLease.SetActive;
    try {
        page.Show(()=>Panel("a").Bg("#113355"));
        page.Transition(()=>Button("Final",()=>activations++,id:"b").Size(120,40).AutomationName("Final action"),
            Enum.GetValues<PageMotion>()[0],1000);
        _=text.Text("AETHER",TextMotion.Typewriter,1000,"text");
        Check(page.NeedsFrames && text.IsActive && demandChanges==1,"Both stages did not share a demand transition.");
        for(int i=1;clock.Now<Ticks*2;i++)
        {
            clock.Now=FrameAt(i,num,den);
            if(pacer.ShouldRender(clock.Now,battery,true))
            {
                bool both=page.NeedsFrames && text.IsActive;
                owner.Advance();
                if(both)Check(pageElapsed==textElapsed && pageCalls==textCalls,"Stages diverged under shared cadence.");
            }
            Check(!pacer.ShouldRender(clock.Now,battery,true),"Duplicated compositor frame.");
            if(pageEnd<0&&!page.NeedsFrames)pageEnd=clock.Now;
            if(textEnd<0&&!text.IsActive)textEnd=clock.Now;
            if(!owner.HasActive)break;
        }
        Check(!page.NeedsFrames&&!text.IsActive&&!owner.HasActive,"Demand did not stop after both stages completed.");
        Check(pageEnd==textEnd && pageEnd>=Ticks && pageEnd<=Ticks+Ticks/20,"Wall duration changed with pacing.");
        Check(demandChanges==2,"Expected exactly one start and one stop for two clients.");
        Check(!owner.Advance(),"Idle owner must not invoke callbacks.");
        Check(finalMounts==1 && scene.Boxes[0].Node.Id=="b" && scene.Boxes[0].Node.AutomationName=="Final action",
            "Transition final semantic root was not mounted exactly once.");
        var rect=scene.Boxes[0].Bounds;float x=rect.X+rect.Width/2,y=rect.Y+rect.Height/2;
        Check(scene.PressPointer(x,y),"Final button cannot receive input.");
        scene.ReleasePointer(x,y)?.Invoke();
        Check(activations==1,"Final button did not signal exactly one action.");
        Console.WriteLine($"{num}/{den} {(battery?"saver":"performance")}: {pageCalls} page/{textCalls} text advances; endpoint {pageEnd/(double)Ticks:F6}s.");
    }
    finally { page.FrameDemand-=pageLease.SetActive;text.FrameDemand-=textLease.SetActive; }
}

// Interruption: offscreen/host unload freezes every participant. A new active
// client must not inherit the elapsed time of an earlier one.
{
    var clock=new TestTime();int changes=0, aCalls=0,bCalls=0;long aTicks=0,bTicks=0;
    var owner=new AnimationTicks(clock,static ()=>{},()=>changes++);
    using var a=owner.Create(dt=>{aCalls++;aTicks+=dt.Ticks;});
    using var b=owner.Create(dt=>{bCalls++;bTicks+=dt.Ticks;});
    a.SetActive(true);
    clock.Now=Ticks*5;
    Check(!owner.Advance() && aCalls==0,"Unloaded stage advanced.");
    owner.SetReady(true);
    clock.Now+=Ticks/4;
    b.SetActive(true);
    owner.Advance();
    Check(aTicks==Ticks/4 && bTicks==0,"Late participant inherited another clock.");
    clock.Now+=Ticks/4;owner.Advance();
    Check(aTicks==Ticks/2 && bTicks==Ticks/4,"Participants did not preserve their own elapsed start.");
    owner.SetReady(false);
    clock.Now+=Ticks*20;
    Check(!owner.Advance(),"Hidden/minimized host advanced.");
    owner.SetReady(true);clock.Now+=Ticks/4;owner.Advance();
    Check(aTicks==3*Ticks/4&&bTicks==Ticks/2,"Hidden time leaked into animation.");
    a.SetActive(false); clock.Now+=Ticks;owner.Advance();
    Check(aCalls==3&&bCalls==3,"Paused lease still advanced.");
    a.SetActive(true);clock.Now+=Ticks/4;owner.Advance();
    Check(aTicks==Ticks&&bTicks==7*Ticks/4,"Restart caught up while inactive.");
    a.Dispose();b.Dispose();Check(changes==2&&!owner.HasActive&&!owner.Advance(),"Dispose left demand.");
}

// Replace/dispose stages inside a callback, including activation of a new lease.
// The new registration begins next tick and removed leases never receive old ticks.
{
    var clock=new TestTime();int aCount=0,bCount=0,cCount=0;
    var owner=new AnimationTicks(clock,static ()=>{},static ()=>{});
    owner.SetReady(true);
    AnimationTickLease? a=null,b=null,c=null;
    a=owner.Create(dt=>{aCount++;b!.Dispose();a!.Dispose();c=owner.Create(_=>cCount++);c.SetActive(true);Check(!owner.Advance(),"Nested advance not excluded.");});
    b=owner.Create(_=>bCount++);
    a.SetActive(true);b.SetActive(true);clock.Now+=1000;owner.Advance();
    Check(aCount==1&&bCount==0&&cCount==0,"Reentrant replacement advanced a removed/new participant.");
    clock.Now+=1000;owner.Advance();
    Check(cCount==1,"Replacement did not begin on next opportunity.");
    c!.Dispose();Check(!owner.HasActive&&!owner.Advance(),"Replacement disposal left work.");
}

// Freeze/restore during a frame must abort remaining clients for the old epoch.
{
    var clock=new TestTime();int second=0;
    var owner=new AnimationTicks(clock,static ()=>{},static ()=>{});owner.SetReady(true);
    using var a=owner.Create(_=>{owner.SetReady(false);owner.SetReady(true);});
    using var b=owner.Create(_=>second++);
    a.SetActive(true);b.SetActive(true);clock.Now=100;owner.Advance();
    Check(second==0,"Reentrant unload still ticked removed epoch.");
    a.Dispose();clock.Now=200;owner.Advance();Check(second==1,"Restored participant did not advance.");
    b.Dispose();
}

// A fault must deactivate its lease without retaining orphan demand.
{
    var clock=new TestTime();var owner=new AnimationTicks(clock,static ()=>{},static ()=>{});
    owner.SetReady(true);using var lease=owner.Create(_=>throw new InvalidOperationException("fixture"));
    lease.SetActive(true);clock.Now=5;
    try { owner.Advance(); throw new Exception("Expected fault."); }
    catch(InvalidOperationException ex) when(ex.Message=="fixture") {}
    Check(!owner.HasActive&&!owner.Advance(),"Failed participant remained subscribed.");
}

// The owner itself must not allocate managed memory on steady-state ticks.
{
    var clock=new TestTime();var owner=new AnimationTicks(clock,static ()=>{},static ()=>{});
    owner.SetReady(true);using var a=owner.Create(static _=>{});using var b=owner.Create(static _=>{});
    a.SetActive(true);b.SetActive(true);
    for(int i=0;i<20_000;i++){clock.Now+=1000;owner.Advance();}
    long before=GC.GetAllocatedBytesForCurrentThread();long start=Stopwatch.GetTimestamp();
    for(int i=0;i<100_000;i++){clock.Now+=1000;owner.Advance();}
    double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
    Check(allocated==0,"Owner hot loop allocated memory.");
    Console.WriteLine($"100,000 shared clock advances {ms:F2} ms / {allocated} B managed (owner only).");
}
Console.WriteLine($"PASS {checks} clock/stage assertions.");

sealed class TestTime:TimeProvider
{
    public long Now;
    public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
    public override long GetTimestamp()=>Now;
}
