using System.Diagnostics;

namespace FluentWinUI.Core;

public enum ActivationStatus { Idle, Running, Succeeded, Canceled, Failed }

/// <summary>State of one mounted command. Call on the owning UI thread.</summary>
public sealed class FluentAction
{
    private readonly Func<CancellationToken, Task> _run;
    private readonly Action<FluentAction>? _changed;
    private CancellationTokenSource? _current;
    private bool _detached;

    internal FluentAction(Func<CancellationToken, Task> run, Action<FluentAction>? changed)
    {
        _run = run;
        _changed = changed;
    }

    public ActivationStatus Status { get; private set; }
    public bool IsRunning => _current != null;
    public Exception? Error { get; private set; }
    public void Cancel() => _current?.Cancel();

    /// <summary>Returns false for duplicate, detached, canceled or failed invocations.
    /// Check Error or observe state changes to handle failures.</summary>
    public Task<bool> InvokeAsync() => InvokeAsync(null, null);

    internal async Task<bool> InvokeAsync(RenderNode? source, RenderScene? scene)
    {
        if (_detached || _current != null) return false;
        using var run = new CancellationTokenSource();
        _current = run;
        Error = null;
        Status = ActivationStatus.Running;
        Notify();
        ActivationStatus outcome;
        Exception? failure = null;
        try
        {
            run.Token.ThrowIfCancellationRequested();
            await _run(run.Token);
            outcome = run.IsCancellationRequested ? ActivationStatus.Canceled : ActivationStatus.Succeeded;
        }
        catch (OperationCanceledException) { outcome = ActivationStatus.Canceled; }
        catch (Exception ex)
        {
            outcome = ActivationStatus.Failed;
            failure = ex;
        }

        // A cancellation callback may have detached and mounted the view again.
        if (_current != run) return false;
        _current = null;
        Error = failure;
        Status = outcome;
        if (failure != null && _changed is null && (source is null || scene?.ReportActionFailure(source, failure) != true))
            Trace.TraceError("Fluent action failed: {0}", failure);
        Notify();
        return outcome == ActivationStatus.Succeeded;
    }

    private void Notify()
    {
        try { _changed?.Invoke(this); }
        catch (Exception error) { Trace.TraceError("Fluent action observer failed: {0}", error); }
    }

    internal void Activate() => _ = InvokeAsync();
    internal FluentAction Copy() => new(_run, _changed);

    internal void SetAttached(bool attached)
    {
        _detached = !attached;
        if (attached || _current is not { } run) return;
        _current = null;
        Status = ActivationStatus.Canceled;
        try { run.Cancel(); }
        catch (AggregateException error) { Trace.TraceError("Fluent cancellation failed: {0}", error); }
    }
}
