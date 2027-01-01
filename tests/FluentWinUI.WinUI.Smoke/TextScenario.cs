using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Tests;

internal sealed class TextScenario
{
    private const int Frames = 120, Warm = 20, Count = 24, Width = 336, Height = 44;
    private readonly Window _window;
    private readonly Grid _root = new() { RequestedTheme = ElementTheme.Light };
    private readonly FluentSurface? _surface;
    private readonly TextBlock[] _labels = new TextBlock[Count];
    private readonly string[] _ids = Enumerable.Range(0, Count).Select(i => $"t{i}").ToArray();
    private readonly string[,] _values = new string[Warm + Frames + 1, Count];
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly long[] _ticks = new long[Frames];
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly bool _verify = Environment.GetEnvironmentVariable("FLUENT_VERIFY_UPDATES") == "1";
    private int _step;
    private long _start, _request, _frame, _bytes, _initial, _loaded, _peak, _firstBytes, _work;
    private double _scale, _firstMs, _firstCpu;
    private TimeSpan _cpu;

    internal static Window Open(FluentRenderBackend? backend) => new TextScenario(backend)._window;

    private TextScenario(FluentRenderBackend? backend)
    {
        string[] samples = ["Total de pedidos disponibles para entregar durante esta semana",
            "Cafe\u0301 👩🏽‍💻 • 🇨🇷 | revisión de informes y estadísticas por departamento",
            "مرحبا بالعالم שלום עולם — resumen de actividad de la última semana",
            "Una cadena larga para ajustar varias líneas y terminar con puntos suspensivos al agotarse la altura disponible."];
        for (int j = 0; j <= Warm + Frames; j++)
            for (int i = 0; i < Count; i++)
                _values[j, i] = $"{j:D3}-{i:D2} {samples[i % samples.Length]}";
        if (backend.HasValue)
        {
            _surface = new() { RenderBackend = backend.Value, RenderProfile = FluentRenderProfile.Performance,
                Theme = FluentTheme.Light };
            _root.Children.Add(_surface);
        }
        _window = new Window { Title = $"M5 · {backend?.ToString() ?? "Xaml"}", Content = _root };
        _window.AppWindow.Resize(new(780, 640));
        _timeout.Tick += (_, _) => Finish($"Timeout at {_step}");
        _window.Activate();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(450);
            _scale = _root.XamlRoot.RasterizationScale;
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling((2 * Width + 48) * _scale),
                (int)Math.Ceiling((Count / 2 * Height + 48) * _scale)));
            await Task.Delay(500);
            _timeout.Start();
            _initial = PrivateBytes();
            _frame = _surface?.RenderedFrameCount ?? 0;
            Start();
            if (_surface is null)
            {
                var table = new Canvas { Margin = new Thickness(24) };
                var font = new FontFamily("Segoe UI");
                var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32));
                for (int i = 0; i < Count; i++)
                {
                    var label = _labels[i] = new TextBlock { Text = _values[0, i], Width = Width, Height = Height,
                        FontFamily = font, FontSize = 15, Foreground = ink, IsTextScaleFactorEnabled = false,
                        TextWrapping = i % 2 == 0 ? TextWrapping.NoWrap : TextWrapping.Wrap,
                        TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = i % 2 + 1 };
                    Canvas.SetLeft(label, i % 2 * Width);
                    Canvas.SetTop(label, i / 2 * Height);
                    table.Children.Add(label);
                }
                _root.Children.Add(table);
            }
            else
            {
                var table = FluentElement.Panel("table").Margin(24).VStack(0);
                for (int i = 0; i < Count; i += 2)
                {
                    var row = FluentElement.Panel($"row{i}").Size(Width * 2, Height).HStack(0);
                    for (int k = i; k < i + 2; k++)
                        row.Child(FluentElement.Design(_ids[k]).Size(Width, Height).Font("Segoe UI", 15)
                            .TextColor("#202020").Text(_values[0, k]).WrapText(k % 2 == 1).TextEllipsis());
                    table.Child(row);
                }
                table.Apply(_surface);
            }
            CompositionTarget.Rendering += Tick;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private long PrivateBytes()
    {
        _process.Refresh();
        return _process.PrivateMemorySize64;
    }

    private void Start()
    {
        _cpu = _process.TotalProcessorTime;
        _bytes = GC.GetAllocatedBytesForCurrentThread();
        _start = Stopwatch.GetTimestamp();
    }

    private void Tick(object? sender, object args)
    {
        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_surface is { } s)
            {
                if (s.VerificationError is { } error) throw new InvalidOperationException(error);
                if (s.RenderedFrameCount <= _frame) return;
                var boxes = s.ProbeScene.Boxes;
                if (s.ActualRenderBackend != s.RenderBackend || s.GpuInitializationError != null ||
                    boxes.Length != 1 + Count * 3 / 2 || boxes[^1].Bounds.Bottom > s.ActualHeight ||
                    boxes[^1].Bounds.Right > s.ActualWidth)
                    throw new InvalidOperationException($"Invalid frame {s.ActualRenderBackend}, {s.GpuInitializationError}");
                for (int i = 0; i < Count; i++)
                {
                    ref readonly var box = ref boxes[2 + i + i / 2];
                    if (box.Node.Text != _values[_step, i] || box.Bounds.Width != Width || box.Bounds.Height != Height)
                        throw new InvalidOperationException($"Unexpected label {i}");
                }
            }
            else
                for (int i = 0; i < Count; i++)
                {
                    var target = _labels[i];
                    if (target.ActualWidth == 0) return;
                    var slot = Microsoft.UI.Xaml.Controls.Primitives.LayoutInformation.GetLayoutSlot(target);
                    if (target.Text != _values[_step, i] || Math.Abs(slot.Width - Width) > 1 ||
                        Math.Abs(slot.Height - Height) > 1 || target.ActualHeight <= 0)
                        throw new InvalidOperationException($"Invalid XAML {i} slot {slot}, {target.ActualWidth} x {target.ActualHeight}");
                }

            if (_step == 0)
            {
                _firstBytes = GC.GetAllocatedBytesForCurrentThread() - _bytes;
                _firstMs = Stopwatch.GetElapsedTime(_start, now).TotalMilliseconds;
                _firstCpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
                _peak = _loaded = PrivateBytes();
            }
            if (_step == Warm)
            {
                if (_verify && _surface != null && _surface.VerifiedUpdates != 4)
                    throw new InvalidOperationException("Missing pixel checks.");
                if (_surface is { } f) f.PaintedBoxes = f.UpdateDrawTicks = 0;
                _work = 0;
                Start();
            }
            if (_step > Warm)
            {
                _ticks[_step - Warm - 1] = now - _request;
                if ((_step - Warm) % 30 == 0) _peak = Math.Max(_peak, PrivateBytes());
            }
            if (_step == Warm + Frames) { Finish(null); return; }
            _step++;
            _frame = _surface?.RenderedFrameCount ?? 0;
            if (_verify && _surface != null && _step is >= 12 and <= 15) _surface.VerifyNextUpdate = true;
            _request = Stopwatch.GetTimestamp();
            for (int i = 0; i < Count; i++)
                if (_surface == null) _labels[i].Text = _values[_step, i];
                else _surface.UpdateText(_ids[i], _values[_step, i]);
            _work += Stopwatch.GetTimestamp() - _request;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Finish(string? error)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread() - _bytes;
        double elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
        double cpu = (_process.TotalProcessorTime - _cpu).TotalMilliseconds;
        CompositionTarget.Rendering -= Tick;
        _timeout.Stop();
        var sorted = _ticks.Order().ToArray();
        double ms = 1000d / Stopwatch.Frequency;
        using (var file = File.Create(Environment.GetEnvironmentVariable("FLUENT_UPDATE_REPORT")!))
        using (var w = new Utf8JsonWriter(file))
        {
            w.WriteStartArray();
            if (error != null) w.WriteStringValue(error);
            else
            {
                w.WriteStartObject();
                w.WriteString("mode", _surface?.ActualRenderBackend.ToString() ?? "Xaml");
                w.WriteString("gpu", _surface?.GpuRendererName);
                w.WriteString("case", "text");
                w.WriteNumber("steps", Frames);
                w.WriteNumber("scale", _scale);
                w.WriteNumber("firstMs", _firstMs);
                w.WriteNumber("firstCpu", _firstCpu);
                w.WriteNumber("firstBytes", _firstBytes);
                w.WriteNumber("cpuMs", cpu);
                w.WriteNumber("elapsedMs", elapsed);
                w.WriteNumber("p50Ms", sorted[Frames / 2 - 1] * ms);
                w.WriteNumber("p95Ms", sorted[Frames * 95 / 100 - 1] * ms);
                w.WriteNumber("p99Ms", sorted[(Frames * 99 + 99) / 100 - 1] * ms);
                w.WriteNumber("pid", Environment.ProcessId);
                w.WriteStartArray("stepMs");
                foreach (long tick in _ticks) w.WriteNumberValue(tick * ms);
                w.WriteEndArray();
                w.WriteNumber("requestMs", _work * ms);
                w.WriteNumber("bytes", allocated);
                w.WriteNumber("initial", _initial);
                w.WriteNumber("loaded", _loaded);
                w.WriteNumber("peak", _peak);
                if (_surface is { } s)
                {
                    w.WriteNumber("painted", s.PaintedBoxes);
                    w.WriteNumber("drawMs", s.UpdateDrawTicks * ms);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        _window.Close();
        _process.Dispose();
    }
}
