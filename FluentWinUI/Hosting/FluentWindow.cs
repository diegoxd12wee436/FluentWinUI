using FluentWinUI.Core;
using Microsoft.UI.Xaml;

namespace FluentWinUI.Hosting;

public partial class FluentWindow : Window, IFluentParent
{
    private readonly FluentSurface _surface = new();

    public FluentWindow()
    {
        Content = _surface;
        Activated += OnInitialActivation;
    }

    private void OnInitialActivation(object sender, WindowActivatedEventArgs e)
    {
        if (e.WindowActivationState == WindowActivationState.Deactivated)
            return;
        Activated -= OnInitialActivation;
        _surface.EnsureInitialKeyboardFocus();
    }

    /// <summary>Selects the window theme on its UI thread. System follows the Windows app color mode.</summary>
    public FluentTheme Theme
    {
        get => _surface.Theme;
        set => _surface.Theme = value;
    }

    /// <summary>Optional custom light/dark palette pair for this window. Null restores the built-in colors.</summary>
    public FluentThemeSet? ThemeSet { get => _surface.ThemeSet; set => _surface.ThemeSet = value; }
    /// <summary>Optional fixed palette taking precedence over ThemeSet, except in system high contrast.</summary>
    public FluentPalette? PaletteOverride { get => _surface.PaletteOverride; set => _surface.PaletteOverride = value; }
    public FluentPalette Palette => _surface.Palette;
    public event EventHandler? PaletteChanged
    {
        add => _surface.PaletteChanged += value;
        remove => _surface.PaletteChanged -= value;
    }

    public FluentRenderBackend RenderBackend
    {
        get => _surface.RenderBackend;
        set => _surface.RenderBackend = value;
    }

    public FluentRenderBackend? ActualRenderBackend => _surface.ActualRenderBackend;
    public FluentRenderProfile RenderProfile
    {
        get => _surface.RenderProfile;
        set => _surface.RenderProfile = value;
    }
    public bool IsBatterySaving => _surface.IsBatterySaving;
    public long RenderedFrameCount => _surface.RenderedFrameCount;
    public long GpuCacheBytes => _surface.GpuCacheBytes;
    public string? GpuRendererName => _surface.GpuRendererName;
    public string? GpuSelectionDetail => _surface.GpuSelectionDetail;
    public string? GpuInitializationError => _surface.GpuInitializationError;
    /// <summary>Most recent painting failure, separate from GPU initialization errors.</summary>
    public Exception? LastRenderError => _surface.LastRenderError;

    public void Add(RenderNode node) => _surface.Add(node);

    /// <summary>Mounts a single root, replacing the previous content.</summary>
    public void Mount(FluentElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _surface.Mount(root);
    }

    public void Unmount() => _surface.Mount(null);

    /// <summary>Composes the window content and registers it for .NET Hot Reload in Debug.</summary>
    protected void SetComposition(Action compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        _surface.SetComposition(compose);
    }

    internal void SetBackground(FluentElement background) => _surface.SetPageBackground(background, default);

    /// <summary>Requests a redraw from the UI thread after changing custom drawing state.</summary>
    public void InvalidateDrawing() => _surface.RequestPaintFrame();

    /// <summary>Forget a changed local asset and redraw on the owning UI thread.</summary>
    public void InvalidateImage(string path) => _surface.InvalidateImage(path);

    /// <summary>Prepare a local image on a mounted window. Pass its display size in DIPs on the UI thread.</summary>
    public Task<bool> PreloadImageAsync(string path, double width, double height,
        ImageFit fit = ImageFit.Cover, CancellationToken cancellationToken = default) =>
        _surface.PreloadImageAsync(path, width, height, fit, cancellationToken);

    /// <summary>Updates a mounted label or plain button with a unique ID on the UI thread.</summary>
    public void UpdateText(string id, string text) => _surface.UpdateText(id, text);

    /// <summary>Requests layout and redraw from the UI thread after changing layout input.</summary>
    public void InvalidateSceneLayout() => _surface.InvalidateSceneLayout();

    protected RenderNode? FocusedElement => _surface.FocusedElement;

    /// <summary>Moves focus to the first visible, focusable element with this ID.</summary>
    protected bool FocusElement(string id) => _surface.FocusElement(id);

    /// <summary>Restores focus to an element that is still available.</summary>
    protected bool FocusElement(RenderNode node) => _surface.FocusElement(node);
}
