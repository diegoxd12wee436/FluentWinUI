using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Hosting;

namespace FluentWinUI.Tests;

internal sealed class BenchmarkReport
{
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly long[] _ticks = new long[ScrollScenario.Frames];
    private readonly int[] _gc = new int[3];
    private long _start, _allocated, _initial, _peak;
    private TimeSpan _cpu;

    private FluentSurface? _surface;
    private long _cachePeak, _renderStart;

    internal void Start(FluentSurface? surface)
    {
        _surface = surface;
        if (surface is not null)
        {
            surface.LayoutTicks = surface.DrawTicks = surface.SubmitTicks = surface.ReusedScrollRows = 0;
            AngleGpuSurface.SwapTicks = 0;
            _cachePeak = surface.GpuCacheBytes;
            _renderStart = surface.RenderedFrameCount;
        }
        _process.Refresh();
        _initial = _peak = _process.PrivateMemorySize64;
        for (int i = 0; i < 3; i++)
            _gc[i] = GC.CollectionCount(i);
        _cpu = _process.TotalProcessorTime;
        _allocated = GC.GetAllocatedBytesForCurrentThread();
        _start = Stopwatch.GetTimestamp();
    }

    internal void Record(int step, long ticks)
    {
        _ticks[step - 1] = ticks;
        if (_surface is not null)
            _cachePeak = Math.Max(_cachePeak, _surface.GpuCacheBytes);
        if (step % 60 == 0)
        {
            _process.Refresh();
            _peak = Math.Max(_peak, _process.PrivateMemorySize64);
        }
    }

    internal void Write(string mode, double scale, int realized, int waits, ScrollScenario.Sample sample,
        string? gpu, string? error)
    {
        double elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - _allocated;
        double cpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
        string path = Environment.GetEnvironmentVariable("FLUENT_SCROLL_REPORT") ??
            Path.Combine(Path.GetTempPath(), $"FluentWinUI-compare-{Environment.ProcessId}.json");
        using var file = File.Create(path);
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartObject();
        writer.WriteString("mode", mode);
        writer.WriteNumber("pid", Environment.ProcessId);
        writer.WriteString("error", error);
        writer.WriteString("gpu", gpu);
        writer.WriteNumber("scale", scale);
        writer.WriteNumber("width", sample.Width);
        writer.WriteNumber("height", sample.Height);
        writer.WriteNumber("offset", sample.Offset);
        writer.WriteNumber("first", sample.First);
        writer.WriteNumber("last", sample.Last);
        writer.WriteNumber("realizedPeak", realized);
        writer.WriteNumber("extraTicks", waits);
        writer.WriteNumber("elapsedMs", elapsed);
        writer.WriteNumber("cpuMs", cpu);
        writer.WriteNumber("uiBytes", allocated);
        writer.WriteNumber("initialBytes", _initial);
        writer.WriteNumber("peakBytes", _peak);
        if (_surface is not null)
        {
            writer.WriteNumber("arrangeMs", 1000d * _surface.LayoutTicks / Stopwatch.Frequency);
            writer.WriteNumber("drawMs", 1000d * _surface.DrawTicks / Stopwatch.Frequency);
            writer.WriteNumber("reusedRows", _surface.ReusedScrollRows);
            if (_surface.SubmitTicks != 0)
            {
                writer.WriteNumber("submitSwapMs", 1000d * _surface.SubmitTicks / Stopwatch.Frequency);
                writer.WriteNumber("swapMs", 1000d * AngleGpuSurface.SwapTicks / Stopwatch.Frequency);
            }
            writer.WriteNumber("skiaGpuCachePeak", _cachePeak);
            writer.WriteNumber("renderedFrames", _surface.RenderedFrameCount - _renderStart);
        }
        for (int i = 0; i < 3; i++)
            writer.WriteNumber($"gc{i}", GC.CollectionCount(i) - _gc[i]);
        writer.WriteStartArray("stepMs");
        foreach (var tick in _ticks)
            writer.WriteNumberValue(1000d * tick / Stopwatch.Frequency);
        writer.WriteEndArray();
        writer.WriteEndObject();
        _process.Dispose();
    }
}
