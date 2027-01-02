using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

namespace FluentWinUI.Presets;

public readonly record struct PresetViewport(float Width, float Height, float Scale = 1);

/// <summary>Single UI-thread owner. Show/Transition take named page factories; frames are requested only during motion.</summary>
public sealed partial class PresetStage : IDisposable
{
    readonly Action<FluentElement> mount;
    readonly Action invalidate;
    readonly Func<PresetViewport> viewport;
    readonly Func<FluentPalette> palette;
    readonly PagePainter painter=new();
    readonly List<PresetMenu> menus=[];
    FluentElement? current;
    long revision,menuRevision,demandRevision,focusRevision;
    bool Stale(long ticket)=>disposed || ticket!=revision;
    FluentElement? pending;
    SKImage? from, to;
    PresetViewport captured;
    FluentPalette? capturedPalette;
    double elapsed, duration;
    PageMotion effect;
    string? transitionLabel;
    bool disposed, reduced, running;
    public event Action<bool>? FrameDemand;
    public event Action? Settled;
    /// <summary>Optional exact transient pixels of the outgoing live scene. Return a newly owned image (disposed by stage) or null to use declarative capture.</summary>
    public Func<PresetViewport,SKImage?>? CaptureOutgoing {get;set;}
    public event Action<string>? FocusRequested;
    // The host also needs the sender; IDs can be reused by a later popup.
    internal event Action<PresetMenu,string>? MenuFocusRequested;
    public bool IsTransitioning => pending != null;
    public bool NeedsFrames => running;
    public string? LastFallback { get; private set; }
    public bool ReducedMotion
    {
        get=>reduced;
        set { Check(); reduced=value; if(value){var ticket=revision; foreach(var m in menus.ToArray()){m.Finish();if(Stale(ticket)||!reduced)return;} Settle(); if(Stale(ticket)||!reduced)return; Sync(); if(!Stale(ticket)&&reduced)invalidate();} }
    }

    public PresetStage(Action<FluentElement> mount, Action invalidate, Func<PresetViewport> viewport, Func<FluentPalette>? palette=null)
    { this.mount=mount??throw new ArgumentNullException(nameof(mount)); this.invalidate=invalidate??throw new ArgumentNullException(nameof(invalidate)); this.viewport=viewport??throw new ArgumentNullException(nameof(viewport)); this.palette=palette??(()=>FluentPalette.Light); }

