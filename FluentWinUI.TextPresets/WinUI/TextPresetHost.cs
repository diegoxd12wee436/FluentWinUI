using System.Diagnostics;
using FluentWinUI.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace FluentWinUI.TextPresets;

public static class TextPresetHost
{
    /// <summary>One call per view; dispose the returned stage before the window closes.</summary>
    public static TextPresetStage TextPresets(this FluentHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.DispatcherQueue.HasThreadAccess) throw new InvalidOperationException("Create the text stage on the UI thread.");
        return new Clock(host).Stage;
    }
    sealed class Clock
    {
        readonly FluentHost host;
        readonly DispatcherQueueTimer timer;
        readonly UISettings settings = new();
        long last;
        bool loaded, observing, disposed;
        public TextPresetStage Stage { get; }
        public Clock(FluentHost host)
        {
            this.host = host;
            timer=host.DispatcherQueue.CreateTimer();timer.Interval=TimeSpan.FromMilliseconds(16);timer.IsRepeating=true;
            Stage=new TextPresetStage(host.InvalidateDrawing,Dispose);
            timer.Tick+=Tick;Stage.FrameDemand+=Demand;host.Loaded+=Loaded;host.Unloaded+=Unloaded;host.PaletteChanged+=PaletteChanged;
            Stage.ReducedMotion=host.Palette.IsHighContrast || !settings.AnimationsEnabled;
            if(host.IsLoaded) StartObserving();
        }
        void Demand(bool needed)
        {
            if(needed && loaded && !disposed){ if(!timer.IsRunning){last=Stopwatch.GetTimestamp();timer.Start();} }
            else timer.Stop();
        }
        void Tick(DispatcherQueueTimer sender,object args)
        {
            if(disposed||!loaded)return;
            long now=Stopwatch.GetTimestamp(); var dt=Stopwatch.GetElapsedTime(last,now);last=now;Stage.Advance(dt);
        }
        void PaletteChanged(object? sender, EventArgs e)
        {
            if(!disposed) Stage.ReducedMotion=host.Palette.IsHighContrast || !settings.AnimationsEnabled;
        }
        void Loaded(object sender,RoutedEventArgs e)=>StartObserving();
        void Unloaded(object sender,RoutedEventArgs e){ loaded=false; Demand(false); StopObserving(); }
        void Changed(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs e) =>
            host.DispatcherQueue.TryEnqueue(()=>{if(!disposed && loaded) Stage.ReducedMotion=host.Palette.IsHighContrast || !settings.AnimationsEnabled;});
        void StartObserving()
        {
            loaded=true;
            if(!observing && OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)){settings.AnimationsEnabledChanged+=Changed;observing=true;}
            Stage.ReducedMotion=host.Palette.IsHighContrast || !settings.AnimationsEnabled; Demand(Stage.IsActive);
        }
        void StopObserving()
        {
            if(observing && OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)){settings.AnimationsEnabledChanged-=Changed;observing=false;}
        }
        void Dispose()
        {
            if(disposed)return;disposed=true;timer.Stop();timer.Tick-=Tick;Stage.FrameDemand-=Demand;
            host.Loaded-=Loaded;host.Unloaded-=Unloaded;host.PaletteChanged-=PaletteChanged;StopObserving();
        }
    }
}

