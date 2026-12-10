using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.System.Power;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface : Grid, IFluentParent
{
    private readonly RenderScene _scene = new();
    private FluentRenderBackend _renderBackend;

    public FluentSurface()
    {
        _drawQueuedFrame = DrawQueuedFrame;
        Background = new SolidColorBrush(Colors.Transparent);
        IsTabStop = true;
        RegisterPointerHandlers();
        KeyDown += OnFluentKeyDown;
        GotFocus += (_, _) =>
        {
            if (_scene.Focused is null && FocusState == FocusState.Keyboard)
                _scene.MoveFocus(false);
            RequestFrame();
        };
        LostFocus += (_, _) =>
        {
            _scene.ClearFocus();
            RequestFrame();
        };
        Loaded += OnSurfaceLoaded;
        Unloaded += OnSurfaceUnloaded;
        SizeChanged += (_, _) => RequestFrame();
        ActualThemeChanged += (_, _) => RequestFrame();
    }

    internal FluentRenderBackend RenderBackend
    {
        get => _renderBackend;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_renderBackend == value)
                return;

            _renderBackend = value;
            GpuInitializationError = null;
            RequestFrame();
        }
    }

    internal FluentRenderBackend? ActualRenderBackend { get; private set; }
    internal long RenderedFrameCount { get; private set; }
    internal long GpuCacheBytes { get; private set; }
    internal string? GpuRendererName { get; private set; }
    internal string? GpuInitializationError { get; private set; }

    private void OnSurfaceLoaded(object sender, RoutedEventArgs e)
    {
        if (_renderer is null)
        {
            _renderer = new SkiaRenderer();
            PowerManager.EnergySaverStatusChanged += OnEnergySaverChanged;
        }
        ApplyPowerProfile();
        _layoutDirty = true;
        RequestFrame();
    }

    private void OnSurfaceUnloaded(object sender, RoutedEventArgs e)
    {
        if (_renderer is not null)
            PowerManager.EnergySaverStatusChanged -= OnEnergySaverChanged;
        _activePointer = null;
        _scrollGesture = null;
        _scene.CancelPointer();
        _scene.FinishAnimations();
        ListenForAnimationFrames(false);
        DetachTarget();
        _renderer?.Dispose();
        _renderer = null;
    }

    public void Add(RenderNode node)
    {
        _scene.Add(node);
        _layoutDirty = true;
        RequestFrame();
    }
}
