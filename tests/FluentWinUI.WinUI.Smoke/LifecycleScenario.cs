using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

internal sealed partial class HostScenario
{
    private const int Cycles = 20;
    private const int IdleMs = 120;
    private static readonly bool ObserveRendered = Environment.GetEnvironmentVariable("FLUENT_LIFE_RENDERED") == "1";
    private static readonly double TickMs = 1000d / Stopwatch.Frequency;

    internal static Window OpenLifecycle(FluentRenderBackend? mode)
    {
        var keeper = new Window { Content = new Grid() };
        keeper.Activate();
        keeper.AppWindow.Hide();
        _ = RunCyclesAsync(keeper, mode);
        return keeper;
    }

    private sealed record ClosedForm(WeakReference Window, WeakReference Root,
        WeakReference[] Editors, WeakReference[] Peers);

    private static async Task RunCyclesAsync(Window keeper, FluentRenderBackend? mode)
    {
        bool collect = Environment.GetEnvironmentVariable("FLUENT_LIFE_GC") == "1";
        using var process = Process.GetCurrentProcess();
        using var buffer = new MemoryStream();
        using var log = new Utf8JsonWriter(buffer);
        var previous = new List<ClosedForm>();
        log.WriteStartObject();
        log.WriteString("mode", mode?.ToString() ?? "Xaml");
        log.WriteBoolean("collect", collect);
        log.WriteBoolean("observeRendered", ObserveRendered);
        log.WriteNumber("pid", process.Id);
        log.WriteNumber("launchMs", (DateTime.UtcNow - process.StartTime.ToUniversalTime()).TotalMilliseconds);
        log.WriteNumber("launchCpuMs", process.TotalProcessorTime.TotalMilliseconds);
        log.WriteNumber("launchPrivate", process.PrivateMemorySize64);
        var areas = DisplayArea.FindAll();
        log.WriteNumber("screens", areas.Count);
        log.WriteStartArray("cycles");
        string? error = null;
        try
        {
            await Task.Delay(200);
            for (int i = 0; i < Cycles; i++)
            {
                var form = new HostScenario(mode) { _scale = keeper.Content.XamlRoot.RasterizationScale };
                log.WriteStartObject();
                log.WriteNumber("cycle", i + 1);
                try
                {
                    await form.CycleAsync(log, previous, areas, i, collect);
                }
                finally
                {
                    log.WriteEndObject();
                    form._window?.Close();
                    form._process.Dispose();
                }
                await Task.Delay(1);
            }
        }
        catch (Exception ex) { error = ex.ToString(); }
        log.WriteEndArray();
        if (error != null) log.WriteString("error", error);
        // Sample normal teardown separately from the diagnostic processes with explicit GC.
        await Task.Delay(2200);
        if (collect) await CollectAsync();
        process.Refresh();
        log.WriteNumber("restPrivate", process.PrivateMemorySize64);
        log.WriteNumber("restDisplays", AngleGpuSurface.ActiveDisplays);
        log.WriteNumber("restWindows", previous.Count(p => p.Window.Target != null));
        log.WriteNumber("restRoots", previous.Count(p => p.Root.Target != null));
        log.WriteStartArray("survivors");
        for (int c = 0; c < previous.Count; c++)
        {
            var saved = previous[c];
            for (int i = 0; i < Count; i++)
            {
                if (saved.Editors[i].Target != null) log.WriteStringValue($"{c + 1}:field{i}");
                if (saved.Peers[i]?.Target != null) log.WriteStringValue($"{c + 1}:peer{i}");
                if ((i + 1) % 16 == 0) await Task.Delay(1);
            }
            await Task.Delay(1);
        }
        log.WriteEndArray();
        log.WriteEndObject();
        log.Flush();
        File.WriteAllBytes(Environment.GetEnvironmentVariable("FLUENT_LIFE_REPORT")!, buffer.ToArray());
        keeper.Close();
    }

