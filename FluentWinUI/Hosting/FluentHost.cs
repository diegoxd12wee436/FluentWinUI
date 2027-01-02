using FluentWinUI.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

/// <summary>A single Fluent scene in a normal WinUI visual tree. Its content is owned by the host.</summary>
public sealed partial class FluentHost : UserControl
{
    private readonly FluentSurface _surface = new() { AutoFocusOnLoad = false };
    private long _generation;

    public FluentHost()
    {
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _surface;
    }

    internal static void VerifyThread(DispatcherQueue? dispatcher)
    {
        if (dispatcher?.HasThreadAccess != true)
            throw new InvalidOperationException("Fluent UI must be accessed on the destination's UI thread.");
    }

    internal FluentSurface Surface
    {
        get
        {
            VerifyThread(DispatcherQueue);
            if (!ReferenceEquals(Content, _surface))
                throw new InvalidOperationException("FluentHost owns its Content. Use Mount, Unmount, or Apply instead.");
            return _surface;
        }
    }

    /// <summary>Appends a snapshot and returns a weak reference to this mounted root.</summary>
    internal AppliedElement Append(FluentElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        _ = Surface; // Verify UI thread and host ownership before capture.
        return Append(CaptureRoot(element));
    }

    // Capture and validate exactly once before any native content assignment.
    // RenderScene also validates at mutation boundaries for direct Core clients.
    internal static RenderNode CaptureRoot(FluentElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var node = element.CreateNode();
        RenderScene.ValidateRoot(node);
        return node;
    }

    internal AppliedElement Append(RenderNode node)
    {
        var surface = Surface;
        surface.Add(node);
        surface.ClearComposition();
        return new AppliedElement(this, node, _generation);
    }

    /// <summary>Replaces the roots of this host, reconciling matching IDs.</summary>
    public void Mount(FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _ = Surface;
        MountSnapshot(CaptureRoot(root));
    }

    internal void MountSnapshot(RenderNode root)
    {
        var surface = Surface;
        surface.MountSnapshot(root);
        surface.ClearComposition();
        _generation++;
    }

    /// <summary>Removes this host's Fluent content without touching other native controls.</summary>
    public void Unmount()
    {
        var surface = Surface;
        surface.Mount(null);
        surface.ClearComposition();
        _generation++;
    }

    /// <summary>Mounts the returned root and registers this builder for Debug Hot Reload.
    /// A subsequent explicit Apply, Mount or Unmount ends that registration.</summary>
    public void Compose(Func<FluentElement> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var surface = Surface;
        surface.SetComposition(() => surface.Mount(build() ??
            throw new InvalidOperationException("Compose must return a FluentElement.")));
        _generation++;
    }

    public FluentTheme Theme { get => Surface.Theme; set => Surface.Theme = value; }
    /// <summary>Optional palette for this host. The Windows high contrast palette takes precedence.</summary>
    /// <summary>Optional custom light/dark palette pair for this host. Null restores the built-in colors.</summary>
    public FluentThemeSet? ThemeSet { get => Surface.ThemeSet; set => Surface.ThemeSet = value; }
    public FluentPalette? PaletteOverride { get => Surface.PaletteOverride; set => Surface.PaletteOverride = value; }
    public FluentPalette Palette => Surface.Palette;
    public event EventHandler? PaletteChanged { add => Surface.PaletteChanged += value; remove => Surface.PaletteChanged -= value; }
    public FluentRenderBackend RenderBackend { get => Surface.RenderBackend; set => Surface.RenderBackend = value; }
    public FluentRenderBackend? ActualRenderBackend => Surface.ActualRenderBackend;
    public FluentRenderProfile RenderProfile { get => Surface.RenderProfile; set => Surface.RenderProfile = value; }
    public bool IsBatterySaving => Surface.IsBatterySaving;
    public long RenderedFrameCount => Surface.RenderedFrameCount;
    public long GpuCacheBytes => Surface.GpuCacheBytes;
    public string? GpuRendererName => Surface.GpuRendererName;
    public string? GpuSelectionDetail => Surface.GpuSelectionDetail;
    public string? GpuInitializationError => Surface.GpuInitializationError;
    public Exception? LastRenderError => Surface.LastRenderError;

    public event Action<RenderNode, Exception>? ActionFailed { add => Surface.ActionFailed += value; remove => Surface.ActionFailed -= value; }

    public void UpdateText(string id, string text) => Surface.UpdateText(id, text);
    public void InvalidateDrawing() => Surface.RequestPaintFrame();
    public void InvalidateSceneLayout() => Surface.InvalidateSceneLayout();
    public void InvalidateImage(string path) => Surface.InvalidateImage(path);
    public Task<bool> PreloadImageAsync(string path, double width, double height,
        ImageFit fit = ImageFit.Cover, CancellationToken cancellationToken = default) =>
        Surface.PreloadImageAsync(path, width, height, fit, cancellationToken);

    public void ShowPopup(FluentElement content, bool anchorToFocus = true) => Surface.ShowPopup(content, anchorToFocus);
    public bool DismissPopup() => Surface.DismissPopup();
    public bool FocusElement(string id) => Surface.FocusElement(id);

    internal bool FocusApplied(RenderNode node, long generation)
    {
        VerifyThread(DispatcherQueue);
        return _generation == generation && IsLoaded && _surface.IsLoaded &&
            ReferenceEquals(Content, _surface) && _surface.FocusElement(node);
    }
}

/// <summary>An optional handle to one appended snapshot, not a live builder or XAML control.
/// Does not keep the host or its action callbacks alive. A replacement composition invalidates it.</summary>
public readonly struct AppliedElement
{
    private readonly WeakReference<FluentHost>? _host;
    private readonly WeakReference<RenderNode>? _node;
    private readonly long _generation;

    internal AppliedElement(FluentHost host, RenderNode node, long generation)
    {
        _host = new(host);
        _node = new(node);
        _generation = generation;
        Id = node.Id;
    }

    /// <summary>The ID assigned to the snapshot, including its automatic ID if applicable.</summary>
    public string? Id { get; }
    public FluentHost? Host => _host?.TryGetTarget(out var host) == true ? host : null;

    /// <summary>Focuses the exact snapshot if still current, visible, and keyboard-focusable.
    /// Must be called on the destination UI thread. Returns false for a default or stale handle.</summary>
    public bool TryFocus() => Host is { } host && _node?.TryGetTarget(out var node) == true &&
        host.FocusApplied(node, _generation);
}
