using System.Diagnostics;
using SkiaSharp;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Windowing;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Tests;

internal static class MotionProbe
{
    internal static Microsoft.UI.Xaml.Window Open(FluentRenderBackend backend)
    {
        if (Environment.GetCommandLineArgs().Contains("--planes"))
        {
            var test = new FluentWindow { RenderBackend = backend, RenderProfile = FluentRenderProfile.Performance };
            test.AppWindow.Resize(new Windows.Graphics.SizeInt32(880,660));
            test.Activate();
            _ = Benchmark(test);
            return test;
        }
        var window = new MotionWindow { RenderBackend = backend };
        window.Activate();
        _ = VerifyAsync(window);
        return window;
    }

    private static async Task Benchmark(FluentWindow window)
    {
        string file = Path.Combine(Path.GetTempPath(), $"FluentWinUI-planes-{Environment.ProcessId}");
        string report;
        try
        {
            var surface = (FluentSurface)window.Content;
            const int count = 180;
            var rows = new (long Total, long Draw, long Submit, long Bytes, bool Partial)[count];
            using var process = Process.GetCurrentProcess();
            using var csv = new StreamWriter(file + ".csv");
            csv.WriteLine("backend,mode,frame,totalMs,drawMs,submitMs,managedBytes,privateDelta,heapDelta,cpuMs,rasterBufferBytes,gpuCacheBytes,partial,skiaCacheBytes,skiaCacheLimit,fontCacheBytes,batch,privateStart,privateEnd");
            foreach (string mode in new[] { "flat", "projected", "incremental", "transparent", "glass" })
            {
                bool projected = mode != "flat";
                bool partial = mode == "incremental";
                bool material = mode is "transparent" or "glass";
                var grid = FluentElement.Panel("grid").VStack().Gap(10);
                for (int y = 0; y < 4; ++y)
                {
                    var line = FluentElement.Panel($"row{y}").HStack().Gap(12);
                    for (int x = 0; x < (material ? 1 : 5); ++x)
                    {
                        var motion = Motion.PingPong(-18,18,1.2 + .1*x);
                        var tile = FluentElement.Panel($"tile{x}").Size(110,76).BorderRadius(10)
                            .Background("#207080").Child(UI.Text("Atlas").Color("#FFFFFF"));
                        if (material) tile.Background("#00000000").Glass(mode == "glass" ? 6 : 0, "#8049B5AA");
                        line.Child(projected ? tile.Rotate(y: motion) : tile.Rotate(motion));
                    }
                    grid.Child(line);
                }
                long start = window.RenderedFrameCount;
                surface.Mount(grid);
                await WaitForAsync(() => window.RenderedFrameCount > start, "Benchmark startup failed");
                if (!surface.ProbeScene.PaintMotionEnabled || surface.BenchmarkPaused)
                    throw new InvalidOperationException("Measurements require an active window with animations enabled.");
                surface.PaintBenchmarkFrame();
                if (partial || mode == "glass")
                    for (int i = 0; i < 10; ++i) surface.VerifyBenchmarkFrame(partial);
                for (int i = 0; i < 60; ++i) surface.PaintBenchmarkFrame(!partial);
                int batches = mode == "glass" && Environment.GetCommandLineArgs().Contains("--soak") ? 6 : 1;
                for (int batch = 0; batch < batches; ++batch)
                {
                    process.Refresh();
                    long initial = process.PrivateMemorySize64, heap = GC.GetTotalMemory(false);
                    var cpu = process.TotalProcessorTime;
                    for (int i = 0; i < count; ++i)
                    {
                        long d = surface.UpdateDrawTicks, s = surface.SubmitTicks;
                        long bytes = GC.GetAllocatedBytesForCurrentThread();
                        long t = Stopwatch.GetTimestamp();
                        surface.PaintBenchmarkFrame(!partial);
                        rows[i] = (Stopwatch.GetTimestamp()-t,surface.UpdateDrawTicks-d,surface.SubmitTicks-s,
                            GC.GetAllocatedBytesForCurrentThread()-bytes, surface.BenchmarkWasPartial);
                    }
                    process.Refresh();
                    long final = process.PrivateMemorySize64;
                    long privateDelta = final-initial, heapDelta = GC.GetTotalMemory(false)-heap;
                    double cpuMs = (process.TotalProcessorTime-cpu).TotalMilliseconds;
                    double tick = 1000d / Stopwatch.Frequency;
                    var skiaCache = SKGraphics.GetResourceCacheTotalBytesUsed();
                    var limit = SKGraphics.GetResourceCacheTotalByteLimit();
                    var fontCache = SKGraphics.GetFontCacheUsed();
                    for (int i = 0; i < count; ++i)
                    {
                        var r = rows[i];
                        csv.WriteLine(FormattableString.Invariant($"{window.ActualRenderBackend},{mode},{i},{tick*r.Total:F5},{tick*r.Draw:F5},{tick*r.Submit:F5},{r.Bytes},{privateDelta},{heapDelta},{cpuMs:F3},{surface.NativeRasterBytes},{surface.GpuCacheBytes},{r.Partial},{skiaCache},{limit},{fontCache},{batch},{initial},{final}"));
                    }
                    await csv.FlushAsync();
                    await Task.Delay(50);
                }
            }
            report = $"PASS {window.ActualRenderBackend} scale {surface.XamlRoot.RasterizationScale}, {surface.VerifiedUpdates} pixel comparisons, {surface.GpuSelectionDetail}";
        }
        catch (Exception e) { report = $"FAIL {e}"; Environment.ExitCode = 1; }
        await File.WriteAllTextAsync(file + ".txt", report);
        window.Close();
    }

