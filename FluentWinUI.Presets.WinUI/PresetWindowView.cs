using FluentWinUI.Hosting;
using FluentWinUI.Presets;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;
namespace FluentWinUI.Presets.WinUI;

/// <summary>Adapter for a normal WinUI Window. Can instead use an existing FluentHost mounted into a named region.</summary>
public sealed partial class PresetWindowView : IDisposable
{
    readonly Window window;
    readonly FluentHost host;
    readonly AnimationTickLease tick;
    readonly UISettings settings=new();
    bool loaded,observing,disposed;
    public PresetStage Stage {get;}
    public PresetWindowView(Window window,FluentHost? installed=null)
    {
        this.window=window??throw new ArgumentNullException(nameof(window));
        if(installed==null && window.Content!=null)throw new InvalidOperationException("Pass the FluentHost from your existing view; no existing content is replaced implicitly.");
        host=installed??new FluentHost();if(installed==null)window.Content=host;
        Stage=new(host.Mount,Redraw,Viewport,()=>host.Palette) { SharedSourceScene=()=>host.SharedSourceScene };
        tick=host.CreateAnimationTick(Stage.Advance);
        Stage.FrameDemand+=Demand;Stage.MenuFocusRequested+=Focus;window.Closed+=Closed;
        host.SizeChanged+=Resized;host.PaletteChanged+=PaletteChanged;host.Loaded+=Loaded;host.Unloaded+=Unloaded;
        ApplyPreferences();if(host.IsLoaded)StartObserving();
    }
    PresetViewport Viewport()=>new((float)host.ActualWidth,(float)host.ActualHeight,(float)(host.XamlRoot?.RasterizationScale??1));
    void Demand(bool running){if(!disposed)tick.SetActive(running && loaded);}
    void Focus(PresetMenu menu,string id)
    {
        if(popupMenu!=null&&!ReferenceEquals(menu,popupMenu))return;
        var target=popupHost??host;var ticket=popupRevision;var state=menu.OpenRevision;
        host.DispatcherQueue.TryEnqueue(()=>{
            if(!disposed && menu.IsCurrent(state) && ticket==popupRevision && ReferenceEquals(target,popupHost??host))target.FocusElement(id);
        });
    }
    void Resized(object sender,SizeChangedEventArgs e){if(!disposed)Stage.ViewChanged();}
    void PaletteChanged(object? sender,EventArgs e){if(!disposed){ApplyPreferences();Stage.ViewChanged();}}
    void MotionChanged(UISettings sender,UISettingsAnimationsEnabledChangedEventArgs args)=>host.DispatcherQueue.TryEnqueue(()=>{if(loaded)ApplyPreferences();});
    void ApplyPreferences(){if(!disposed){bool reduced=!settings.AnimationsEnabled||host.Palette.IsHighContrast;if(Stage.ReducedMotion!=reduced)Stage.ReducedMotion=reduced;}}
    void Loaded(object sender,RoutedEventArgs e)=>StartObserving();
    void Unloaded(object sender,RoutedEventArgs e){loaded=false;Demand(false);StopObserving();}
    void StartObserving()
    {
        if(disposed)return;loaded=true;
        if(!observing && OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)){settings.AnimationsEnabledChanged+=MotionChanged;observing=true;}
        ApplyPreferences();Demand(Stage.NeedsFrames);
    }
    void StopObserving(){if(observing && OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)){settings.AnimationsEnabledChanged-=MotionChanged;observing=false;}}
    void Closed(object sender,WindowEventArgs args)=>Dispose();
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        Stage.FrameDemand-=Demand;Stage.MenuFocusRequested-=Focus;tick.Dispose();
        try { ReleaseBindings(); }
        finally
        {
            host.SizeChanged-=Resized;host.PaletteChanged-=PaletteChanged;window.Closed-=Closed;
            host.Loaded-=Loaded;host.Unloaded-=Unloaded;StopObserving();Stage.Dispose();
        }
    }
}
