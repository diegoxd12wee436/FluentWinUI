using System.Diagnostics;
using System.Text.Json;
using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    internal TextBox ProbeEditor(FluentTextBox field) =>
        _textBoxes.Single(pair => pair.Key.TextBox == field).Value.Control;
    internal int ProbeEditorCount => _textBoxes.Count;
    internal void ProbeArrangeEditors() => ArrangeTextBoxes((float)ActualWidth, (float)ActualHeight);
}

internal sealed partial class HostScenario(FluentRenderBackend? backend)
{
    private const int Count = 50, Row = 64, View = Row * 6, Width = 432;
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly MemoryStream _report = new();
    private readonly ScrollPosition _position = new();
    private readonly WeakReference[] _editors = new WeakReference[Count], _peers = new WeakReference[Count];
    private readonly FluentTextBox[] _fields = new FluentTextBox[Count];
    private readonly string[] _ids = Enumerable.Range(0, Count).Select(i => $"field{i}").ToArray();
    private Window _window = null!;
    private FluentSurface? _surface;
    private ScrollViewer? _viewer;
    private StackPanel? _stack;
    private AutomationPeer _parent = null!;
    private Utf8JsonWriter _writer = null!;
    private double _scale, _cpu;
    private string? _gpu;
    private long _start, _bytes, _initial;
    private int _removed;
    private int _step;
    private string? _phase;
    private static string Label(int i) => $"Campo {i + 1}";

    internal static Window Open(FluentRenderBackend? backend)
    {
        // Keep the dispatcher alive to sample after closing the actual form.
        var keeper = new Window { Content = new Grid() };
        keeper.Activate();
        keeper.AppWindow.Hide();
        _ = new HostScenario(backend).RunAsync(keeper);
        return keeper;
    }

