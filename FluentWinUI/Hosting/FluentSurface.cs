using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.System.Power;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface : Grid, IFluentParent
{
    private readonly RenderScene _scene = new();
    private FluentRenderBackend _renderBackend;
    private XamlRoot? _observedXamlRoot;
    private double _rasterizationScale;
    private bool _popupFocusDirty;

    public FluentSurface()
    {
        _drawQueuedFrame = DrawQueuedFrame;
        _paintTextBox = PaintTextBox;
        Background = new SolidColorBrush(Colors.Transparent);
        IsTabStop = true;
        TabFocusNavigation = KeyboardNavigationMode.Once;
        RegisterPointerHandlers();
        _scene.PointerCursorChanged += ApplyPointerCursor;
        _scene.TooltipChanged += (_, _) => UpdateTooltipTimer();
        _scene.ControlValueChanged += (node, _, current) =>
        {
            if (node.Control?.Kind == ControlKind.Tab && current == 1)
                InvalidateSceneLayout();
        };
        _scene.PopupChanged += (_, _) =>
        {
            _popupFocusDirty = true;
            InvalidateSceneLayout();
        };
        PreviewKeyDown += OnFocusNavigationKeyDown;
        KeyDown += OnFluentKeyDown;
        GotFocus += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, this) && _scene.Focused is null && FocusState == FocusState.Keyboard)
            {
                ArrangeScene();
                if (_scene.MoveFocus(reverse: IsShiftDown()))
                {
                    FocusSceneTarget();
                    _scene.RequestFocusedTooltip();
                }
            }
            RequestFrame();
        };
        LosingFocus += (_, args) =>
        {
            if (!ReferenceEquals(args.NewFocusedElement, this) && !IsEditorSource(args.NewFocusedElement))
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
            ResetGpuSelection();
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
        ObserveSystemTheme(true);
        ApplyTheme();
        if (_renderer is null)
        {
            _renderer = new SkiaRenderer();
            PowerManager.EnergySaverStatusChanged += OnEnergySaverChanged;
            ObserveMotionPreference(true);
        }
        ApplyPowerProfile();
        ObserveXamlRoot(XamlRoot);
        _layoutDirty = true;
        RequestFrame();
        EnsureInitialKeyboardFocus();
    }

    private void OnSurfaceUnloaded(object sender, RoutedEventArgs e)
    {
        ObserveSystemTheme(false);
        ClearTextBoxes();
        ObserveXamlRoot(null);
        if (_renderer is not null)
        {
            PowerManager.EnergySaverStatusChanged -= OnEnergySaverChanged;
            ObserveMotionPreference(false);
        }
        _activePointer = null;
        _scrollGesture = null;
        _tooltipTimer?.Stop();
        _scene.CancelPointer();
        StopObservingCursorWindow();
        _scene.FinishAnimations();
        ListenForAnimationFrames(false);
        ResetGpuSelection();
        _renderer?.Dispose();
        _renderer = null;
    }

    private void ObserveXamlRoot(XamlRoot? root)
    {
        if (ReferenceEquals(_observedXamlRoot, root))
            return;

        if (_observedXamlRoot is not null)
            _observedXamlRoot.Changed -= OnXamlRootChanged;
        _observedXamlRoot = root;
        _rasterizationScale = root?.RasterizationScale ?? 1;
        if (root is not null)
            root.Changed += OnXamlRootChanged;
        ObserveMotionWindow(root);
    }

    private void OnXamlRootChanged(XamlRoot root, XamlRootChangedEventArgs args)
    {
        UpdatePaintVisibility();
        if (_rasterizationScale == root.RasterizationScale)
            return;
        _rasterizationScale = root.RasterizationScale;
        RequestFrame();
    }

    public void Add(RenderNode node)
    {
        _scene.Add(node);
        _layoutDirty = true;
        RequestFrame();
    }

    internal void ShowPopup(FluentElement content, bool anchorToFocus) =>
        _scene.ShowPopup(content, anchorToFocus ? _scene.Focused : null);

    internal bool DismissPopup() => _scene.DismissPopup();

    internal RenderNode? FocusedElement => _scene.Focused;

    internal void EnsureInitialKeyboardFocus() => DispatcherQueue.TryEnqueue(() =>
    {
        if (XamlRoot is not { } root)
            return;
        var current = FocusManager.GetFocusedElement(root);
        if (current is Frame || current is not UIElement { IsTabStop: true })
            Focus(FocusState.Keyboard);
    });

    internal bool FocusElement(RenderNode node)
    {
        if (XamlRoot is null)
            return false;
        ArrangeScene();
        return SetSceneFocus(node);
    }

    internal bool FocusElement(string id)
    {
        if (XamlRoot is null)
            return false;
        ArrangeScene();
        foreach (var box in _scene.Boxes)
            if (StringComparer.Ordinal.Equals(box.Node.Id, id) && SetSceneFocus(box.Node))
                return true;
        return false;
    }

    private bool SetSceneFocus(RenderNode node)
    {
        if (!_scene.FocusNode(node))
            return false;
        FocusSceneTarget();
        RequestFrame();
        return true;
    }
}
