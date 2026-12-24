using System.Diagnostics;
using System.Globalization;
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using TextAlignment = FluentWinUI.Core.TextAlignment;

namespace FluentWinUI.Tests;

internal static class ScrollProbe
{
    private const int Frames = 720;
    private const int RowHeight = 38;

    internal static Window Open(FluentRenderBackend backend)
    {
        var surface = new FluentSurface { RenderBackend = backend, RenderProfile = FluentRenderProfile.Performance };
        var window = new Window { Content = surface, Title = "FluentWinUI Scroll Probe" };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 540));
        FluentElement.VirtualList("activity", 100_000, RowHeight, index =>
            FluentElement.Button($"row-{index}").Text($"Elemento {index + 1:D6}").TextAlign(TextAlignment.Left)
                .Background(index % 2 == 0 ? ThemeColor.SurfaceRaised : ThemeColor.SurfaceInset)
                .Hover(ThemeColor.ButtonHover)).Height(400).Apply(surface);
        window.Activate();
        _ = MeasureAsync(window, surface);
        return window;
    }

    private static async Task MeasureAsync(Window window, FluentSurface surface)
    {
        string path = Environment.GetEnvironmentVariable("FLUENT_SCROLL_REPORT") ??
            Path.Combine(Path.GetTempPath(), $"FluentWinUI-scroll-{Environment.ProcessId}.txt");
        try
        {
            await Task.Delay(750);
            for (int i = 1; i <= 30; i++)
            {
                surface.ScrollProbeTo(i * RowHeight);
                await Task.Delay(16);
            }

            using var process = Process.GetCurrentProcess();
            long privateStart = process.PrivateMemorySize64;
            long peakPrivate = privateStart;
            long peakCache = surface.GpuCacheBytes;
            long frameStart = surface.RenderedFrameCount;
            var cpuStart = process.TotalProcessorTime;
            long bytesStart = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 1; i <= Frames; i++)
            {
                surface.ScrollProbeTo((i + 30) * RowHeight);
                await Task.Delay(16);
                if (i % 30 == 0)
                {
                    process.Refresh();
                    peakPrivate = Math.Max(peakPrivate, process.PrivateMemorySize64);
                    peakCache = Math.Max(peakCache, surface.GpuCacheBytes);
                }
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytesStart;
            var elapsed = Stopwatch.GetElapsedTime(start);
            var cpu = process.TotalProcessorTime - cpuStart;
            long rendered = surface.RenderedFrameCount - frameStart;
            if (surface.ActualRenderBackend != surface.RenderBackend || rendered < Frames - 1)
                throw new InvalidOperationException($"Backend {surface.ActualRenderBackend}, rendered {rendered} of {Frames}. {surface.GpuInitializationError}");

            string report = string.Create(CultureInfo.InvariantCulture,
                $"pid={Environment.ProcessId},{surface.ActualRenderBackend},frames={rendered},seconds={elapsed.TotalSeconds:F2},cpu_ms={cpu.TotalMilliseconds:F1},ui_bytes={allocated},private_start={privateStart},private_peak={peakPrivate},gpu_cache_peak={peakCache}");
            File.WriteAllText(path, report);
        }
        catch (Exception error)
        {
            File.WriteAllText(path, error.ToString());
        }
        finally
        {
            window.Close();
        }
    }
}