    private async Task CycleAsync(Utf8JsonWriter log, List<ClosedForm> previous,
        IReadOnlyList<DisplayArea> areas, int cycle, bool collect)
    {
        bool automation = cycle % 2 == 1;
        log.WriteBoolean("automation", automation);
        log.WriteString("start", DateTime.UtcNow);
        log.WriteNumber("priorRoots", previous.Count(p => p.Root.Target != null));
        log.WriteNumber("priorDisplays", AngleGpuSurface.ActiveDisplays);
        AngleGpuSurface.SwapTicks = 0;
        Begin();
        await MountAsync();
        await FrameAsync(() => _window.Content.ActualSize.Y > 0 && (_surface?.RenderedFrameCount ?? 1) > 0);
        log.WriteNumber("openMs", Stopwatch.GetElapsedTime(_start).TotalMilliseconds);
        log.WriteNumber("openBytes", GC.GetAllocatedBytesForCurrentThread() - _bytes);
        log.WriteNumber("openCpuMs", CpuDelta());
        log.WriteNumber("before", _initial);
        log.WriteNumber("openPrivate", PrivateBytes());
        log.WriteNumber("scale", _window.Content.XamlRoot.RasterizationScale);
        log.WriteNumber("openDrawMs", (_surface?.UpdateDrawTicks ?? 0) * TickMs);
        log.WriteNumber("openSubmitMs", (_surface?.SubmitTicks ?? 0) * TickMs);
        log.WriteNumber("openSwapMs", AngleGpuSurface.SwapTicks * TickMs);
        await Task.Delay(80);
        await InspectAsync(automation);
        log.WriteNumber("maxSliceMs", _longestSlice * TickMs);
        log.WriteNumber("yields", _sliceYields);
        CheckBackend();
        log.WriteString("gpu", _surface?.GpuRendererName);
        log.WriteString("adapter", _surface?.GpuSelectionDetail);
        log.WriteNumber("displays", AngleGpuSurface.ActiveDisplays);
        log.WriteNumber("cache", _surface?.GpuCacheBytes ?? 0);
        await ExerciseFocusAsync(automation);
        await SampleIdleAsync(log, "idle");

        var presenter = (OverlappedPresenter)_window.AppWindow.Presenter;
        presenter.Minimize();
        for (int t = 0; t < 100 && presenter.State != OverlappedPresenterState.Minimized; t++) await Task.Delay(15);
        if (presenter.State != OverlappedPresenterState.Minimized) throw new InvalidOperationException("Minimize failed");
        await SampleIdleAsync(log, "min");
        long frame = _surface?.RenderedFrameCount ?? 0;
        long restore = Stopwatch.GetTimestamp();
        presenter.Restore();
        _window.Activate();
        await FrameAsync(() => presenter.State != OverlappedPresenterState.Minimized &&
            ReferenceEquals(FocusManager.GetFocusedElement(_window.Content.XamlRoot), Editor(4)) &&
            (_surface == null || _surface.RenderedFrameCount > frame));
        log.WriteNumber("restoreMs", Stopwatch.GetElapsedTime(restore).TotalMilliseconds);
        log.WriteNumber("restoreScale", _window.Content.XamlRoot.RasterizationScale);
        log.WriteBoolean("focusPending", _surface != null && _surface.ProbeScene.Focused?.Id != _ids[4]);
        // Native focus and the routed GotFocus event need not land in the same frame.
        await FrameAsync(() => (_surface == null || _surface.ProbeScene.Focused?.Id == _ids[4]) &&
            ReferenceEquals(FocusManager.GetFocusedElement(_window.Content.XamlRoot), Editor(4)));
        log.WriteNumber("focusReadyMs", Stopwatch.GetElapsedTime(restore).TotalMilliseconds);
        await Task.Delay(250);
        await FrameAsync(HasEditorFocus);
        ValidateEditor(automation);

        // Move only the test window, and keep the logical viewport fixed across monitors.
        var area = areas[cycle % areas.Count];
        if (areas.Count > 1)
        {
            var work = area.WorkArea;
            _window.AppWindow.Move(new(work.X + 24, work.Y + 24));
            await FrameAsync(() => DisplayArea.GetFromWindowId(_window.AppWindow.Id, DisplayAreaFallback.None)?.DisplayId.Value == area.DisplayId.Value);
        }
        double scale = _window.Content.XamlRoot.RasterizationScale;
        frame = _surface?.RenderedFrameCount ?? 0;
        int extra = cycle % 2 == 0 ? 8 : 16;
        _window.AppWindow.ResizeClient(new((int)Math.Ceiling((Width + 48 + extra) * scale),
            (int)Math.Ceiling((View + 48 + extra) * scale)));
        await FrameAsync(() => _surface == null || _surface.RenderedFrameCount > frame);
        await Task.Delay(60);
        await FrameAsync(HasEditorFocus);
        log.WriteNumber("resizedScale", _window.Content.XamlRoot.RasterizationScale);
        log.WriteNumber("resizedPrivate", PrivateBytes());
        CheckBackend();
        ValidateEditor(automation);
        CheckViewport(0);
        log.WriteNumber("cacheEnd", _surface?.GpuCacheBytes ?? 0);
        double liveCpu = CpuDelta();
        log.WriteNumber("liveCpuMs", liveCpu);
        log.WriteNumber("drawMs", (_surface?.UpdateDrawTicks ?? 0) * TickMs);
        log.WriteNumber("submitMs", (_surface?.SubmitTicks ?? 0) * TickMs);
        log.WriteNumber("swapMs", AngleGpuSurface.SwapTicks * TickMs);
        log.WriteNumber("beforeCloseEditors", _editors.Count(r => r.Target != null));
        log.WriteString("beforeCloseFocusIds", FocusIds());
        previous.Add(new(new(_window), new(_window.Content), _editors, _peers));
        log.WriteString("closing", DateTime.UtcNow);
        long close = Stopwatch.GetTimestamp();
        CloseForm();
        log.WriteNumber("closeMs", Stopwatch.GetElapsedTime(close).TotalMilliseconds);
        await ObserveIdleAsync(log, "closed");
        log.WriteNumber("closeCpuMs", CpuDelta() - liveCpu);
        log.WriteNumber("after", PrivateBytes());
        log.WriteNumber("afterDisplays", AngleGpuSurface.ActiveDisplays);
        log.WriteString("afterFocusIds", FocusIds());
        if (collect) await CollectAsync();
        log.WriteNumber("settled", PrivateBytes());
        log.WriteNumber("liveRoots", previous.Count(p => p.Root.Target != null));
        log.WriteNumber("liveWindows", previous.Count(p => p.Window.Target != null));
        log.WriteNumber("liveEditors", _editors.Count(r => r.Target != null));
        log.WriteNumber("livePeers", _peers.Count(r => r?.Target != null));
        log.WriteString("liveFocusIds", FocusIds());
        log.WriteString("end", DateTime.UtcNow);
    }

