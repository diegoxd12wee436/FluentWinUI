using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using SkiaSharp;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Tests;

internal sealed class UpdateScenario
{
    private const int Frames = 120, Warm = 20, Width = 728, Height = 14;
    private readonly FluentSurface? _surface;
    private readonly FrameworkElement _root;
    private readonly Window _window;
    private readonly TextBlock[] _targets = new TextBlock[2];
    private readonly int[] _indices = new int[2];
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly long[] _ticks = new long[Frames];
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly MemoryStream _data = new();
    private readonly Utf8JsonWriter _writer;
    private int _phase, _step = -Warm;
    private long _start, _request, _frame, _bytes, _work;
    private double _scale, _smallWidth;
    private TimeSpan _cpu;
    private string _value = "0";
    private readonly bool _verify = Environment.GetEnvironmentVariable("FLUENT_VERIFY_UPDATES") == "1";

    internal static void CheckPixels(SKCanvas canvas, RenderScene scene, SKColor clear)
    {
        var bounds = canvas.DeviceClipBounds;
        var info = new SKImageInfo(bounds.Width, bounds.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var local = new SKBitmap(info);
        using var full = new SKBitmap(info);
        var surface = canvas.Surface ?? throw new InvalidOperationException("Missing target surface.");
        if (!surface.ReadPixels(info, local.GetPixels(), info.RowBytes, 0, 0))
            throw new InvalidOperationException("Incremental readback failed.");
        using var reference = new SkiaRenderer();
        canvas.Clear(clear);
        reference.Draw(canvas, scene);
        if (!surface.ReadPixels(info, full.GetPixels(), info.RowBytes, 0, 0) ||
            !local.GetPixelSpan().SequenceEqual(full.GetPixelSpan()))
            throw new InvalidOperationException("Incremental target differs from full redraw.");
    }

    internal static Window Open(FluentRenderBackend? backend) => new UpdateScenario(backend)._window;

    private UpdateScenario(FluentRenderBackend? backend)
    {
        _writer = new(_data);
        _writer.WriteStartArray();
        if (backend is null)
            _root = BuildNative();
        else
        {
            _surface = new() { RenderBackend = backend.Value, RenderProfile = FluentRenderProfile.Performance,
                Theme = FluentTheme.Light };
            var table = FluentElement.Panel("table").VStack(0);
            int index = 1;
            for (int y = 0; y < 40; y++)
            {
                var row = FluentElement.Panel($"row{y}").Size(Width, Height).HStack(0);
                index++;
                for (int x = 0; x < 50; x++, index++)
                {
                    bool target = x == 25 && y is 19 or 20;
                    if (target) _indices[y - 19] = index;
                    var label = FluentElement.Design(target ? Id(y - 19) : $"v{y}-{x}")
                        .Font("Segoe UI", 10).TextColor("#202020").Height(Height).Text("0");
                    if (!target || y == 19) label.Width(14);
                    row.Child(label);
                }
                if (y == 20)
                {
                    row.Child(FluentElement.Spacer("rest"));
                    index++;
                }
                table.Child(row);
            }
            table.Apply(_surface);
            _root = _surface;
        }
        _window = new Window { Title = $"M3 · {backend?.ToString() ?? "Xaml"}", Content = _root };
        _window.AppWindow.Resize(new(800, 670));
        _timeout.Tick += (_, _) => Finish("Timeout");
        _window.Activate();
        _ = StartAsync();
    }

    private static string Id(int phase) => phase == 0 ? "fixed" : "variable";

    private StackPanel BuildNative()
    {
        var table = new StackPanel { Margin = new Thickness(24), RequestedTheme = ElementTheme.Light };
        var font = new FontFamily("Segoe UI");
        var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32));
        for (int y = 0; y < 40; y++)
        {
            var row = new StackPanel { Width = Width, Height = Height, Orientation = Orientation.Horizontal };
            for (int x = 0; x < 50; x++)
            {
                var label = new TextBlock { Text = "0", Height = Height, FontFamily = font,
                    FontSize = 10, IsTextScaleFactorEnabled = false, Foreground = ink };
                if (x == 25 && y is 19 or 20) _targets[y - 19] = label;
                if (x != 25 || y != 20) label.Width = 14;
                row.Children.Add(label);
            }
            table.Children.Add(row);
        }
        return table;
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(450);
            _scale = _root.XamlRoot.RasterizationScale;
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling((Width + 48) * _scale),
                (int)Math.Ceiling((40 * Height + 48) * _scale)));
            await Task.Delay(500);
            _timeout.Start();
            CompositionTarget.Rendering += Tick;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Tick(object? sender, object args)
    {
        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_step > -Warm)
            {
                double width;
                if (_surface is { } s)
                {
                    if (s.VerificationError is { } error) throw new InvalidOperationException(error);
                    if (s.RenderedFrameCount <= _frame) return;
                    var boxes = s.ProbeScene.Boxes;
                    ref readonly var box = ref boxes[_indices[_phase]];
                    if (s.ActualRenderBackend != s.RenderBackend || s.GpuInitializationError != null ||
                        boxes.Length != 2042 || box.Node.Id != Id(_phase) || box.Node.Text != _value ||
                        boxes[^1].Bounds.Bottom > s.ActualHeight || boxes[^1].Bounds.Right > s.ActualWidth)
                        throw new InvalidOperationException($"Unexpected Fluent frame {s.ActualRenderBackend}, {s.GpuInitializationError}, {box.Node.Id}, {boxes.Length}");
                    width = box.Bounds.Width;
                }
                else
                {
                    var target = _targets[_phase];
                    if (target.Text != _value || _root.ActualHeight < 560 || _root.ActualWidth < Width)
                        throw new InvalidOperationException("Unexpected XAML frame.");
                    width = Microsoft.UI.Xaml.Controls.Primitives.LayoutInformation.GetLayoutSlot(target).Width;
                }
                if (_phase == 0 && Math.Abs(width - 14) > 1 || width <= 0)
                    throw new InvalidOperationException($"Invalid width {width}");
                if (_phase == 1)
                {
                    if (_step == 1 - Warm) _smallWidth = width;
                    if (_value.Length > 1 ? width <= _smallWidth + 5 : width != _smallWidth) return;
                }
            }
            if (_step > 0) _ticks[_step - 1] = now - _request;
            if (_step == Frames)
            {
                Record(now);
                if (++_phase == 2) { Finish(null); return; }
                _step = -Warm;
                _timeout.Stop();
                _timeout.Start();
            }
            if (_step == 0)
            {
                if (_verify && _surface != null && _surface.VerifiedUpdates != (_phase + 1) * 4)
                    throw new InvalidOperationException("Missing pixel checks.");
                if (_surface is { } f) f.PaintedBoxes = f.UpdatedBoxes = f.UpdateDrawTicks = 0;
                _work = 0;
                _cpu = _process.TotalProcessorTime;
                _bytes = GC.GetAllocatedBytesForCurrentThread();
                _start = Stopwatch.GetTimestamp();
            }
            _step++;
            _value = (_step & 1) != 0 ? "1" : _phase == 0 ? "8" : "8888";
            _frame = _surface?.RenderedFrameCount ?? 0;
            if (_verify && _surface is not null && _step is >= -10 and <= -7)
                _surface.VerifyNextUpdate = true;
            _request = Stopwatch.GetTimestamp();
            if (_surface is null) _targets[_phase].Text = _value;
            else _surface.UpdateText(Id(_phase), _value);
            _work += Stopwatch.GetTimestamp() - _request;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Record(long now)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread() - _bytes;
        double cpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
        Array.Sort(_ticks);
        double ms = 1000d / Stopwatch.Frequency;
        _writer.WriteStartObject();
        _writer.WriteString("mode", _surface?.ActualRenderBackend.ToString() ?? "Xaml");
        _writer.WriteString("case", Id(_phase));
        _writer.WriteString("gpu", _surface?.GpuRendererName);
        _writer.WriteNumber("scale", _scale);
        _writer.WriteNumber("steps", Frames);
        _writer.WriteNumber("cpuMs", cpu);
        _writer.WriteNumber("elapsedMs", (now - _start) * ms);
        _writer.WriteNumber("p95Ms", _ticks[Frames * 95 / 100 - 1] * ms);
        _writer.WriteNumber("requestMs", _work * ms);
        _writer.WriteNumber("bytes", allocated);
        if (_surface is { } s)
        {
            _writer.WriteNumber("arranged", s.UpdatedBoxes);
            _writer.WriteNumber("painted", s.PaintedBoxes);
            _writer.WriteNumber("drawMs", s.UpdateDrawTicks * ms);
        }
        _writer.WriteEndObject();
    }

    private void Finish(string? error)
    {
        CompositionTarget.Rendering -= Tick;
        _timeout.Stop();
        if (error != null) _writer.WriteStringValue($"Phase {_phase}, step {_step}: {error}");
        _writer.WriteEndArray();
        _writer.Dispose();
        File.WriteAllBytes(Environment.GetEnvironmentVariable("FLUENT_UPDATE_REPORT")!, _data.ToArray());
        _process.Dispose();
        _window.Close();
    }
}
