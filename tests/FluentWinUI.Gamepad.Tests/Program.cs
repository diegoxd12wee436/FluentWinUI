using FluentWinUI.Core;
using FluentWinUI.Gamepad;
using static FluentWinUI.Core.Fluent;

int checks = 0;
void Check(bool good, string name)
{
    checks++;
    if (!good) throw new InvalidOperationException(name);
}
var clock = new Clock();
var fake = new Fake();
var actions = new List<(FluentKey, bool)>();
var input = new GamepadNavigator((k, r) => actions.Add((k,r)),clock);
fake.State=new(GamepadButton.Accept);
for(int i=0;i<200;i++)input.Poll(fake);
Check(fake.Reads==0&&actions.Count==0,"disabled navigator does not query source");
input.Enabled=true;
void Poll(GamepadState? state, int ms = 0) { fake.State=state;clock.Tick(ms);input.Poll(fake); }
Poll(new(GamepadButton.Accept));Poll(new(GamepadButton.Accept),1000);Check(actions.Count==0,"connection waits for release");
Poll(null);Poll(new(GamepadButton.Right));Check(actions.Count==0,"reconnection requires neutral");
Poll(default(GamepadState));Poll(new(GamepadButton.Right));
Check(actions.SequenceEqual(new[]{(FluentKey.Right,false)}),"Dpad immediate press");
Poll(new(GamepadButton.Right),349);Check(actions.Count==1,"no early repeat");
Poll(new(GamepadButton.Right),1);Check(actions.Last()==(FluentKey.Right,true) && actions.Count==2,"first repeat at 350ms");
Poll(new(GamepadButton.Right),94);Check(actions.Count==2,"interval not elapsed");
Poll(new(GamepadButton.Right),1);Check(actions.Count==3,"repeat at 95ms");
Poll(new(GamepadButton.Right),5000);Check(actions.Count==4,"hitch skips old repeats");
Poll(new(GamepadButton.Left));Check(actions.Last()==(FluentKey.Left,false),"opposite fresh direction");
Poll(new(GamepadButton.Left|GamepadButton.Right));Check(actions.Count==5,"contradictory cancels");
Poll(new(GamepadButton.Left|GamepadButton.Up,.8,-.8));Check(actions.Last()==(FluentKey.Up,false),"Dpad overrides stick and resolves diagonal");
Poll(default(GamepadState));Poll(new(GamepadButton.None,.54,0));Check(actions.Count==6,"deadzone prevents drift");
Poll(new(GamepadButton.None,.56,0));Check(actions.Last()==(FluentKey.Right,false)&&actions.Count==7,"stick crosses threshold");
Poll(new(GamepadButton.None,.42,0),350);Check(actions.Last()==(FluentKey.Right,true)&&actions.Count==8,"stick exit hysteresis");
Poll(new(GamepadButton.None,.39,0),1000);Check(actions.Count==8,"stick release");
Poll(new(GamepadButton.None,double.NaN,double.PositiveInfinity));Check(actions.Count==8,"nonfinite input neutral");
Poll(new(GamepadButton.None,0,-.9));Check(actions.Last()==(FluentKey.Down,false),"axis convention");
Poll(new(GamepadButton.Accept|GamepadButton.Right));Poll(new(GamepadButton.Accept|GamepadButton.Right),1000);
Check(actions.Count==10 && actions.Last()==(FluentKey.Enter,false),"accept edge; no repeat or hidden direction");
Poll(new(GamepadButton.Accept|GamepadButton.Back));Check(actions.Last()==(FluentKey.Escape,false),"back edge");
Poll(default(GamepadState));Poll(new(GamepadButton.Accept|GamepadButton.Back));Check(actions.Last()==(FluentKey.Escape,false)&&actions.Count==12,"back wins simultaneous");
Poll(default(GamepadState));Poll(new(GamepadButton.Right));input.Reset();Poll(new(GamepadButton.Right),10000);
Check(actions.Count==13,"deactivation/re-enable requires neutral");
Poll(default(GamepadState));Poll(new(GamepadButton.Back));Poll(null);Poll(new(GamepadButton.Back));Check(actions.Count==14,"disconnection clears back latch");

input.Reset();actions.Clear();
Poll(new(GamepadButton.None,.48));Poll(new(GamepadButton.None,.62));
Check(actions.Count==0,"held stick in hysteresis band cannot arm a fresh connection");
Poll(new(GamepadButton.None,.0));Poll(new(GamepadButton.None,.71,.68));
Check(actions.Last()==(FluentKey.Right,false),"initial dominant axis");
Poll(new(GamepadButton.None,.68,.71),20);Poll(new(GamepadButton.None,.71,.68),30);
Check(actions.Count==1,"diagonal jitter cannot bypass repeat delay");
Poll(new(GamepadButton.None,.45,.9));
Check(actions.Last()==(FluentKey.Up,false)&&actions.Count==2,"new strong axis wins");