    private double CpuDelta() => _process.TotalProcessorTime.TotalMilliseconds - _cpu;
    private long PrivateBytes() { _process.Refresh(); return _process.PrivateMemorySize64; }
    private string FocusIds() => string.Join(",", _ids.Take(5).Where((_, i) => _editors[i].Target != null));

    private static async Task CollectAsync()
    {
        for (int i = 0; i < 3; i++)
        {
            await Task.Run(() => { GC.Collect(); GC.WaitForPendingFinalizers(); });
            await Task.Delay(60);
        }
    }

    private async Task SampleIdleAsync(Utf8JsonWriter log, string phase)
    {
        await Task.Delay(100);
        long frames = _surface?.RenderedFrameCount ?? 0;
        double cpu = CpuDelta();
        long start = Stopwatch.GetTimestamp();
        await ObserveIdleAsync(log, phase);
        log.WriteNumber(phase + "Ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        log.WriteNumber(phase + "CpuMs", CpuDelta() - cpu);
        if (_surface != null) log.WriteNumber(phase + "Frames", _surface.RenderedFrameCount - frames);
        log.WriteNumber(phase + "Private", PrivateBytes());
        log.WriteNumber(phase + "Cache", _surface?.GpuCacheBytes ?? 0);
        log.WriteNumber(phase + "Scale", _window.Content.XamlRoot.RasterizationScale);
    }

    // Window-independent WinUI callbacks, not physical presents. Keep the observer
    // out of the main series because subscribing can itself change the rendering cadence.
    private static async Task ObserveIdleAsync(Utf8JsonWriter log, string phase)
    {
        if (!ObserveRendered)
        {
            await Task.Delay(IdleMs);
            return;
        }
        int frames = 0;
        void CountFrame(object? sender, object args) => frames++;
        CompositionTarget.Rendered += CountFrame;
        try { await Task.Delay(IdleMs); }
        finally { CompositionTarget.Rendered -= CountFrame; }
        log.WriteNumber(phase + "Rendered", frames);
    }

    private async Task ExerciseFocusAsync(bool automation)
    {
        for (int i = 0; i < 5; i++)
        {
            var editor = Editor(i);
            if (i > 0 && !(_surface?.NavigateTab(false) ?? editor.Focus(FocusState.Keyboard)))
                throw new InvalidOperationException($"Cannot focus field{i}");
            await FrameAsync(() => ReferenceEquals(FocusManager.GetFocusedElement(editor.XamlRoot), editor) &&
                (_surface == null || _surface.ProbeScene.Focused?.Id == _ids[i]));
        }
        var last = Editor(4);
        last.Text = "Edición 日 🧭";
        last.Select(1, 3);
        await FrameAsync(() => _surface == null || _fields[4].Text == last.Text);
        ValidateEditor(automation);
        // Keep the selection stable while the system reactivates the test window.
        last.IsReadOnly = true;
        last.Select(1, 3);
        await FrameAsync(() => last.IsReadOnly);
        ValidateEditor(automation);
    }

    private bool HasEditorFocus() =>
        ReferenceEquals(FocusManager.GetFocusedElement(_window.Content.XamlRoot), Editor(4)) &&
        (_surface == null || _surface.ProbeScene.Focused?.Id == _ids[4]);

    private void ValidateEditor(bool automation)
    {
        var editor = Editor(4);
        if (!ReferenceEquals(FocusManager.GetFocusedElement(editor.XamlRoot), editor) ||
            editor.Text != "Edición 日 🧭" || editor.SelectionStart != 1 || editor.SelectionLength != 3 ||
            (_surface != null && _surface.ProbeScene.Focused?.Id != _ids[4]))
            throw new InvalidOperationException($"Selection {editor.SelectionStart}/{editor.SelectionLength}, native {editor.FocusState}, scene {_surface?.ProbeScene.Focused?.Id}, text match {editor.Text == "Edición 日 🧭"}");
        if (automation) CheckPeers();
    }

    private void CheckBackend()
    {
        if (_surface != null && (_surface.ActualRenderBackend != backend || _surface.GpuInitializationError != null ||
            backend == FluentRenderBackend.Gpu && (_surface.GpuSelectionDetail == null ||
                _surface.GpuSelectionDetail.Contains("Intento anterior"))))
            throw new InvalidOperationException($"Backend mismatch {_surface.GpuSelectionDetail} {_surface.GpuInitializationError}");
    }
}