    private async Task RunAsync(Window keeper)
    {
        using var writer = _writer = new(_report);
        writer.WriteStartArray();
        try
        {
            await Task.Delay(200);
            _scale = keeper.Content.XamlRoot.RasterizationScale;
            Begin();
            await MountAsync();
            await FrameAsync(() => (_surface?.RenderedFrameCount ?? 1) > 0 && _window.Content.ActualSize.Y > 0);
            _gpu = _surface?.GpuRendererName;
            Record("open", [Stopwatch.GetTimestamp() - _start]);
            await Task.Delay(350);
            await InspectAsync();
            await FramesAsync("edit", 120);
            await FramesAsync("focus", 120);
            await FramesAsync("scroll", 120);
            await BatchAsync("peers");
            if (_surface != null) await BatchAsync("arrange");
            await FramesAsync("remove", 10);
            CheckRemoval();
            await Task.Delay(100);
            Begin();
            CloseForm();
            long close = Stopwatch.GetTimestamp() - _start;
            // Let Unloaded, COM releases and finalizers run outside the close latency.
            for (int i = 0; i < 3; i++)
            {
                await Task.Delay(150);
                await Task.Run(() => { GC.Collect(); GC.WaitForPendingFinalizers(); });
            }
            await Task.Delay(100);
            Record("close", [close]);
            // Do not extend the measured interval if WinUI releases focused controls late.
            if (_editors.Any(r => r.Target != null) || _peers.Any(r => r?.Target != null))
            {
                await Task.Delay(2000);
                await Task.Run(() => { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); });
                await Task.Delay(150);
                writer.WriteNumber("lateEditors", _editors.Count(r => r.Target != null));
                writer.WriteNumber("latePeers", _peers.Count(r => r?.Target != null));
            }
            writer.WriteEndObject();
        }
        catch (Exception e)
        {
            writer.WriteStringValue(e.ToString());
            _window?.Close();
        }
        writer.WriteEndArray();
        writer.Flush();
        File.WriteAllBytes(Environment.GetEnvironmentVariable("FLUENT_UPDATE_REPORT")!, _report.ToArray());
        _process.Dispose();
        keeper.Close();
    }

    private long _sliceStart, _longestSlice;
    private int _sliceSteps, _sliceYields;

    private void StartSlice()
    {
        _sliceStart = Stopwatch.GetTimestamp();
        _sliceSteps = 0;
    }

    private bool SliceFull()
    {
        long ticks = Stopwatch.GetTimestamp() - _sliceStart;
        _longestSlice = Math.Max(_longestSlice, ticks);
        return ++_sliceSteps >= 32 || ticks * 1000 >= 24 * Stopwatch.Frequency;
    }

    private async Task YieldSliceAsync()
    {
        _sliceYields++;
        await Task.Delay(1);
        StartSlice();
    }

    private async Task MountAsync()
    {
        _window = new Window { Title = $"M7 · {backend?.ToString() ?? "Xaml"}" };
        _window.AppWindow.ResizeClient(new((int)Math.Ceiling((Width + 48) * _scale), (int)Math.Ceiling((View + 48) * _scale)));
        if (backend == null)
        {
            _stack = new StackPanel();
            StartSlice();
            for (int i = 0; i < Count; i++)
            {
                var editor = new TextBox { Header = new TextBlock { Text = Label(i) }, Height = Row, Width = Width };
                AutomationProperties.SetName(editor, Label(i));
                AutomationProperties.SetAutomationId(editor, _ids[i]);
                _stack.Children.Add(editor);
                if (SliceFull()) await YieldSliceAsync();
            }
            _viewer = new ScrollViewer { Content = _stack, Width = Width, Height = View,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(24, 24, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
            _window.Content = _viewer;
        }
        else
        {
            _surface = new() { RenderBackend = backend.Value, RenderProfile = FluentRenderProfile.Performance,
                Theme = FluentTheme.Light };
            var form = FluentElement.Panel("form").Size(Width, View).VStack(0).Scroll(ScrollAxis.Vertical, _position);
            StartSlice();
            for (int i = 0; i < Count; i++)
            {
                int index = i;
                _fields[i] = FluentElement.TextBox(_ids[i], Label(i)).Size(Width, Row)
                    .Visibility(() => index > 0 && index <= _removed ? ElementVisibility.Collapsed : ElementVisibility.Visible);
                form.Child(_fields[i]);
                if (SliceFull()) await YieldSliceAsync();
            }
            form.Apply(_surface);
            _window.Content = _surface;
        }
        _window.Activate();
    }

    private async Task InspectAsync(bool automation = true)
    {
        if (_window.Content.XamlRoot.RasterizationScale != _scale ||
            _surface != null && (_surface.ActualRenderBackend != backend || _surface.GpuInitializationError != null))
            throw new InvalidOperationException($"Scale or backend mismatch: {_surface?.GpuInitializationError}");
        if (automation) _parent = FrameworkElementAutomationPeer.CreatePeerForElement(_window.Content)!;
        StartSlice();
        for (int i = 0; i < Count; i++)
        {
            if (i > 0 && SliceFull()) await YieldSliceAsync();
            var editor = _surface?.ProbeEditor(_fields[i]) ?? (TextBox)_stack!.Children[i];
            _editors[i] = new(editor);
            if (!automation) continue;
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(editor);
            if (peer == null && editor.Visibility == Visibility.Collapsed) continue;
            if (peer == null) throw new InvalidOperationException($"No peer for visible field {i}");
            _peers[i] = new(peer);
            if (peer.GetAutomationId() != _ids[i] || peer.GetName() != Label(i) ||
                peer.GetAutomationControlType() != AutomationControlType.Edit)
                throw new InvalidOperationException($"Invalid Edit peer {i}");
        }
        SliceFull();
        CheckViewport(0);
        if (automation) CheckPeers();
        if (!Editor(0).Focus(FocusState.Keyboard)) throw new InvalidOperationException("Cannot focus first editor");
    }

    private TextBox Editor(int i) => (TextBox)(_editors[i].Target ?? throw new InvalidOperationException($"Lost editor {i}"));

    private void CheckPeers()
    {
        int i = 0;
        foreach (var peer in _parent.GetChildren())
        {
            if (peer.GetAutomationControlType() != AutomationControlType.Edit) continue;
            if (i >= Count || !ReferenceEquals(peer, _peers[i].Target))
                throw new InvalidOperationException($"Unexpected peer at {i}: {peer.GetAutomationId()}");
            i++;
        }
        if (i != (_surface == null ? Count : View / Row)) throw new InvalidOperationException($"Found {i} peers");
    }

    private void CheckViewport(int offset)
    {
        double actual = _viewer?.VerticalOffset ?? _position.Offset;
        if (Math.Abs(actual - offset) > .01) throw new InvalidOperationException($"Scroll {actual} != {offset}");
        int first = offset / Row;
        var editor = Editor(first);
        if (_surface != null)
        {
            var clip = (RectangleGeometry)editor.Clip;
            if (Canvas.GetTop(editor) != 24 + first * Row - offset || clip.Rect.Y != offset % Row ||
                clip.Rect.Height != Row - offset % Row || editor.Width != Width || editor.Height != Row ||
                editor.Visibility != Visibility.Visible || first > 0 && Editor(first - 1).Visibility != Visibility.Collapsed)
                throw new InvalidOperationException($"Clip at {offset}: {Canvas.GetTop(editor)}, {clip.Rect}, {editor.Width}x{editor.Height}");
        }
        else if (_viewer!.ViewportHeight != View || editor.ActualHeight != Row || editor.ActualWidth != Width)
            throw new InvalidOperationException($"XAML viewport {_viewer.ViewportHeight}, {editor.ActualWidth}x{editor.ActualHeight}");
    }

    private async Task FramesAsync(string kind, int count)
    {
        await Task.Delay(120);
        var times = new long[count];
        var options = new FindNextElementOptions { SearchRoot = _window.Content };
        var first = Editor(0);
        _phase = kind;
        Begin();
        for (int i = 0; i < count; i++)
        {
            _step = i;
            long frame = _surface?.RenderedFrameCount ?? 0;
            int offset = Math.Min(i + 1, count - 1 - i) * 45;
            int target = (i + 1) % 8;
            if (target > 4) target = 8 - target;
            string value = $"Edición 日 🧭 {i}";
            long start = Stopwatch.GetTimestamp();
            switch (kind)
            {
                case "edit":
                    first.Text = value;
                    first.Select(1, 3);
                    break;
                case "focus":
                    bool reverse = i % 8 >= 4;
                    if (!(_surface?.NavigateTab(reverse) ?? (FocusManager.FindNextElement(reverse ?
                        FocusNavigationDirection.Previous : FocusNavigationDirection.Next, options) as TextBox)?.Focus(FocusState.Keyboard) ?? false))
                        throw new InvalidOperationException($"Tab at {i}");
                    break;
                case "scroll":
                    if (_surface != null) _surface.ScrollProbeTo(offset);
                    else _viewer!.ChangeView(null, offset, null, true);
                    break;
                case "remove":
                    _removed++;
                    if (_surface != null) _surface.InvalidateSceneLayout();
                    else _stack!.Children.RemoveAt(1);
                    break;
            }
            await FrameAsync(() => kind switch
            {
                "scroll" => Math.Abs((_viewer?.VerticalOffset ?? _position.Offset) - offset) < .01,
                "remove" => (_surface?.ProbeEditorCount ?? _stack!.Children.Count) == Count - _removed,
                "focus" => (_surface == null || _surface.RenderedFrameCount > frame) &&
                    (_surface == null || _surface.ProbeScene.Focused?.Id == _ids[target]) &&
                    ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), Editor(target)),
                "edit" => _surface == null || _fields[0].Text == value,
                _ => false
            });
            times[i] = Stopwatch.GetTimestamp() - start;
            if (kind == "edit" && (first.Text != value || first.SelectionStart != 1 || first.SelectionLength != 3 ||
                !ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), first)))
                throw new InvalidOperationException($"Edit at {i}");
            if (kind == "focus" && (!ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), Editor(target)) ||
                _surface != null && _surface.ProbeScene.Focused?.Id != _ids[target]))
                throw new InvalidOperationException($"Focus at {i}, expected {target}, scene {_surface?.ProbeScene.Focused?.Id}");
            if (kind == "scroll") CheckViewport(offset);
            if (kind == "remove" && (_surface?.ProbeEditor(_fields[0]) ?? _stack!.Children[0]) != first)
                throw new InvalidOperationException($"Replaced first editor at {i}");
        }
        Record(kind, times);
        if (kind == "scroll")
        {
            if (!first.Focus(FocusState.Keyboard)) throw new InvalidOperationException("Cannot return focus");
            first.Select(1, 3);
            await FrameAsync(() => ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), first));
            CheckPeers();
            if (!ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), first) ||
                first.Text != "Edición 日 🧭 119")
                throw new InvalidOperationException("Focus or value after scroll");
            if (Environment.GetEnvironmentVariable("FLUENT_HOST_INSPECT") is { } signal)
            {
                if (_surface != null) await CheckFractionalClipsAsync(_surface);
                File.WriteAllText(signal, WinRT.Interop.WindowNative.GetWindowHandle(_window).ToString());
                for (int i = 0; i < 600 && File.Exists(signal); i++) await Task.Delay(100);
                if (File.Exists(signal)) throw new TimeoutException("UIA inspection");
            }
        }
    }

    // A physical pixel expressed in DIPs. This exercises the clip math without changing system DPI.
    private async Task CheckFractionalClipsAsync(FluentSurface surface)
    {
        var first = Editor(0);
        var clip = (RectangleGeometry)first.Clip;
        foreach (double offset in new[] { 1d, 1 / 1.25, 1 / 1.5, 1 / 2d, 0d })
        {
            long frame = surface.RenderedFrameCount;
            surface.ScrollProbeTo(offset);
            await FrameAsync(() => surface.RenderedFrameCount > frame && _position.Offset == offset);
            var bottom = Editor(View / Row);
            if (!ReferenceEquals(first.Clip, clip) || Math.Abs(clip.Rect.Y - offset) > .001 ||
                Math.Abs(clip.Rect.Height + offset - Row) > .001 ||
                Math.Abs(Canvas.GetTop(first) + offset - 24) > .001 ||
                (offset == 0 ? bottom.Visibility != Visibility.Collapsed :
                    bottom.Visibility != Visibility.Visible || Math.Abs(((RectangleGeometry)bottom.Clip).Rect.Height - offset) > .001) ||
                !ReferenceEquals(FocusManager.GetFocusedElement(first.XamlRoot), first) ||
                first.SelectionStart != 1 || first.SelectionLength != 3)
                throw new InvalidOperationException($"Clip, selection or focus mismatch at {offset} DIPs");
        }
        CheckPeers();
    }

    private Task FrameAsync(Func<bool> ready)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        long start = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += Tick;
        return done.Task;
        void Tick(object? sender, object args)
        {
            try
            {
                if (ready()) done.SetResult();
                else if (Stopwatch.GetElapsedTime(start).TotalSeconds < 5) return;
                else
                {
                    var focus = FocusManager.GetFocusedElement(_window.Content.XamlRoot);
                    string? id = focus is TextBox box ? AutomationProperties.GetAutomationId(box) : focus?.GetType().Name;
                    done.SetException(new TimeoutException($"Timeout in {_phase} step {_step}, native {id}, scene {_surface?.ProbeScene.Focused?.Id}"));
                }
            }
            catch (Exception e) { done.TrySetException(e); }
            CompositionTarget.Rendering -= Tick;
        }
    }

    private async Task BatchAsync(string kind)
    {
        var times = new long[512];
        int yields = 0;
        long maxSlice = 0, stepBytes = 0, slice = Stopwatch.GetTimestamp();
        for (int i = -32; i < times.Length; i++)
        {
            if (i == 0)
            {
                Begin();
                slice = _start;
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            if (kind == "peers") CheckPeers();
            else
            {
                _surface!.ProbeArrangeEditors();
                if (Editor(0).SelectionStart != 1 || Editor(0).SelectionLength != 3)
                    throw new InvalidOperationException("Selection lost");
                CheckViewport(0);
            }
            long end = Stopwatch.GetTimestamp();
            if (i >= 0)
            {
                times[i] = end - start;
                maxSlice = Math.Max(maxSlice, end - slice);
                stepBytes += GC.GetAllocatedBytesForCurrentThread() - bytes;
            }
            if (i + 1 < times.Length && ((i + 1) % 32 == 0 || (end - slice) * 1000 >= 24 * Stopwatch.Frequency))
            {
                if (i >= 0) yields++;
                await Task.Delay(1);
                slice = Stopwatch.GetTimestamp();
            }
        }
        Record(kind, times, yields, maxSlice, stepBytes);
    }

    private void CheckRemoval()
    {
        foreach (var peer in _parent.GetChildren())
            if (_ids.Skip(1).Take(_removed).Contains(peer.GetAutomationId()))
                throw new InvalidOperationException("Removed peer still exposed");
        if (_surface != null)
        {
            _fields[1].Text = "Removed";
            if (_editors[1].Target is TextBox editor && editor.Text == "Removed")
                throw new InvalidOperationException("Removed editor still subscribed");
        }
    }

    private void CloseForm()
    {
        _window.Close();
        _window = null!;
        _parent = null!;
        _surface = null;
        _viewer = null;
        _stack = null;
        Array.Clear(_fields);
    }

    private void Begin()
    {
        if (_surface != null) _surface.UpdateDrawTicks = 0;
        _process.Refresh();
        _initial = _process.PrivateMemorySize64;
        _cpu = _process.TotalProcessorTime.TotalMilliseconds;
        _bytes = GC.GetAllocatedBytesForCurrentThread();
        _start = Stopwatch.GetTimestamp();
    }

    private void Record(string kind, long[] times, int yields = 0, long maxSlice = 0, long stepBytes = 0)
    {
        double elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - _bytes;
        double cpu = _process.TotalProcessorTime.TotalMilliseconds - _cpu;
        _process.Refresh();
        Array.Sort(times);
        double ms = 1000d / Stopwatch.Frequency;
        var w = _writer;
        w.WriteStartObject();
        w.WriteString("mode", backend?.ToString() ?? "Xaml");
        w.WriteString("case", kind);
        w.WriteString("gpu", _gpu);
        w.WriteNumber("scale", _scale);
        w.WriteNumber("steps", times.Length);
        w.WriteNumber("cpuMs", cpu);
        w.WriteNumber("elapsedMs", elapsed);
        w.WriteNumber("meanMs", times.Average() * ms);
        w.WriteNumber("p95Ms", times[(int)Math.Ceiling(times.Length * .95) - 1] * ms);
        w.WriteNumber("bytes", bytes);
        w.WriteNumber("yields", yields);
        w.WriteNumber("maxSliceMs", maxSlice * ms);
        w.WriteNumber("stepBytes", stepBytes);
        w.WriteNumber("initial", _initial);
        w.WriteNumber("end", _process.PrivateMemorySize64);
        if (_surface != null) w.WriteNumber("drawMs", _surface.UpdateDrawTicks * ms);
        if (_editors[0] != null)
        {
            // WinRT can recreate a managed projection while the native object is alive.
            w.WriteNumber("mounted", _surface?.ProbeEditorCount ?? _stack?.Children.Count ?? 0);
            w.WriteNumber("editors", _editors.Count(r => r.Target != null));
            w.WriteNumber("peers", _peers.Count(r => r?.Target != null));
            if (kind == "close")
                w.WriteString("remainingIds", string.Join(",", _ids.Where((_, i) => _editors[i].Target != null)));
        }
        if (kind != "close") w.WriteEndObject();
    }
}