// Actual scene navigation is the same entry used by the normal host and its optional adapter.
var scene=new RenderScene(); int main=0, modal=0, custom=0;
void Arrange()=>scene.Arrange(320,240);
scene.Mount(VStack("root",8,HStack(
    Button("Menu",id:"menu").OnClick(()=>main++).OnKey(FluentKey.Enter,()=>custom++),
    Button("Apply",id:"apply").OnClick(()=>main++)),
    Button("Disabled",id:"disabled").Enabled(false).OnClick(()=>main++)));
Arrange();
var real=new GamepadNavigator((k,r)=>{scene.Navigate(k,r,selectInitial:true);Arrange();},clock){Enabled=true};
void Send(GamepadState? state,int ms=0){fake.State=state;clock.Tick(ms);real.Poll(fake);}
void Tap(GamepadButton button){Send(default(GamepadState));Send(new(button));Send(default(GamepadState));}
Tap(GamepadButton.Accept);Check(scene.Focused?.Id=="menu"&&main==0&&custom==0,"no focus selects without activating");
Tap(GamepadButton.Accept);Check(custom==1&&main==0,"custom key overrides activation");
Tap(GamepadButton.Right);Check(scene.Focused?.Id=="apply","directional focus");
Tap(GamepadButton.Down);Check(scene.Focused?.Id=="apply","disabled not focused");
Send(new(GamepadButton.Accept));Send(new(GamepadButton.Accept),1000);
Check(main==1,"one click despite hold");
Send(default(GamepadState));
scene.ShowPopup(VStack("dialog",4,Button("OK",id:"ok").OnClick(()=>modal++),Button("Cancel",id:"cancel").OnClick(()=>modal++)));
Arrange();
Tap(GamepadButton.Right);
Check(scene.Focused?.Id is "ok" or "cancel","modal first focus");
Tap(GamepadButton.Accept);
Check(modal==1&&main==1,"activation stays in modal");
Tap(GamepadButton.Down);
Check(scene.Focused?.Id is "ok" or "cancel","modal spatial focus confined");
Send(new(GamepadButton.Back));Send(new(GamepadButton.Back),1500);
Check(!scene.IsPopupOpen&&scene.Focused?.Id=="apply"&&main==1&&modal==1,"modal closes once and restores prior focus");
Send(null);Send(new(GamepadButton.Accept));Check(main==1,"disconnect prevents click-through");
Send(default(GamepadState));Tap(GamepadButton.Accept);Check(main==2,"reconnect accepts next independent click");
int reads=fake.Reads;
real.Enabled=false;for(int i=0;i<1000;i++)Send(new(GamepadButton.Accept),16);
Check(main==2&&fake.Reads==reads&&scene.Focused?.Id=="apply","deactivation preserves focus and prevents provider reads");
real.Enabled=true;Send(new(GamepadButton.Accept));Check(main==2,"reenable held button cannot activate");
Tap(GamepadButton.Accept);Check(main==3,"reenable independent click");

scene.ShowPopup(Button("Outer dialog", id:"outer-modal").OnClick(()=>modal++));Arrange();
Tap(GamepadButton.Up);
Check(scene.Focused?.Id=="outer-modal","outer modal focus");
scene.ShowPopup(Button("Inner dialog", id:"inner-modal").OnClick(()=>modal++));Arrange();
Tap(GamepadButton.Up);
Check(scene.Focused?.Id=="inner-modal","nested modal focus");
Send(new(GamepadButton.Back));Send(new(GamepadButton.Back),2000);
Check(scene.IsPopupOpen&&scene.Focused?.Id=="outer-modal","one back edge closes only top modal");
Send(default(GamepadState));Tap(GamepadButton.Back);
Check(!scene.IsPopupOpen&&scene.Focused?.Id=="apply","another back closes outer modal and restores original focus");

int hit=0;GamepadNavigator? nested=null;
nested=new((key,repeat)=>{hit++;nested!.Update(new(GamepadButton.Accept));nested.Reset();},clock){Enabled=true};
nested.Update(default);nested.Update(new(GamepadButton.Accept));nested.Update(new(GamepadButton.Accept));
Check(hit==1,"reentrant update/reset cannot dispatch a second action");

var silent=new GamepadNavigator(static (_,_)=>{},clock){Enabled=true};
var noInput=new Fake{State=default(GamepadState)};
for(int i=0;i<1000;i++)silent.Poll(noInput);
long start=GC.GetAllocatedBytesForCurrentThread();
for(int i=0;i<20000;i++)silent.Poll(noInput);
long alloc=GC.GetAllocatedBytesForCurrentThread()-start;
Check(alloc==0,"polling neutral allocates no managed bytes");
Console.WriteLine($"PASS {checks} checks; 20000 neutral fake polls {alloc} managed B; no OS/hardware required.");
sealed class Clock : TimeProvider { long now;public override long TimestampFrequency=>1000;public override long GetTimestamp()=>now;public void Tick(int ms)=>now+=ms;}
sealed class Fake : IGamepadSource { public GamepadState? State;public int Reads;public bool TryRead(out GamepadState state){Reads++;state=State.GetValueOrDefault();return State.HasValue;} }
