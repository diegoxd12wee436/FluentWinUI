using System.Diagnostics;
using Microsoft.UI.Dispatching;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private HostPaintDeferral _paintDeferral;
    private DispatcherQueueHandler? _drainPaintWork;
    private bool _paintWorkQueued;
    private bool _surfaceLoaded;
    private bool _paintingScene;

    private readonly struct PaintLifetime : IDisposable
    {
        private readonly FluentSurface _surface;

        internal PaintLifetime(FluentSurface surface)
        {
            _surface = surface;
            surface._paintDeferral.Enter();
        }

        public void Dispose()
        {
            _surface._paintDeferral.Exit();
            _surface.ScheduleDeferredPaintWork();
        }
    }

    private void ScheduleDeferredPaintWork()
    {
        if (_paintDeferral.Busy || !_paintDeferral.HasWork) return;
        if (_paintDeferral.TryConsumeFrame())
        {
            QueueFrame();
            return;
        }
        if (_paintWorkQueued) return;
        // Use a separate dispatcher turn even after the outer lifetime exits:
        // a vendor callback may not yet have submitted its native frame.
        _paintWorkQueued = DispatcherQueue.TryEnqueue(_drainPaintWork ??= DrainDeferredPaintWork);
        if (!_paintWorkQueued)
            Trace.TraceWarning("FluentWinUI could not queue deferred target cleanup during dispatcher shutdown.");
    }

    private void DrainDeferredPaintWork()
    {
        _paintWorkQueued = false;
        if (!_paintDeferral.TryBeginDrain(out var work)) return;
        try
        {
            // Unload already resets the target; perform it once before a
            // possible subsequent load, regardless of how many changes arrived.
            if ((work & HostPaintWork.Unload) != 0)
                UnloadSurfaceCore();
            else if ((work & HostPaintWork.ResetTarget) != 0)
                ResetGpuSelectionCore();

            if ((work & HostPaintWork.Load) != 0 && IsLoaded)
                LoadSurfaceCore();

            if ((work & HostPaintWork.ReleaseHiddenResources) != 0 && !_paintVisible)
                ReleaseHiddenResources();

            if ((work & HostPaintWork.Frame) != 0)
                RequestFrame();
        }
        catch (Exception error) { ReportRenderingFailure(error); }
        finally
        {
            _paintDeferral.EndDrain();
            ScheduleDeferredPaintWork();
        }
    }
}
