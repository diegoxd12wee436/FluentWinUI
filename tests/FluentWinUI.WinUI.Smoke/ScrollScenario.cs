using System.Diagnostics;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Tests;

internal sealed class ScrollScenario
{
    internal const int RowCount = 100_000, RowHeight = 38, ViewHeight = 400, Frames = 720;
    private const int End = RowCount * RowHeight - ViewHeight;
    internal readonly record struct Sample(double Offset, double Max, double Width, double Height,
        int First, int Last, int Realized);

    internal static string Label(int index) => $"Elemento {index + 1:D6}";
    internal static void ActivateRow() { }

    private readonly Window _window;
    private readonly FrameworkElement _root;
    private readonly FluentSurface? _fluent;
    private readonly XamlScrollProbe? _native;
    private readonly BenchmarkReport _report = new();
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(12) };
    private int _step = -33;
    private int _target;
    private long _previousDraw;
    private long _requested;
    private int _waits;
    private Sample _last;
    private double _scale;
    private int _peakRealized;
    private readonly string _mode;

    internal static Window Open(FluentRenderBackend? backend)
    {
        var scenario = new ScrollScenario(backend);
        return scenario._window;
    }

    private ScrollScenario(FluentRenderBackend? backend)
    {
        _mode = backend?.ToString() ?? "Xaml";
        if (backend is null)
        {
            _native = new();
            _root = _native.Root;
        }
        else
        {
            _fluent = new() { RenderBackend = backend.Value, RenderProfile = FluentRenderProfile.Performance,
                Theme = FluentTheme.Light };
            static FluentElement Row(string color) => FluentElement.Button("row")
                .TextAlign(FluentWinUI.Core.TextAlignment.Left).Font("Segoe UI", 15)
                .TextColor("#202020").OnClick(ActivateRow).Background(color);
            FluentElement.VirtualTextList("activity", RowCount, RowHeight, Label,
                Row("#FFFFFF"), Row("#F2F2F2"),
                cachePixels: Environment.GetEnvironmentVariable("FLUENT_SCROLL_CACHE") == "1")
                .Margin(24).Height(ViewHeight).Apply(_fluent);
            _root = _fluent;
        }
        _window = new Window { Title = $"Scroll • {_mode}", Content = _root };
        _window.AppWindow.Resize(new(720, 540));
        _timeout.Tick += (_, _) => Finish(new TimeoutException("No rendering progress."));
        _window.Activate();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(450);
            _scale = _root.XamlRoot.RasterizationScale;
            // AppWindow sizes are physical pixels. Reserve a full DIP viewport even at high DPI.
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling(528 * _scale), (int)Math.Ceiling(448 * _scale)));
            await Task.Delay(500);
            _requested = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += Tick;
            _timeout.Start();
        }
        catch (Exception e) { Finish(e); }
    }

    private Sample ReadFluent()
    {
        var scene = _fluent!.ProbeScene;
        if (scene.ScrollViewports.IsEmpty)
            return default;
        ref readonly var v = ref scene.ScrollViewports[0];
        int first = -1, last = -1;
        var boxes = scene.Boxes;
        for (int i = 1; i < boxes.Length; i++)
        {
            ref readonly var row = ref boxes[i];
            if (row.Bounds.Bottom <= v.Bounds.Y || row.Bounds.Y >= v.Bounds.Bottom)
                continue;
            if (first == -1)
                first = int.Parse(row.Node.Id.AsSpan(4));
            last = i;
        }
        return new(v.Offset, v.MaximumOffset, v.Bounds.Width, v.Bounds.Height, first,
            last < 0 ? -1 : int.Parse(boxes[last].Node.Id.AsSpan(4)), boxes.Length - 1);
    }

    private void Tick(object? sender, object args)
    {
        try
        {
            var now = Stopwatch.GetTimestamp();
            _last = _native?.Read() ?? ReadFluent();
            int first = _target / RowHeight;
            int last = (_target + ViewHeight - 1) / RowHeight;
            if (_last.First != first || _last.Last != last || Math.Abs(_last.Offset - _target) > .01 ||
                (_fluent is not null && _fluent.RenderedFrameCount <= _previousDraw))
            {
                if (Stopwatch.GetElapsedTime(_requested, now).TotalSeconds > 4)
                    throw new TimeoutException("Offset or visible indices failed to converge.");
                _waits++;
                return;
            }
            if (Math.Abs(_last.Max - End) > .01 || Math.Abs(_last.Height - ViewHeight) > .01 ||
                Math.Abs(_last.Width - 480) > 1 || _last.Realized < last - first + 1 || _last.Realized > 512 ||
                _root.XamlRoot.RasterizationScale != _scale)
                throw new InvalidOperationException("Viewport, scale or virtualization mismatch.");
            _peakRealized = Math.Max(_last.Realized, _peakRealized);

            if (_step < -30 || _step == 0 || _step == Frames)
            {
                if (_fluent is { } f)
                {
                    if (f.ActualRenderBackend != f.RenderBackend || f.GpuInitializationError is not null)
                        throw new InvalidOperationException($"Backend {f.ActualRenderBackend}: {f.GpuInitializationError}");
                    foreach (ref readonly var row in f.ProbeScene.Boxes[1..])
                    {
                        int index = int.Parse(row.Node.Id.AsSpan(4));
                        if (row.Node.Text != Label(index) || row.Bounds.Height != RowHeight ||
                            Math.Abs(row.Bounds.Width - _last.Width) > .01)
                            throw new InvalidOperationException($"Fluent row {index} mismatch.");
                    }
                }
                _native?.ValidateRow(first, _last.Width);
                _native?.ValidateRow(last, _last.Width);
            }
            if (_step == 0)
            {
                _waits = 0;
                _report.Start(_fluent);
            }
            if (_step > 0)
                _report.Record(_step, now - _requested);
            if (_step == Frames)
            {
                Finish(null);
                return;
            }
            if (_step % 60 == 0)
            {
                _timeout.Stop();
                _timeout.Start();
            }
            _step++;
            _target = _step switch
            {
                -32 => RowHeight,
                -31 => End,
                -30 or 0 => 0,
                < 0 => (_step + 30) * RowHeight,
                _ => _step * RowHeight
            };
            _previousDraw = _fluent?.RenderedFrameCount ?? 0;
            _requested = Stopwatch.GetTimestamp();
            if (_fluent is not null)
                _fluent.ScrollProbeTo(_target);
            else
                _native!.Move(_target);
        }
        catch (Exception e) { Finish(e); }
    }

    private void Finish(Exception? error)
    {
        CompositionTarget.Rendering -= Tick;
        _timeout.Stop();
        try
        {
            _report.Write(_mode, _scale, _peakRealized, _waits, _last, _fluent?.GpuRendererName,
                error is null ? null : $"Step {_step}, target {_target}, {_last}. {error}");
        }
        finally { _window.Close(); }
    }
}