    public PresetMenu Menu(string id, MenuMotion pattern, params string[] labels)
        => MenuItems(id,pattern,Array.ConvertAll(labels ?? throw new ArgumentNullException(nameof(labels)),static s=>new PresetItem(s)));
    public PresetMenu MenuItems(string id, MenuMotion pattern, params PresetItem[] items)
    {
        Check(); if(menus.Exists(m=>m.Id==id))throw new ArgumentException("Duplicate menu id.",nameof(id));
        var menu=new PresetMenu(id,pattern,items,Wake,()=>reduced); menu.FocusRequested+=id=>ForwardFocus(menu,id); menus.Add(menu);menuRevision++; return menu;
    }
    void ForwardFocus(PresetMenu menu,string id)
    {
        var state=menu.OpenRevision;var ticket=++focusRevision;
        MenuFocusRequested?.Invoke(menu,id);
        foreach(var notify in Delegate.EnumerateInvocationList(FocusRequested))
        {
            if(ticket!=focusRevision||!menu.IsCurrent(state))return;
            notify(id);
        }
    }
    public bool Owns(PresetMenu menu)=>!disposed && menus.Contains(menu);
    public bool Remove(PresetMenu menu) { Check(); if(!menus.Remove(menu))return false;menuRevision++;menu.Detach();Sync();return true; }
    public void Show(Func<FluentElement> page)
    {
        Check(); ArgumentNullException.ThrowIfNull(page); var ticket=++revision; var root=page()??throw new InvalidOperationException("Page returned null.");
        if(Stale(ticket))return; mount(root);if(Stale(ticket))return; current=root; pending=null; Clear(); LastFallback=null; Sync(); if(!Stale(ticket))Settled?.Invoke();
    }
    public void Transition(Func<FluentElement> page, PageMotion motion, int durationMs=380,string? label=null)
    {
        Check();ArgumentNullException.ThrowIfNull(page); if(!Enum.IsDefined(motion))throw new ArgumentOutOfRangeException(nameof(motion));
        if(durationMs is <0 or >60000)throw new ArgumentOutOfRangeException(nameof(durationMs));
        if(current==null || reduced || durationMs==0) { Show(page); return; }
        // Finish the previous navigation first. No chain of retained scenes or leaked surface can accumulate.
        var ticket=++revision;Settle();if(Stale(ticket))return;
        if(reduced){Show(page);return;}
        var previous=current!;
        var vp=viewport();if(Stale(ticket))return;
        var pal=palette();if(Stale(ticket))return;LastFallback=null;
        if(!Dimensions(vp,out int w,out int h)) LastFallback="viewport-budget";
        SKImage? a=null,b=null;
        try
        {
            if(LastFallback==null&&!reduced)
            {
                // Snapshot the ACTUAL authored outgoing builder before creating the new page.
                // Reusing an animation id in the destination cannot invalidate the outgoing capture.
                a=CaptureOutgoing?.Invoke(vp);if(Stale(ticket))return;
                if(!reduced)
                {
                    if(a!=null && (a.Width!=w||a.Height!=h)){a.Dispose();a=null;}
                    a??=Snapshot(previous,vp,w,h,pal);
                    if(Stale(ticket))return;
                    if(a==null)LastFallback="native-editor-or-surface";
                }
            }
            var dst=page()??throw new InvalidOperationException("Page returned null."); if(Stale(ticket))return;
            if(LastFallback==null&&!reduced){b=Snapshot(dst,vp,w,h,pal);if(Stale(ticket))return;if(b==null)LastFallback="native-editor-or-surface";}
            // User callbacks (including a factory or paint during a capture) may
            // turn on reduced motion after the transition was requested.
            if(reduced||LastFallback!=null) { MountLive(dst,ticket);return; }
            var frame=Panel("preset-page-motion").Draw(Paint);
            mount(frame);if(Stale(ticket))return;
            if(reduced){MountLive(dst,ticket);return;}
            pending=dst; current=dst;from=a;to=b;a=b=null;captured=vp;capturedPalette=pal;effect=motion;transitionLabel=label;duration=durationMs;elapsed=0;
            Sync(); if(!Stale(ticket))invalidate();
        }
        finally {a?.Dispose();b?.Dispose();}
    }
    void MountLive(FluentElement root,long ticket)
    {
        if(reduced)LastFallback=null;
        mount(root);if(Stale(ticket))return;current=root;Sync();if(!Stale(ticket))Settled?.Invoke();
    }
    static bool Dimensions(PresetViewport v,out int w,out int h)
    {
        w=h=0;
        if(!float.IsFinite(v.Width)||!float.IsFinite(v.Height)||!float.IsFinite(v.Scale)||v.Width<=0||v.Height<=0||v.Scale<=0)return false;
        double x=Math.Ceiling((double)v.Width*v.Scale),y=Math.Ceiling((double)v.Height*v.Scale);
        if(x>8192||y>8192||x*y>4194304)return false;w=(int)x;h=(int)y;return true;
    }
    static SKImage? Snapshot(FluentElement root,PresetViewport v,int w,int h,FluentPalette palette)
    {
        using var renderer=new SkiaRenderer(); var scene=new RenderScene{Palette=palette};
        try
        {
            scene.Mount(root);scene.Arrange(v.Width,v.Height,renderer);
            foreach(ref readonly var box in scene.Boxes) if(box.Node.TextBox!=null && !box.IsHidden)return null;
            using var surface=SKSurface.Create(new SKImageInfo(w,h,SKColorType.Rgba8888,SKAlphaType.Premul));
            if(surface==null)return null;
            surface.Canvas.Clear(SKColors.Transparent);surface.Canvas.Scale(v.Scale);renderer.Draw(surface.Canvas,scene);
            return surface.Snapshot();
        } finally {scene.Unmount();}
    }
    void Paint(SkiaDrawingContext ctx)
    { if(shared!=null)shared.Draw(ctx.Canvas,(float)(elapsed/duration)); else if(from!=null && to!=null)painter.Draw(ctx.Canvas,from,to,ctx.Width,ctx.Height,effect,(float)(elapsed/duration),transitionLabel); }
    public void Advance(TimeSpan delta)
    {
        Check(); if(delta<TimeSpan.Zero)throw new ArgumentOutOfRangeException(nameof(delta)); if(!running)return;
        var ticket=revision;
        if(pending!=null)
        {
            elapsed=Math.Min(duration,elapsed+delta.TotalMilliseconds);
            bool finish=elapsed>=duration;
            if(!finish){finish=viewport()!=captured;if(Stale(ticket))return;}
            if(!finish){finish=!ReferenceEquals(palette(),capturedPalette);if(Stale(ticket))return;}
            if(finish)Settle();
        }
        if(Stale(ticket))return;
        var menuTicket=menuRevision;
        for(int i=0;i<menus.Count;i++){
            menus[i].Advance(delta.TotalMilliseconds);if(Stale(ticket))return;
            // A deferred focus callback may remove/add a menu. Resume the new list next tick.
            if(menuTicket!=menuRevision)break;
        }
        Sync(); if(!Stale(ticket))invalidate();
    }
    /// <summary>On resize/DPI/theme change, restore live layout immediately, never stretch a stale snapshot indefinitely.</summary>
    public void ViewChanged() { Check();var ticket=revision;Settle();if(!Stale(ticket))invalidate(); }
    void Settle()
    {
        if(pending==null)return;
        var next=pending;var ticket=revision;
        // A mount callback may synchronously navigate again. Detach the old
        // transaction before calling it, but keep its owned captures until
        // mount succeeds. A transient exception can then retry on the next
        // frame rather than leaving an empty transition panel permanently.
        var oldFrom=from;var oldTo=to;var oldShared=shared;var oldLabel=transitionLabel;
        pending=null;from=to=null;shared=null;transitionLabel=null;
        try {mount(next);}
        catch
        {
            if(!Stale(ticket))
            {
                pending=next;from=oldFrom;to=oldTo;shared=oldShared;transitionLabel=oldLabel;
                oldFrom=oldTo=null;oldShared=null;elapsed=duration;
                Sync();
            }
            throw;
        }
        finally {oldFrom?.Dispose();oldTo?.Dispose();oldShared?.Dispose();}
        if(Stale(ticket))return;Sync();if(!Stale(ticket))Settled?.Invoke();
    }
    void Clear() {shared?.Dispose();shared=null;from?.Dispose();to?.Dispose();from=to=null;transitionLabel=null;}
    void Wake() { if(disposed)return;var ticket=revision;Sync();if(!Stale(ticket))invalidate(); }
    void Sync()
    {
        bool next=pending!=null || menus.Exists(static m=>m.IsAnimating);
        if(next==running)return;
        running=next;var ticket=++demandRevision;
        foreach(var notify in Delegate.EnumerateInvocationList(FrameDemand))
        {
            if(ticket!=demandRevision)break; // A nested edge has already delivered the newer state.
            notify(next);
        }
    }
    void Check()=>ObjectDisposedException.ThrowIf(disposed,this);
    public void Dispose()
    {
        if(disposed)return;
        // The owner is tearing down its host: never remount a stale page during shutdown.
        disposed=true;pending=null;Clear();foreach(var m in menus)m.Detach();menus.Clear();try{Sync();}finally{painter.Dispose();current=null;FrameDemand=null;Settled=null;FocusRequested=null;MenuFocusRequested=null;CaptureOutgoing=null;SharedSourceScene=null;}
    }
}
