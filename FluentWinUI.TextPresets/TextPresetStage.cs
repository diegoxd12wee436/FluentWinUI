using System.Globalization;
using FluentWinUI.Core;
using FluentWinUI.Skia;
namespace FluentWinUI.TextPresets;

/// <summary>UI-thread scope. One stage and clock for all animated labels in a view. Dispose with the view.</summary>
public sealed class TextPresetStage(Action? invalidate = null, Action? onDispose = null) : IDisposable
{
    // A mounted element owns its drawing callback. Old anonymous builders must not pin pictures forever.
    readonly List<WeakReference<AnimatedRun>> entries = [];
    Action? redraw = invalidate, release = onDispose;
    readonly Dictionary<string, AnimatedRun> named = new(StringComparer.Ordinal);
    internal readonly SkiaRenderer Renderer = new();
    bool disposed, active, reduced;
    long demandRevision;
    public bool IsActive => active;
    public event Action<bool>? FrameDemand;
    public bool ReducedMotion
    {
        get => reduced;
        set { Check(); if (value == reduced) return; reduced = value; if (value) FinishAll(); }
    }
    /// <summary>For NumberCountUp label must be an invariant Int64. Prefer Count when the range is known.</summary>
    public FluentElement Text(string label, TextMotion motion, int durationMs = 700, string? id = null, TextLook? look = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (motion == TextMotion.NumberCountUp)
        {
            if (!long.TryParse(label, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long to))
                throw new ArgumentException("Use Count(from, to) for a numeric label.", nameof(label));
            return Add(label, motion, durationMs, id, look, null, 0, to);
        }
        return Add(label, motion, durationMs, id, look, null, 0, 0);
    }
    public FluentElement Count(long from, long to, int durationMs = 700, string? id = null, TextLook? look = null) =>
        Add(to.ToString(CultureInfo.InvariantCulture), TextMotion.NumberCountUp, durationMs, id, look, null, from, to);
    public FluentElement Replace(string before, string after, TextMotion motion = TextMotion.StrikeReplace,
        int durationMs = 700, string? id = null, TextLook? look = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        if (motion is not (TextMotion.RotatingWord or TextMotion.StrikeReplace))
            throw new ArgumentOutOfRangeException(nameof(motion), "Use RotatingWord or StrikeReplace.");
        return Add(after, motion, durationMs, id, look, before, 0, 0);
    }
    FluentElement Add(string label, TextMotion motion, int ms, string? id, TextLook? look, string? before, long from, long to)
    {
        Check(); ArgumentNullException.ThrowIfNull(label);
        if (!Enum.IsDefined(motion)) throw new ArgumentOutOfRangeException(nameof(motion));
        if (ms is < 0 or > 60000) throw new ArgumentOutOfRangeException(nameof(ms), "Use 0–60000 milliseconds.");
        if (id is not null) ArgumentException.ThrowIfNullOrWhiteSpace(id);
        look ??= new();
        // Validate the replacement before retiring an existing binding.
        var element = look.Label(label, true, id).AutomationName(label);
        if(label.Length>4096 || before?.Length>4096)
        {
            // A paragraph is not an animation header. Leave it entirely to native layout/painting.
            if(id is not null && named.Remove(id,out var retired)){Untrack(retired);retired.Dispose();Demand();}
            return look.Label(label,id:id).AutomationName(label);
        }
        var run = new AnimatedRun(this, label, motion, ms, look, before, from, to);
        if (ReducedMotion || ms == 0 || (label.Length == 0 && string.IsNullOrEmpty(before))) run.Finish();
        if (id is not null)
        {
            if (named.TryGetValue(id, out var old)) { Untrack(old); old.Dispose(); }
            named[id] = run;
        }
        entries.Add(new(run)); element.Draw(run.Draw); Demand(); return element;
    }
    public bool Replay(string id)
    {
        Check(); if (!named.TryGetValue(id, out var run)) return false;
        run.Replay(reduced); Demand(); redraw?.Invoke(); return true;
    }
    /// <summary>Snap a named effect to its final accessible label; no reset to the initial state.</summary>
    public bool Finish(string id)
    {
        Check(); if (!named.TryGetValue(id, out var run)) return false;
        run.Finish(); Demand(); redraw?.Invoke(); return true;
    }
    public void FinishAll()
    {
        Check(); foreach (var weak in entries) if(weak.TryGetTarget(out var run)) run.Finish(); Demand(); redraw?.Invoke();
    }
    /// <summary>Call when removing a named label for good.</summary>
    public bool Remove(string id)
    {
        Check(); if (!named.Remove(id, out var run)) return false;
        Untrack(run); run.Dispose(); Demand(); redraw?.Invoke(); return true;
    }
    /// <summary>Unmount the elements first; also releases unnamed labels when navigating away.</summary>
    public void Clear()
    {
        Check(); foreach (var weak in entries) if(weak.TryGetTarget(out var run)) run.Dispose(); entries.Clear(); named.Clear(); Demand();
    }
    public void Advance(TimeSpan delta)
    {
        Check(); if (delta.Ticks < 0) throw new ArgumentOutOfRangeException(nameof(delta));
        if (!active || delta.Ticks == 0) return;
        double ms=delta.TotalMilliseconds;
        bool now=false,collected=false;
        // Update the playheads and clock demand together. Advance itself never calls application code.
        foreach(var weak in entries)
        {
            if(weak.TryGetTarget(out var run))now |= run.Advance(ms);
            else collected=true;
        }
        if(collected)entries.RemoveAll(static weak=>!weak.TryGetTarget(out _));
        PublishDemand(now);redraw?.Invoke();
    }
    void Untrack(AnimatedRun target)
    {
        for(int i=entries.Count-1;i>=0;i--) if(!entries[i].TryGetTarget(out var run)||ReferenceEquals(run,target)) entries.RemoveAt(i);
    }
    void Demand()
    {
        bool now = false;
        for(int i=entries.Count-1;i>=0;i--){
            if(!entries[i].TryGetTarget(out var run)) entries.RemoveAt(i);
            else if(!run.Done)now=true;
        }
        PublishDemand(now);
    }
    void PublishDemand(bool now)
    {
        if(active==now)return;
        active=now;var ticket=++demandRevision;
        foreach(var notify in Delegate.EnumerateInvocationList(FrameDemand))
        {
            if(ticket!=demandRevision)break;
            notify(now);
        }
    }
    void Check() => ObjectDisposedException.ThrowIf(disposed, this);
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var weak in entries) if(weak.TryGetTarget(out var run)) run.Dispose();
        entries.Clear(); named.Clear(); Renderer.Dispose();
        try { PublishDemand(false); } finally { FrameDemand = null; redraw = null; var detach = release; release = null; detach?.Invoke(); }
    }
}

