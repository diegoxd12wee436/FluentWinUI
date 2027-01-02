using FluentWinUI.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

public abstract partial class FluentPage : Page, IFluentParent
{
    private readonly FluentSurface _surface = new();

    protected FluentPage()
    {
        Content = _surface;
        Loaded += ComposeOnce;
    }

    protected abstract void Compose();

    /// <summary>Reports failed button actions without a local observer. Cancellations are silent.</summary>
    public event Action<RenderNode, Exception> ActionFailed
    {
        add => _surface.ActionFailed += value;
        remove => _surface.ActionFailed -= value;
    }

    /// <summary>Selects the page theme on its UI thread. System follows the Windows app color mode.</summary>
    public FluentTheme Theme
    {
        get => _surface.Theme;
        set => _surface.Theme = value;
    }

    /// <summary>Optional custom light/dark palette pair for this page. Null restores the built-in colors.</summary>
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

    /// <summary>Shows a modal popup anchored to the focused scene element, or centered if there is no anchor.</summary>
    public void ShowPopup(FluentElement content, bool anchorToFocus = true) => _surface.ShowPopup(content, anchorToFocus);

    /// <summary>Closes the topmost popup on this page.</summary>
    public bool DismissPopup() => _surface.DismissPopup();

    /// <summary>Requests a redraw from the UI thread after changing custom drawing state.</summary>
    public void InvalidateDrawing() => _surface.RequestPaintFrame();

    /// <summary>Forget a changed local asset and redraw on the owning UI thread.</summary>
    public void InvalidateImage(string path) => _surface.InvalidateImage(path);

    /// <summary>Prepare a local image on a mounted page. Pass its display size in DIPs on the UI thread.</summary>
    public Task<bool> PreloadImageAsync(string path, double width, double height,
        ImageFit fit = ImageFit.Cover, CancellationToken cancellationToken = default) =>
        _surface.PreloadImageAsync(path, width, height, fit, cancellationToken);

    /// <summary>Updates a mounted label or plain button with a unique ID on the UI thread.</summary>
    public void UpdateText(string id, string text) => _surface.UpdateText(id, text);

    internal void EnsureInitialKeyboardFocus() => _surface.EnsureInitialKeyboardFocus();

    internal void SetBackground(FluentElement background, BackdropMaterial material) =>
        _surface.SetPageBackground(background, material);

    private void ComposeOnce(object sender, RoutedEventArgs e)
    {
        Loaded -= ComposeOnce;
        _surface.SetComposition(Compose);
    }
}
