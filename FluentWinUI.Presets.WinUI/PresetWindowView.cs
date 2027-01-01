using System.Diagnostics;
using FluentWinUI.Hosting;
using FluentWinUI.Presets;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;
namespace FluentWinUI.Presets.WinUI;

/// <summary>Adapter for a normal WinUI Window. Can instead use an existing FluentHost mounted into a named region.</summary>
public sealed partial class PresetWindowView : IDisposable
{
    readonly Window window;
    readonly FluentHost host;
    readonly DispatcherQueueTimer timer;
    readonly UISettings settings=new();
    readonly Stopwatch clock=new();
    bool disposed;
    public PresetStage Stage {get;}
    public PresetWindowView(Window window,FluentHost? installed=null)
    {
        this.window=window??throw new ArgumentNullException(nameof(window));
        if(installed==null && window.Content!=null)throw new InvalidOperationException("Pass the FluentHost from your existing view; no existing content is replaced implicitly.");
        host=installed??new FluentHost();if(installed==null)window.Content=host;
        Stage=new(host.Mount,Redraw,Viewport,()=>host.Palette);
        timer=host.DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromMilliseconds(16);timer.IsRepeating=true;timer.Tick+=Frame;
        Stage.FrameDemand+=Demand;Stage.FocusRequested+=Focus;window.Closed+=Closed;host.SizeChanged+=Resized;host.PaletteChanged+=PaletteChanged;
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))settings.AnimationsEnabledChanged+=MotionChanged;ApplyPreferences();
    }
    PresetViewport Viewport()=>new((float)host.ActualWidth,(float)host.ActualHeight,(float)(host.XamlRoot?.RasterizationScale??1));
    void Demand(bool running){if(running){clock.Restart();timer.Start();}else{timer.Stop();clock.Reset();}}
    void Frame(DispatcherQueueTimer sender,object args){var dt=clock.Elapsed;clock.Restart();Stage.Advance(dt);}
    void Focus(string id)=>host.DispatcherQueue.TryEnqueue(()=>{if(!disposed)(popupHost??host).FocusElement(id);});
    void Resized(object sender,SizeChangedEventArgs e)=>Stage.ViewChanged();
    void PaletteChanged(object? sender,EventArgs e){ApplyPreferences();Stage.ViewChanged();}
    void MotionChanged(UISettings sender,UISettingsAnimationsEnabledChangedEventArgs args)=>host.DispatcherQueue.TryEnqueue(ApplyPreferences);
    void ApplyPreferences(){if(!disposed)Stage.ReducedMotion=!settings.AnimationsEnabled||host.Palette.IsHighContrast;}
    void Closed(object sender,WindowEventArgs args)=>Dispose();
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        ReleaseBindings();timer.Stop();timer.Tick-=Frame;host.SizeChanged-=Resized;host.PaletteChanged-=PaletteChanged;window.Closed-=Closed;
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,19041))settings.AnimationsEnabledChanged-=MotionChanged;Stage.FrameDemand-=Demand;Stage.FocusRequested-=Focus;Stage.Dispose();
    }
}