    private static async Task VerifyAsync(MotionWindow window)
    {
        string report;
        try
        {
            await WaitForAsync(() => window.RenderedFrameCount > 0, "The first frame was not rendered.");
            if (window.RenderProfile != FluentRenderProfile.Performance)
                throw new InvalidOperationException("New FluentWindow must default to Performance.");
            window.RenderProfile = FluentRenderProfile.Auto;
            if (window.RenderProfile != FluentRenderProfile.Performance)
                throw new InvalidOperationException("Legacy Auto must normalize to Performance.");
            if (!new UISettings().AnimationsEnabled)
            {
                await RequireIdleAsync(window, "reduced motion");
                report = "PASS. Reduced motion: zero new frames.";
            }
            else
            {
                long initial = window.RenderedFrameCount;
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "The visible loop did not animate.");

                var other = new Microsoft.UI.Xaml.Window { Title = "FluentWinUI focus probe" };
                try
                {
                    other.Activate();
                    await WaitForAsync(() => ((FluentSurface)window.Content).BenchmarkPaused, "Inactive clock not paused");
                    await RequireIdleAsync(window, "inactive");
                    initial = window.RenderedFrameCount;
                }
                finally { other.Close(); window.Activate(); }
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "Window activation did not resume motion.");
                var presenter = (OverlappedPresenter)window.AppWindow.Presenter;
                presenter.Minimize();
                await WaitForAsync(() => presenter.State == OverlappedPresenterState.Minimized, "Window did not minimize.");
                await RequireIdleAsync(window, "minimized");
                initial = window.RenderedFrameCount;
                presenter.Restore();
                window.Activate();
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "Restoring did not resume the loop.");

                window.RenderProfile = FluentRenderProfile.BatterySaver;
                await Task.Delay(150);
                initial = window.RenderedFrameCount;
                long start = Stopwatch.GetTimestamp();
                await Task.Delay(500);
                double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                long batteryFrames = window.RenderedFrameCount - initial;
                if (batteryFrames == 0 || batteryFrames > elapsedMs * 30 / 1000 + 2)
                    throw new InvalidOperationException($"BatterySaver drew {batteryFrames} frames in {elapsedMs:F0} ms.");

                window.SetIndicatorVisible(false);
                await RequireIdleAsync(window, "collapsed");
                initial = window.RenderedFrameCount;
                // Automation input must still trigger a fresh paint with no animation subscription.
                var surface = (FluentSurface)window.Content;
                var root = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(surface)
                    ?? throw new InvalidOperationException("Missing automation root.");
                var toggle = root.GetChildren().Single(peer => peer.GetAutomationId() == "toggle-motion");
                var invoke = (Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)toggle.GetPattern(
                    Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke);
                invoke.Invoke();
                await WaitForAsync(() => window.RenderedFrameCount > initial, "BatterySaver ignored automation input on an idle screen.");
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "Showing the ring did not restart the loop.");
                window.RenderProfile = FluentRenderProfile.Performance;
                initial = window.RenderedFrameCount;
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "Performance did not resume after changing profile.");
                report = $"PASS. Performance default, legacy Auto normalized, active profile switch and idle automation. Inactive, minimized and collapsed: zero new frames. BatterySaver: {batteryFrames} frames in {elapsedMs:F0} ms.";
            }
        }
        catch (Exception error)
        {
            report = $"FAIL. {error}";
            Environment.ExitCode = 1;
        }

        await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), $"FluentWinUI-motion-{Environment.ProcessId}.txt"), report);
        window.Close();
    }

    private static async Task RequireIdleAsync(MotionWindow window, string state)
    {
        await Task.Delay(200);
        long frames = window.RenderedFrameCount;
        await Task.Delay(300);
        if (window.RenderedFrameCount != frames)
            throw new InvalidOperationException($"The {state} scene kept drawing new frames.");
    }

    private static async Task WaitForAsync(Func<bool> check, string message)
    {
        long start = Stopwatch.GetTimestamp();
        while (!check())
        {
            if (Stopwatch.GetElapsedTime(start) > TimeSpan.FromSeconds(5))
                throw new InvalidOperationException(message);
            await Task.Delay(25);
        }
    }
}
