using System.Diagnostics;
using FluentWinUI.Hosting;
using Microsoft.UI.Windowing;
using Windows.UI.ViewManagement;

namespace FluentWinUI.Tests;

internal static class MotionProbe
{
    internal static MotionWindow Open(FluentRenderBackend backend)
    {
        var window = new MotionWindow { RenderBackend = backend };
        window.Activate();
        _ = VerifyAsync(window);
        return window;
    }

    private static async Task VerifyAsync(MotionWindow window)
    {
        string report;
        try
        {
            await WaitForAsync(() => window.RenderedFrameCount > 0, "The first frame was not rendered.");
            if (!new UISettings().AnimationsEnabled)
            {
                await RequireIdleAsync(window, "reduced motion");
                report = "PASS. Reduced motion: zero new frames.";
            }
            else
            {
                long initial = window.RenderedFrameCount;
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "The visible loop did not animate.");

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
                if (batteryFrames == 0 || batteryFrames > elapsedMs / 32 + 2)
                    throw new InvalidOperationException($"BatterySaver drew {batteryFrames} frames in {elapsedMs:F0} ms.");

                window.SetIndicatorVisible(false);
                await RequireIdleAsync(window, "collapsed");
                initial = window.RenderedFrameCount;
                window.SetIndicatorVisible(true);
                await WaitForAsync(() => window.RenderedFrameCount > initial + 4, "Showing the ring did not restart the loop.");
                report = $"PASS. Running and resumed. Minimized and collapsed: zero new frames. BatterySaver: {batteryFrames} frames in {elapsedMs:F0} ms.";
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
