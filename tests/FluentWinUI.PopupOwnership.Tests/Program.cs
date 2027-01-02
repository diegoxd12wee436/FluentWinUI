using FluentWinUI.Hosting;
using FluentWinUI.Presets;
using FluentWinUI.Presets.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

int failures=0,count=0;
void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException(detail);}
void Case(string name, Action body){
    count++;Flyout.Created.Clear();Flyout.OnHide=null;FluentHost.OnMount=null;
    try{body();Console.WriteLine($"PASS {name}");}catch(Exception e){failures++;Console.WriteLine($"FAIL {name}: {e.GetType().Name}: {e.Message}");}
}
PresetStage Stage()=>new(_=>{},()=>{},()=>new(400,300));
void Only(string name){
    var visible=Flyout.Created.Where(x=>x.Visible).ToArray();
    Require(visible.Length==1 && (visible[0].Content as FluentHost)?.Root?.Id==name,"visible="+string.Join(",",visible.Select(x=>(x.Content as FluentHost)?.Root?.Id??"<no content>")));
}
Case("reopen from FrameDemand cancels stale close and return-focus",()=>{
    using var s=Stage();var m=s.Menu("m",MenuMotion.ContextMenu,"Hi");
    m.Open();s.Advance(TimeSpan.FromSeconds(1));bool first=true;int closed=0;List<string> focus=[];
    s.FrameDemand+=on=>{if(on && first){first=false;m.Open();}};m.CloseRequested+=()=>closed++;m.FocusRequested+=focus.Add;
    m.Close();Require(m.IsOpen&&closed==0&&focus.Count==0,$"open={m.IsOpen} closed={closed} focus={string.Join(',',focus)}");
});
Case("close while opening never focuses closed palette query",()=>{
    using var s=Stage();var m=s.Menu("m",MenuMotion.CommandPalette,"Hi");List<string> focus=[];m.FocusRequested+=focus.Add;
    s.FrameDemand+=on=>{if(on)m.Close();};m.Open();Require(!m.IsOpen&&focus.SequenceEqual(new[]{"m-toggle"}),string.Join(',',focus));
});
Case("multicast close handler reopening cancels stale subscribers and focus",()=>{
    using var s=Stage();s.ReducedMotion=true;var m=s.Menu("m",MenuMotion.CommandPalette,"Hi");m.Open();
    m.CloseRequested+=m.Open;int late=0;m.CloseRequested+=()=>late++;List<string> focus=[];m.FocusRequested+=focus.Add;m.Close();
    Require(m.IsOpen&&late==0&&focus.SequenceEqual(new[]{"m-query"}),$"late={late} focus={string.Join(',',focus)}");
});
Case("ABA close->open->close delivers only latest close",()=>{
    using var s=Stage();var m=s.Menu("m",MenuMotion.ContextMenu,"Hi");m.Open();s.Advance(TimeSpan.FromSeconds(1));bool once=true;int close=0;
    s.FrameDemand+=on=>{if(on&&once){once=false;m.Open();m.Close();}};m.CloseRequested+=()=>close++;m.Close();
    Require(!m.IsOpen && close==1,$"close={close}");
});
Case("switch A->B interrupted by A.CloseRequested->C",()=>{
    using var v=new PresetWindowView();var anchor=new FrameworkElement();v.Stage.ReducedMotion=true;
    var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");var c=v.Stage.Menu("c",MenuMotion.ContextMenu,"C");
    v.ShowPopup(anchor,a);a.CloseRequested+=()=>v.ShowPopup(anchor,c);v.ShowPopup(anchor,b);Only("c");
    c.Close();Require(!Flyout.Created.Any(f=>f.Visible),"old close must never hide a different flyout");
});
Case("switch during menu.Open skips abandoned ShowAt",()=>{
    using var v=new PresetWindowView();var anchor=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.CommandPalette,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");
    a.FocusRequested+=id=>{if(id=="a-query")v.ShowPopup(anchor,b);};v.ShowPopup(anchor,a);Only("b");Require(Flyout.Created[0].ShowCount==0,"abandoned ShowAt");
});
Case("old Mount exception cannot release a newer owner",()=>{
    using var v=new PresetWindowView();var anchor=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");
    FluentHost.OnMount=()=>{v.ShowPopup(anchor,b);throw new InvalidOperationException("fixture mount failure");};
    try{v.ShowPopup(anchor,a);}catch(InvalidOperationException e) when(e.Message=="fixture mount failure"){}
    Only("b");
});
Case("Remove during opening abandons current surface",()=>{
    using var v=new PresetWindowView();var a=v.Stage.Menu("a",MenuMotion.CommandPalette,"A");a.FocusRequested+=_=>v.Stage.Remove(a);v.ShowPopup(new(),a);
    Require(Flyout.Created.All(f=>!f.Visible && f.Content==null),"orphan surface/content");
});
Case("remove active popup releases it and subsequent handlers",()=>{
    using var v=new PresetWindowView();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");v.ShowPopup(new(),a);v.Stage.Remove(a);
    Require(Flyout.Created.All(f=>!f.Visible && f.Content==null),"removed popup retained");
});
Case("retire context, accelerator and scroll registrations immediately",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var sv=new ScrollViewer();
    var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.CommandPalette,"B");var c=v.Stage.Menu("c",MenuMotion.HideOnScrollBar,"C");
    v.AttachContextMenu(t,a);v.AttachCommandPalette(t,b);v.AttachScrollBar(sv,c);var retired=t.KeyboardAccelerators.Single();
    Require(t.ContextListeners==1&&sv.Listeners==1,"registration control");v.Stage.Remove(a);v.Stage.Remove(b);v.Stage.Remove(c);
    Require(!t.Context().Handled&&!retired.Press().Handled&&t.ContextListeners==0&&sv.Listeners==0&&t.KeyboardAccelerators.Count==0,"stale input registration");
});
Case("old native notifications cannot target the newer palette",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.CommandPalette,"B");
    v.ShowPopup(t,a);var ahead=Flyout.Created[0].DelayedOpened();var behind=Flyout.Created[0].DelayedClosed();v.ShowPopup(t,b);int focus=v.FocusLog.Count;ahead();behind();
    Only("b");Require(v.FocusLog.Count==focus,"late Opened focused B");
});
Case("disposing owner during replacement does not resurrect popup",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");
    v.ShowPopup(t,a);a.CloseRequested+=v.Dispose;v.ShowPopup(t,b);Require(Flyout.Created.All(f=>!f.Visible&&f.Content==null),"popup after dispose");
});
Case("same menu reopened during native hide belongs to newer surface",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");
    v.ShowPopup(t,a);Flyout.OnHide=()=>v.ShowPopup(t,a);v.ShowPopup(t,b);Only("a");Require(a.IsOpen,"new owner of same model closed");
});
Case("normal show, same-owner no-op, dismiss, then show another",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.CommandPalette,"A");var b=v.Stage.Menu("b",MenuMotion.ContextMenu,"B");
    v.ShowPopup(t,a);v.ShowPopup(t,a);Require(Flyout.Created.Count==1 && v.FocusLog.Count>0 && v.FocusLog.All(id=>id=="a-query"),"normal command focus");Only("a");
    Flyout.Created.Single().Hide();Require(!a.IsOpen,"dismiss");v.ShowPopup(t,b);Only("b");v.Dispose();Require(Flyout.Created.All(f=>!f.Visible&&f.Content==null),"normal release");
});
Case("queued focus is scoped to original flyout, even when menu ID reused",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();
    var a=v.Stage.Menu("again",MenuMotion.CommandPalette,"A");v.ShowPopup(t,a);
    v.Stage.Remove(a);var b=v.Stage.Menu("again",MenuMotion.CommandPalette,"B");v.ShowPopup(t,b);v.FlushFocus();
    using var control=new PresetWindowView();var single=control.Stage.Menu("again",MenuMotion.CommandPalette,"B");control.ShowPopup(t,single);
    Require(v.FocusLog.Count==control.FocusLog.Count,$"replacement received {v.FocusLog.Count} focus requests, control received {control.FocusLog.Count}");
});
Case("late focus subscribers do not receive abandoned query after close",()=>{
    using var s=Stage();s.ReducedMotion=true;var m=s.Menu("q",MenuMotion.CommandPalette,"A");
    m.FocusRequested+=id=>{if(id=="q-query")m.Close();};List<string> last=[];m.FocusRequested+=last.Add;
    m.Open();Require(last.SequenceEqual(new[]{"q-toggle"}),"focus="+string.Join(',',last));
});
Case("nested scroll did not resurrect stale offset history",()=>{
    using var s=Stage();s.ReducedMotion=true;var m=s.Menu("bar",MenuMotion.HideOnScrollBar,"A");
    bool once=true;m.CloseRequested+=()=>{if(once){once=false;m.ScrollTo(0);}};
    m.ScrollTo(100);Require(m.IsOpen,"nested scroll to top should show");
    m.ScrollTo(20);Require(!m.IsOpen,"new offset from top should hide");
});
Case("stage subscribers never receive stale global focus after a nested close",()=>{
    using var s=Stage();s.ReducedMotion=true;var menu=s.Menu("q",MenuMotion.CommandPalette,"A");List<string> last=[];
    s.FocusRequested+=id=>{if(id=="q-query")menu.Close();};s.FocusRequested+=last.Add;
    menu.Open();Require(last.SequenceEqual(new[]{"q-toggle"}),"last focus="+string.Join(',',last));
});
Case("dispose cleans registrations even when application's close handler throws",()=>{
    var v=new PresetWindowView();var t=new FrameworkElement();var menu=v.Stage.Menu("ctx",MenuMotion.ContextMenu,"C");
    v.AttachContextMenu(t,menu);v.ShowPopup(t,menu);menu.CloseRequested+=()=>throw new FormatException("fixture close");
    bool propagated=false;try{v.Dispose();}catch(FormatException e) when(e.Message=="fixture close"){propagated=true;}
    Require(propagated&&!v.Stage.Owns(menu)&&t.ContextListeners==0&&Flyout.Created.All(f=>f.Content==null&&!f.Visible),
        $"propagated={propagated} owned={v.Stage.Owns(menu)} listeners={t.ContextListeners}");
});
Case("512 mixed switches / reentry / ID reuse / old native events (seed 1319)",()=>{
    using var v=new PresetWindowView();v.Stage.ReducedMotion=true;var t=new FrameworkElement();var random=new Random(1319);
    PresetMenu Make(int i)=>v.Stage.Menu("m"+i,i%2==0?MenuMotion.ContextMenu:MenuMotion.CommandPalette,"one","two");
    var menus=Enumerable.Range(0,6).Select(Make).ToArray();List<(Flyout Surface,Action Opened,Action Closed)> captured=[];
    for(int step=0;step<512;step++){
        int index=random.Next(menus.Length);var m=menus[index];
        switch(random.Next(8)){
            case 0:case 1:case 2:v.ShowPopup(t,m);break;
            case 3:m.Close();break;
            case 4:v.Stage.Remove(m);menus[index]=Make(index);break;
            case 5:Flyout.Created.LastOrDefault(f=>f.Visible)?.Hide();break;
            case 6:
                var old=captured.Where(c=>!c.Surface.Visible).ToArray();
                if(old.Length>0){var stale=old[random.Next(old.Length)];stale.Opened();stale.Closed();}
                break;
            case 7:
                v.ShowPopup(t,m);var next=menus[(index+1)%menus.Length];var winner=menus[(index+2)%menus.Length];
                void Reopen(){m.CloseRequested-=Reopen;v.ShowPopup(t,winner);}
                m.CloseRequested+=Reopen;v.ShowPopup(t,next);Only(winner.Id);break;
        }
        for(int i=captured.Count;i<Flyout.Created.Count;i++){var f=Flyout.Created[i];captured.Add((f,f.DelayedOpened(),f.DelayedClosed()));}
        var visible=Flyout.Created.Where(f=>f.Visible).ToArray();
        Require(visible.Length<=1 && Flyout.Created.Where(f=>!f.Visible).All(f=>f.Content==null),$"orphan surface at step {step}");
        if(visible.Length==1){var id=(visible[0].Content as FluentHost)?.Root?.Id;Require(menus.Any(menu=>menu.Id==id&&menu.IsOpen&&v.Stage.Owns(menu)),$"invalid visible owner at {step}");}
        v.FlushFocus();
    }
});
Case("old close's return-focus is never sent into a different popup",()=>{
    using var v=new PresetWindowView();var t=new FrameworkElement();var a=v.Stage.Menu("a",MenuMotion.ContextMenu,"A");
    var b=v.Stage.Menu("b",MenuMotion.CommandPalette,"B");v.ShowPopup(t,a);v.FlushFocus();
    a.CloseRequested+=()=>v.ShowPopup(t,b);a.Close();Only("b");
    Require(v.FocusLog.Count>0 && v.FocusLog.All(id=>id=="b-query"),"new popup received "+string.Join(',',v.FocusLog));
});
Console.WriteLine($"Ownership: {count-failures}/{count}");return failures==0?0:1;
