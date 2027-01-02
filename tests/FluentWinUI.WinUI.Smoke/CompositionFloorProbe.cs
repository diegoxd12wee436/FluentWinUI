using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Microsoft.UI.Composition;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace FluentWinUI.Tests;

/// <summary>Lower-bound experiment: compositor-only row motion, no glyphs, Skia or XAML layout per step.</summary>
internal sealed class CompositionFloorProbe
{
    private const int RowHeight = 38, ViewWidth = 480, ViewHeight = 400, RowPool = 12, Steps = 720, Warmup = 30;
    private readonly Window _window;
    private readonly Grid _root = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.WhiteSmoke) };
    private readonly Grid _view = new()
    {
        Width = ViewWidth, Height = ViewHeight, Margin = new Thickness(24),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
    };
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly long[] _latencies = new long[Steps], _compositionIntervals = new long[Steps];
    private readonly SpriteVisual[] _rows = new SpriteVisual[RowPool];
    private readonly CompositionColorBrush[] _markers = new CompositionColorBrush[RowPool];
    private readonly int[] _logicalRows = new int[RowPool];
    private ContainerVisual? _strip;
    private double _scale;
    private long _lastRenderingTime = long.MinValue, _requested, _previousComposition, _firstComposition, _start;
    private long _privateStart, _privatePeak, _workingPeak, _alloc;
    private TimeSpan _cpu;
    private int _warm, _step, _duplicates, _validations;
    private bool _complete;

    internal static Window Open() => new CompositionFloorProbe()._window;

    private CompositionFloorProbe()
    {
        _root.Children.Add(_view);
        _window = new Window { Title = "FluentWinUI R10 compositor floor", Content = _root };
        _window.AppWindow.Resize(new(720,540));
        _timeout.Tick += (_, _) => Finish(new TimeoutException("Composition did not progress."));
        _window.Activate();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(450);
            _scale = _root.XamlRoot.RasterizationScale;
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling((ViewWidth+48)*_scale),
                (int)Math.Ceiling((ViewHeight+48)*_scale)));
            await Task.Delay(500);
            if (_view.ActualWidth != ViewWidth || _view.ActualHeight != ViewHeight)
                throw new InvalidOperationException("Viewport mismatch.");
            var compositor = ElementCompositionPreview.GetElementVisual(_view).Compositor;
            var viewport = compositor.CreateContainerVisual();
            viewport.Size = new(ViewWidth,ViewHeight);
            viewport.Clip = compositor.CreateInsetClip();
            _strip = compositor.CreateContainerVisual();
            viewport.Children.InsertAtTop(_strip);
            var light = compositor.CreateColorBrush(Microsoft.UI.Colors.White);
            var gray = compositor.CreateColorBrush(Color.FromArgb(255,242,242,242));
            for (int i=0;i<RowPool;i++)
            {
                var row = _rows[i] = compositor.CreateSpriteVisual();
                row.Size = new(ViewWidth,RowHeight);
                row.Brush = i%2 == 0 ? light : gray;
                var marker = compositor.CreateSpriteVisual();
                marker.Size = new(16,16);
                marker.Offset = new(12,11,0);
                marker.Brush = _markers[i] = compositor.CreateColorBrush(Microsoft.UI.Colors.Black);
                row.Children.InsertAtTop(marker);
                _strip.Children.InsertAtTop(row);
            }
            ResetRows();
            ElementCompositionPreview.SetElementChildVisual(_view, viewport);
            CompositionTarget.Rendering += Tick;
            _timeout.Start();
        }
        catch(Exception e) { Finish(e); }
    }

    private static Color RowMarker(int index) =>
        Color.FromArgb(255,(byte)(32+index%224),(byte)(32+index/224),190);

    private void ResetRows()
    {
        _strip!.Offset = Vector3.Zero;
        for(int i=0;i<RowPool;i++)
        {
            _logicalRows[i]=i;
            _rows[i].Offset=new(0,i*RowHeight,0);
            _markers[i].Color=RowMarker(i);
        }
    }

    private void Advance(int step)
    {
        // One outgoing row is reused at its new absolute logical offset.
        // The parent actually translates by every 38-DIP step, never a modulo
        // placeholder position. Marker color uniquely identifies the new row.
        int slot=(step-1)%RowPool, index=step-1+RowPool;
        if(_logicalRows[slot]!=step-1) throw new InvalidOperationException("Invalid outgoing row.");
        _logicalRows[slot]=index;
        _rows[slot].Offset=new(0,index*RowHeight,0);
        _markers[slot].Color=RowMarker(index);
        _strip!.Offset=new(0,-step*RowHeight,0);
    }

    private void Validate(int step)
    {
        int last=(step*RowHeight+ViewHeight-1)/RowHeight;
        for(int index=step;index<=last;index++)
            if(_logicalRows[index%RowPool]!=index)throw new InvalidOperationException("A visible logical row was skipped.");
        if(step%60==0)
        {
            if(_strip!.Offset.Y!=-step*RowHeight)throw new InvalidOperationException("Compositor offset mismatch.");
            foreach(int index in _logicalRows)
            {
                int slot=index%RowPool;
                if(_rows[slot].Offset.Y!=index*RowHeight || _markers[slot].Color!=RowMarker(index))
                    throw new InvalidOperationException("Compositor row position/identity mismatch.");
            }
            _process.Refresh();
            _privatePeak=Math.Max(_privatePeak,_process.PrivateMemorySize64);
            _workingPeak=Math.Max(_workingPeak,_process.WorkingSet64);
        }
        _validations++;
    }

    private void Tick(object? sender,object args)
    {
        try
        {
            if(args is not RenderingEventArgs frame)throw new InvalidOperationException("Composition clock unavailable.");
            long time=frame.RenderingTime.Ticks;
            if(time<=_lastRenderingTime){_duplicates++;return;}
            _lastRenderingTime=time;
            if(_root.XamlRoot.RasterizationScale!=_scale || !_root.XamlRoot.IsHostVisible ||
                _window.AppWindow.Presenter is OverlappedPresenter {State:OverlappedPresenterState.Minimized})
                throw new InvalidOperationException("Screen visibility or DPI changed during the run.");
            if(_warm<Warmup)
            {
                Advance(++_warm);
                if(_warm==Warmup)ResetRows();
                return;
            }
            long now=Stopwatch.GetTimestamp();
            if(_step>0)
            {
                _latencies[_step-1]=now-_requested;
                _compositionIntervals[_step-1]=time-_previousComposition;
                Validate(_step);
            }
            if(_step==Steps){Finish(null);return;}
            if(_step==0)
            {
                _process.Refresh();
                _privateStart=_privatePeak=_process.PrivateMemorySize64;
                _workingPeak=_process.WorkingSet64;
                _cpu=_process.TotalProcessorTime;
                _alloc=GC.GetAllocatedBytesForCurrentThread();
                _start=Stopwatch.GetTimestamp();
                _firstComposition=time;
                _duplicates=0;
            }
            _requested=Stopwatch.GetTimestamp();
            _previousComposition=time;
            Advance(++_step);
        }
        catch(Exception e){Finish(e);}
    }

    private void Finish(Exception? error)
    {
        if(_complete)return;
        _complete=true;
        CompositionTarget.Rendering-=Tick;
        _timeout.Stop();
        try
        {
            double cpu=_start==0?0:(_process.TotalProcessorTime-_cpu).TotalMilliseconds;
            double elapsed=_start==0?0:Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            long alloc=_start==0?0:GC.GetAllocatedBytesForCurrentThread()-_alloc;
            var ordered=(long[])_latencies.Clone();Array.Sort(ordered);
            double Ms(long tick)=>1000d*tick/Stopwatch.Frequency;
            var report=new
            {
                error=error?.ToString(), mode="composition-row-pool-floor",
                synthetic=true, viewportWidth=ViewWidth,viewportHeight=ViewHeight,scale=_scale,
                steps=_step,offset=_step*RowHeight,first=_step,last=(_step*RowHeight+ViewHeight-1)/RowHeight,
                validated=_validations,compositionDuplicates=_duplicates,
                compositionHz=_step>0&&_lastRenderingTime>_firstComposition?
                    _step*TimeSpan.TicksPerSecond/(double)(_lastRenderingTime-_firstComposition):0,
                elapsedMs=elapsed,cpuMs=cpu,uiBytes=alloc,privateInitialBytes=_privateStart,
                privatePeakBytes=_privatePeak,workingSetPeakBytes=_workingPeak,
                p50Ms=Ms(ordered[359]),p95Ms=Ms(ordered[683]),p99Ms=Ms(ordered[712]),
                stepMs=_latencies.Select(Ms).ToArray(),compositionTicks=_compositionIntervals
            };
            string path=Environment.GetEnvironmentVariable("FLUENT_COMPOSITION_FLOOR_REPORT")??
                Path.Combine(Path.GetTempPath(),$"FluentWinUI-composition-floor-{Environment.ProcessId}.json");
            File.WriteAllText(path,JsonSerializer.Serialize(report));
            if(error is not null)Environment.ExitCode=1;
        }
        finally
        {
            ElementCompositionPreview.SetElementChildVisual(_view,null);
            _process.Dispose();
            _window.Close();
        }
    }
}
