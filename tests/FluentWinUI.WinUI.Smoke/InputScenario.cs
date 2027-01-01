using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

internal sealed class InputScenario
{
    private const int Columns = 50, Count = 2000, Cell = 16, Batch = 512, Frames = 120;
    private readonly Window _window;
    private readonly FluentSurface? _surface;
    private readonly FrameworkElement _root;
    private readonly Button[] _buttons = new Button[Count];
    private readonly RenderNode[] _nodes = new RenderNode[Count];
    private readonly FindNextElementOptions _options = new();
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly MemoryStream _report = new();
    private readonly Utf8JsonWriter _writer;
    private readonly long[] _frames = new long[Frames];
    private readonly bool _verify = Environment.GetEnvironmentVariable("FLUENT_VERIFY_UPDATES") == "1";
    private double _scale, _cpu;
    private int _step = -20;
    private long _bytes, _start, _frame, _request, _initial;

    internal static Window Open(FluentRenderBackend? backend) => new InputScenario(backend)._window;

    private InputScenario(FluentRenderBackend? backend)
    {
        _writer = new(_report);
        _writer.WriteStartArray();
        if (backend is null)
        {
            var grid = new Canvas { Margin = new Thickness(24), RequestedTheme = ElementTheme.Light };
            _options.SearchRoot = _root = grid;
            for (int i = 0; i < Count; i++)
            {
                var button = _buttons[i] = new Button { Width = Cell, Height = Cell, MinWidth = 0,
                    MinHeight = 0, Padding = new Thickness(0), TabIndex = i };
                Canvas.SetLeft(button, i % Columns * Cell);
                Canvas.SetTop(button, i / Columns * Cell);
                grid.Children.Add(button);
            }
        }
        else
        {
            _root = _surface = new FluentSurface { RenderBackend = backend.Value,
                RenderProfile = FluentRenderProfile.Performance, Theme = FluentTheme.Light };
            var table = FluentElement.Panel("table").Margin(24).VStack(0);
            for (int y = 0; y < Count / Columns; y++)
            {
                var row = FluentElement.Panel($"row{y}").Size(Columns * Cell, Cell).HStack(0);
                for (int x = 0; x < Columns; x++)
                {
                    int i = y * Columns + x;
                    row.Child(FluentElement.Button($"b{i}").Size(Cell, Cell).TabIndex(i));
                }
                table.Child(row);
            }
            table.Apply(_surface);
        }
        _window = new Window { Title = $"M6 · {backend?.ToString() ?? "Xaml"}", Content = _root };
        _window.AppWindow.Resize(new(900, 740));
        _window.Activate();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await Task.Delay(500);
            _scale = _root.XamlRoot.RasterizationScale;
            _window.AppWindow.ResizeClient(new((int)Math.Ceiling((Columns * Cell + 48) * _scale),
                (int)Math.Ceiling((Count / Columns * Cell + 48) * _scale)));
            await Task.Delay(650);
            Validate();
            foreach (string kind in new[] { "tab", "reverse", "arrows", "pointer" })
            {
                await RunAsync(kind);
                await Task.Delay(120);
            }
            FocusAt(0);
            CompositionTarget.Rendering += Tick;
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Validate()
    {
        if (_surface is { } s && (s.ActualRenderBackend != s.RenderBackend || s.GpuInitializationError != null ||
            s.ProbeScene.Boxes.Length != Count + Count / Columns + 1))
            throw new InvalidOperationException($"Unexpected backend {s.ActualRenderBackend} {s.GpuInitializationError}");
        for (int i = 0; i < Count; i++)
        {
            int x = i % Columns * Cell, y = i / Columns * Cell;
            if (_surface is null)
            {
                var button = _buttons[i];
                if (button.ActualWidth != Cell || button.ActualHeight != Cell ||
                    Canvas.GetLeft(button) != x || Canvas.GetTop(button) != y)
                    throw new InvalidOperationException($"Invalid XAML cell {i}.");
            }
            else
            {
                var box = _surface.ProbeScene.Boxes[2 + i + i / Columns];
                if (box.Node.Id != $"b{i}" || box.Bounds != new UiRect(24 + x, 24 + y, Cell, Cell))
                    throw new InvalidOperationException($"Invalid Fluent cell {i}, {box.Bounds}.");
                _nodes[i] = box.Node;
            }
        }
    }

    private void FocusAt(int i)
    {
        bool ok = _surface is null ? _buttons[i].Focus(FocusState.Keyboard) : _surface.ProbeScene.FocusNode(_nodes[i]);
        if (!ok) throw new InvalidOperationException($"Cannot focus {i}.");
    }

    private bool Navigate(FocusNavigationDirection direction, int expected)
    {
        if (_surface is null)
            return FocusManager.FindNextElement(direction, _options) is Button button &&
                button == _buttons[expected] && button.Focus(FocusState.Keyboard);
        var scene = _surface.ProbeScene;
        bool moved = direction switch
        {
            FocusNavigationDirection.Next => scene.MoveFocus(false),
            FocusNavigationDirection.Previous => scene.MoveFocus(true),
            FocusNavigationDirection.Right => scene.MoveFocus(FluentKey.Right),
            FocusNavigationDirection.Left => scene.MoveFocus(FluentKey.Left),
            FocusNavigationDirection.Down => scene.MoveFocus(FluentKey.Down),
            _ => scene.MoveFocus(FluentKey.Up)
        };
        return moved && scene.Focused == _nodes[expected];
    }

    private bool Hit(int i)
    {
        int x = 24 + i % Columns * Cell + Cell / 2;
        int y = 24 + i / Columns * Cell + Cell / 2;
        if (_surface is null)
        {
            foreach (var child in VisualTreeHelper.FindElementsInHostCoordinates(new Windows.Foundation.Point(x, y), _root))
                if (child is Button button) return button == _buttons[i];
            return false;
        }
        _surface.ProbeScene.MovePointer(x, y);
        return _surface.ProbeScene.Hovered == _nodes[i];
    }

    private async Task RunAsync(string kind)
    {
        int origin = kind == "reverse" ? 1700 : 201;
        int index = origin;
        FocusAt(origin);
        var times = new long[Batch];
        long firstBytes = GC.GetAllocatedBytesForCurrentThread();
        long begin = Stopwatch.GetTimestamp();
        Step(0);
        double firstMs = Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        firstBytes = GC.GetAllocatedBytesForCurrentThread() - firstBytes;
        for (int i = 1; i < 32; i++)
        {
            Step(i);
            if (Stopwatch.GetElapsedTime(begin).TotalMilliseconds >= 24)
            {
                await Task.Delay(1);
                begin = Stopwatch.GetTimestamp();
            }
        }
        await Task.Delay(1);
        index = origin;
        FocusAt(origin);
        // Yield the dispatcher even when a single XAML focus search consumes the time slice.
        // Per-step timings exclude the yields. Process CPU and elapsed time include them.
        int yields = 0;
        long maxSlice = 0, stepBytes = 0;
        Begin();
        long slice = _start;
        for (int i = 0; i < Batch; i++)
        {
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            Step(i);
            long end = Stopwatch.GetTimestamp();
            times[i] = end - start;
            stepBytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
            maxSlice = Math.Max(maxSlice, end - slice);
            if (i + 1 < Batch && ((i + 1) % 32 == 0 || (end - slice) * 1000 >= 24 * Stopwatch.Frequency))
            {
                yields++;
                await Task.Delay(1);
                slice = Stopwatch.GetTimestamp();
            }
        }
        Record(kind, times, firstMs, firstBytes, yields, maxSlice, stepBytes);
        _surface?.ProbeScene.LeavePointer();

        void Step(int i)
        {
            if (kind == "pointer")
            {
                if (!Hit(i * 37 % Count)) throw new InvalidOperationException($"Hit mismatch at {i}.");
                return;
            }
            var direction = kind switch
            {
                "tab" => FocusNavigationDirection.Next,
                "reverse" => FocusNavigationDirection.Previous,
                _ => (i / 16 % 4) switch
                {
                    0 => FocusNavigationDirection.Right, 1 => FocusNavigationDirection.Down,
                    2 => FocusNavigationDirection.Left, _ => FocusNavigationDirection.Up
                }
            };
            index += direction switch
            {
                FocusNavigationDirection.Down => Columns, FocusNavigationDirection.Up => -Columns,
                FocusNavigationDirection.Previous or FocusNavigationDirection.Left => -1, _ => 1
            };
            if (!Navigate(direction, index)) throw new InvalidOperationException($"{direction} mismatch at {i}, expected {index}.");
        }
    }

    private void Tick(object? sender, object args)
    {
        try
        {
            long now = Stopwatch.GetTimestamp();
            if (_step > -20)
            {
                if (_surface?.VerificationError is { } error) throw new InvalidOperationException(error);
                if (_surface != null && _surface.RenderedFrameCount <= _frame) return;
                if (_surface is null)
                {
                    var target = FocusManager.GetFocusedElement(_root.XamlRoot) as Button;
                    if (target != _buttons[_step + 20])
                        throw new InvalidOperationException($"Wrong XAML focus at {_step}, actual index {target?.TabIndex}.");
                }
                else if (_surface.ProbeScene.Focused != _nodes[_step + 20])
                    throw new InvalidOperationException($"Wrong Fluent focus at {_step}.");
            }
            if (_step > 0) _frames[_step - 1] = now - _request;
            if (_step == Frames)
            {
                Record("paint", _frames, 0, 0);
                Finish(null);
                return;
            }
            if (_step == 0)
            {
                if (_surface is { } s)
                {
                    if (_verify && s.VerifiedUpdates != 4) throw new InvalidOperationException("Missing readbacks.");
                    s.PaintedBoxes = s.UpdateDrawTicks = 0;
                }
                Begin();
            }
            _step++;
            if (_verify && _surface != null && _step is >= -10 and <= -7) _surface.VerifyNextUpdate = true;
            _frame = _surface?.RenderedFrameCount ?? 0;
            _request = Stopwatch.GetTimestamp();
            if (!(_surface?.NavigateTab(false) ?? Navigate(FocusNavigationDirection.Next, _step + 20)))
                throw new InvalidOperationException("Tab failed.");
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    private void Begin()
    {
        _process.Refresh();
        _initial = _process.PrivateMemorySize64;
        _cpu = _process.TotalProcessorTime.TotalMilliseconds;
        _bytes = GC.GetAllocatedBytesForCurrentThread();
        _start = Stopwatch.GetTimestamp();
    }

    private void Record(string kind, long[] times, double firstMs, long firstBytes,
        int yields = 0, long maxSlice = 0, long stepBytes = 0)
    {
        double elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - _bytes;
        double cpu = _process.TotalProcessorTime.TotalMilliseconds - _cpu;
        _process.Refresh();
        Array.Sort(times);
        double ms = 1000d / Stopwatch.Frequency;
        var w = _writer;
        w.WriteStartObject();
        w.WriteString("mode", _surface?.ActualRenderBackend.ToString() ?? "Xaml");
        w.WriteString("case", kind);
        w.WriteString("gpu", _surface?.GpuRendererName);
        w.WriteNumber("scale", _scale);
        w.WriteNumber("steps", times.Length);
        w.WriteNumber("firstMs", firstMs);
        w.WriteNumber("firstBytes", firstBytes);
        w.WriteNumber("cpuMs", cpu);
        w.WriteNumber("elapsedMs", elapsed);
        w.WriteNumber("meanMs", times.Average() * ms);
        w.WriteNumber("p95Ms", times[(int)Math.Ceiling(times.Length * .95) - 1] * ms);
        w.WriteNumber("bytes", bytes);
        if (kind != "paint")
        {
            w.WriteNumber("yields", yields);
            w.WriteNumber("maxSliceMs", maxSlice * ms);
            w.WriteNumber("stepBytes", stepBytes);
        }
        w.WriteNumber("initial", _initial);
        w.WriteNumber("end", _process.PrivateMemorySize64);
        if (kind == "paint" && _surface is { } surface)
        {
            w.WriteNumber("painted", surface.PaintedBoxes);
            w.WriteNumber("drawMs", surface.UpdateDrawTicks * ms);
        }
        w.WriteEndObject();
    }

    private void Finish(string? error)
    {
        CompositionTarget.Rendering -= Tick;
        if (error != null) _writer.WriteStringValue(error);
        _writer.WriteEndArray();
        _writer.Dispose();
        File.WriteAllBytes(Environment.GetEnvironmentVariable("FLUENT_UPDATE_REPORT")!, _report.ToArray());
        _process.Dispose();
        _window.Close();
    }
}
