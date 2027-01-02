// An actual clock adapter may subscribe after application logic. Its final demand must never be stale.
using FluentWinUI.Presets;
using FluentWinUI.TextPresets;

if(args.Contains("--benchmark"))return ClockBenchmark.Run();

int failures=0,count=0;
void Check(string name,Action body)
{
    count++;
    try{body();Console.WriteLine($"PASS {name}");}
    catch(Exception e){failures++;Console.WriteLine($"FAIL {name}: {e.Message}");}
}
void Expect(List<bool> signals,params bool[] expected)
{
    if(!signals.SequenceEqual(expected))
        throw new InvalidOperationException($"observer received [{string.Join(',',signals)}], expected [{string.Join(',',expected)}]");
}
PresetStage Page()=>new(_=>{},()=>{},()=>new(80,80));
Check("menu: dispose on start does not leave the clock enabled",()=>{
    using var stage=Page();var menu=stage.Menu("menu",MenuMotion.FlipMenu3D,"A");
    List<bool> last=[];stage.FrameDemand+=on=>{if(on)stage.Dispose();};stage.FrameDemand+=last.Add;
    menu.Open();Expect(last,false);
});
Check("3D menu: nested reduced-motion then motion publishes latest once",()=>{
    using var stage=Page();var menu=stage.Menu("menu",MenuMotion.FlipMenu3D,"A");
    bool once=true;List<bool> last=[];
    stage.FrameDemand+=on=>{if(on&&once){once=false;stage.ReducedMotion=true;stage.ReducedMotion=false;menu.Close();}};
    stage.FrameDemand+=last.Add;menu.Open();Expect(last,false,true);
});
Check("text: clear on start stops the clock",()=>{
    using var stage=new TextPresetStage();List<bool> last=[];stage.FrameDemand+=on=>{if(on)stage.Clear();};stage.FrameDemand+=last.Add;
    stage.Text("A",TextMotion.Typewriter,id:"ta");Expect(last,false);
});
Check("text: dispose on start stops the clock",()=>{
    using var stage=new TextPresetStage();List<bool> last=[];stage.FrameDemand+=on=>{if(on)stage.Dispose();};stage.FrameDemand+=last.Add;
    stage.Text("ئAa",TextMotion.SplitHalves,id:"ta");Expect(last,false);
});
Check("text: A->B->A edge is not notified twice",()=>{
    using var stage=new TextPresetStage();bool once=true;List<bool> last=[];
    stage.FrameDemand+=on=>{if(on&&once){once=false;stage.Finish("ta");stage.Replay("ta");}};stage.FrameDemand+=last.Add;
    stage.Text("A",TextMotion.WordStagger,id:"ta");Expect(last,false,true);
});
Check("ordinary clocks still start/stop once",()=>{
    using var stage=Page();var menu=stage.Menu("m",MenuMotion.ContextMenu,"A");List<bool> clock=[];stage.FrameDemand+=clock.Add;
    menu.Open();stage.Advance(TimeSpan.FromSeconds(1));Expect(clock,true,false);
    using var labels=new TextPresetStage();clock.Clear();labels.FrameDemand+=clock.Add;
    labels.Text("A",TextMotion.Typewriter,id:"a");labels.Finish("a");Expect(clock,true,false);
});
foreach(bool keyboard in new[]{false,true})
    Check("authored tilted page: "+(keyboard?"keyboard":"pointer")+" selection reopens menu without stealing focus",()=>AuthoredPage.Run(keyboard));
Console.WriteLine($"Clock ownership: {count-failures}/{count}");return failures==0?0:1;
