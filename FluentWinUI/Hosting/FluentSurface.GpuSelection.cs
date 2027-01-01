using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private SwapChainPanel? _selectedGpuTarget;
    private AngleGpuSurface? _selectedGpu;
    private IReadOnlyList<DxgiGpuAdapter>? _gpuCandidates;
    private int _nextGpuCandidate;
    private string? _gpuSelectionFailure;

    internal string? GpuSelectionDetail
    {
        get
        {
            if (_selectedGpu is not { } selected)
                return _gpuSelectionFailure;

            string adapter = $"{selected.Adapter.Name} ({selected.Adapter.LuidHigh:X8}:{selected.Adapter.LuidLow:X8})";
            return _gpuSelectionFailure is null ? adapter : $"{adapter}\nIntento anterior: {_gpuSelectionFailure}";
        }
    }

    private void ResetGpuSelection()
    {
        DetachTarget();
        _gpuCandidates = null;
        _nextGpuCandidate = 0;
        _gpuSelectionFailure = null;
        GpuInitializationError = null;
        _cannotMapBitmap = false;
    }

    private bool DrawSelectedGpuFrame()
    {
        _gpuCandidates ??= DxgiGpuAdapters.Enumerate();
        if (_selectedGpu is null && _nextGpuCandidate >= _gpuCandidates.Count)
        {
            _gpuSelectionFailure ??= "Windows no enumeró un adaptador GPU seleccionable.";
            return false;
        }

        if (_selectedGpuTarget is null)
        {
            DetachTarget();
            var target = new SwapChainPanel { IsHitTestVisible = false };
            _selectedGpuTarget = target;
            target.Loaded += OnSelectedGpuLoaded;
            target.SizeChanged += OnSelectedGpuSizeChanged;
            target.CompositionScaleChanged += OnSelectedGpuScaleChanged;
            Children.Add(target);
        }

        var panel = _selectedGpuTarget;
        if (!panel.IsLoaded || panel.ActualWidth <= 0 || panel.ActualHeight <= 0)
            return true;

        while (_selectedGpu is not null || _nextGpuCandidate < _gpuCandidates.Count)
        {
            var adapter = _selectedGpu?.Adapter ?? _gpuCandidates[_nextGpuCandidate++];
            try
            {
                _selectedGpu ??= new AngleGpuSurface(adapter);
                var canvas = _selectedGpu.BeginFrame(panel, _layoutWidth, _layoutHeight,
                    out float scaleX, out float scaleY);
                try
                {
                    GpuRendererName ??= TryReadGpuRendererName() ?? adapter.Name;
                    // User layout/drawing delegates can throw the same exception
                    // types as a driver. Do not blacklist an adapter for that.
                    try { PaintGpuCanvas(canvas, _selectedGpu.Context, scaleX, scaleY); }
                    catch (Exception error)
                    {
                        ReportRenderingFailure(error);
                        return true; // do not present a partial frame
                    }
#if FLUENT_WINUI_TEST_HOST
                    long submitStart = Stopwatch.GetTimestamp();
#endif
                    _selectedGpu.Present();
#if FLUENT_WINUI_TEST_HOST
                    SubmitTicks += Stopwatch.GetTimestamp() - submitStart;
#endif
                }
                finally
                {
                    _selectedGpu.EndFrame();
                }
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException || IsGpuStartupFailure(e))
            {
                _gpuSelectionFailure = $"{adapter.Name}: {e.GetBaseException().Message}";
                Trace.TraceWarning("FluentWinUI GPU selection: {0}", _gpuSelectionFailure);
                _renderer?.ReleaseRetainedFrame();
                _selectedGpu?.Dispose();
                _selectedGpu = null;
                GpuRendererName = null;
                _activeGpuCacheLimit = 0;
                _scene.SetHardwareCardsEnabled(false);
            }
        }

        DetachSelectedGpuTarget();
        return false;
    }

    private void DetachSelectedGpuTarget()
    {
        _selectedGpu?.Dispose();
        _selectedGpu = null;
        if (_selectedGpuTarget is not { } panel)
            return;

        _ = SwapChainPanelRelease.TryDetach(panel);
        _selectedGpuTarget = null;
        panel.Loaded -= OnSelectedGpuLoaded;
        panel.SizeChanged -= OnSelectedGpuSizeChanged;
        panel.CompositionScaleChanged -= OnSelectedGpuScaleChanged;
        Children.Remove(panel);
    }

    private void OnSelectedGpuLoaded(object sender, RoutedEventArgs args) => RequestFrame();

    private void OnSelectedGpuSizeChanged(object sender, SizeChangedEventArgs args) => RequestFrame();

    private void OnSelectedGpuScaleChanged(SwapChainPanel sender, object args) => RequestFrame();
}
