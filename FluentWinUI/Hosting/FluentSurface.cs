using FluentWinUI.Core;
using FluentWinUI.Skia;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface : Grid, IFluentParent
{
    private readonly MotionClock _motionClock = new();
    private readonly RenderScene _scene;
    internal event Action<RenderNode, Exception> ActionFailed
    {
        add => _scene.ActionFailed += value;
        remove => _scene.ActionFailed -= value;
    }

    internal bool AutoFocusOnLoad { get; init; } = true;
    private FluentRenderBackend _renderBackend;
    private XamlRoot? _observedXamlRoot;
    private double _rasterizationScale;
    private bool _popupFocusDirty;
#if DEBUG
    private Action? _compose;
    private RenderScene? _pendingComposition;
    private (RenderScene Scene, BackdropMaterial Material)? _pendingBackground;
    private List<(RenderNode Content, bool AnchorToFocus)>? _pendingPopups;
    private int _reloadQueued;
#endif

    public FluentSurface()
    {
        _scene = new RenderScene(_motionClock);
        _drawQueuedFrame = DrawQueuedFrame;
        _paintTextBox = PaintTextBox;
        Background = new SolidColorBrush(Colors.Transparent);
        IsTabStop = true;
        TabFocusNavigation = KeyboardNavigationMode.Once;
        RegisterPointerHandlers();
        _scene.PointerCursorChanged += QueuePointerCursorUpdate;
        _scene.LayoutInvalidated += InvalidateSceneLayout;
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
            if (ReferenceEquals(args.OriginalSource, this) && FocusState == FocusState.Keyboard)
                _scene.SetFocusIndicatorVisible(true);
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
            {
                // Deactivation can report no next target and subsequently leave
                // the same native editor focused without another routed GotFocus.
                if (args.NewFocusedElement is null && _scene.Focused?.TextBox != null)
                    DispatcherQueue.TryEnqueue(SyncEditorFocus);
                // Switching to the IDE reports a null destination. Keep logical
                // focus on the active popup or projected control until focus
                // actually transfers to another element in this window.
                if (args.NewFocusedElement != null ||
                    (!_scene.IsPopupOpen && _scene.Focused?.HasProjection != true))
                    _scene.ClearFocus();
            }
            RequestFrame();
        };
        Loaded += OnSurfaceLoaded;
        Unloaded += OnSurfaceUnloaded;
        SizeChanged += (_, _) => RequestFrame();
        ActualThemeChanged += (_, _) => RequestFrame();
    }

    private void SyncEditorFocus()
    {
        if (!_paintVisible || _scene.Focused != null || XamlRoot is not { } root ||
            FocusManager.GetFocusedElement(root) is not TextBox editor || editor.FocusState == FocusState.Unfocused)
            return;

        foreach (var (node, native) in _textBoxes)
        {
            if (!ReferenceEquals(native.Control, editor) || !native.Visible) continue;
            if (_scene.FocusNodeCore(node))
            {
                _scene.SetFocusIndicatorVisible(editor.FocusState != FocusState.Pointer);
                RequestFrame();
            }
            return;
        }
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
        if (_paintDeferral.TryDefer(HostPaintWork.Load))
        {
            ScheduleDeferredPaintWork();
            return;
        }
        LoadSurfaceCore();
    }

    private void LoadSurfaceCore()
    {
        if (_surfaceLoaded) return;
        _surfaceLoaded = true;
        // One fresh attempt after reloading the surface, not once per frame.
        _cannotMapBitmap = false;
#if DEBUG
        FluentHotReload.Applied += QueueRecomposition;
#endif
        ObserveSystemTheme(true);
        _scene.SetActionsAttached(true);
        _pageBackground?.SetActionsAttached(true);
        ApplyTheme();
        if (_renderer is null)
        {
            _renderer = new SkiaRenderer();
            ObserveMotionPreference(true);
        }
        ApplyPowerProfile();
        ObserveXamlRoot(XamlRoot);
        ObservePeer(FrameworkElementAutomationPeer.FromElement(this) as SurfacePeer);
        _layoutDirty = true;
        RequestFrame();
        if (AutoFocusOnLoad) EnsureInitialKeyboardFocus();
    }

    private void OnSurfaceUnloaded(object sender, RoutedEventArgs e)
    {
        if (_paintDeferral.TryDefer(HostPaintWork.Unload))
        {
            _paintVisible = false; // Stop issuing frames while cleanup waits.
            ScheduleDeferredPaintWork();
            return;
        }
        // Detachment can synchronously cancel user actions. Defer changes
        // requested by those callbacks until this teardown finishes as well.
        using var lifetime = new PaintLifetime(this);
        UnloadSurfaceCore();
    }

    private void UnloadSurfaceCore()
    {
        if (!_surfaceLoaded) return;
        _surfaceLoaded = false;
#if DEBUG
        FluentHotReload.Applied -= QueueRecomposition;
#endif
        ObservePeer(null);
        _scene.SetActionsAttached(false);
        _pageBackground?.SetActionsAttached(false);
        _bindingTimer?.Stop();
        ObserveSystemTheme(false);
        ClearTextBoxes();
        ObserveXamlRoot(null);
        if (_renderer is not null)
        {
            ObserveMotionPreference(false);
        }
        _activePointer = null;
        _scrollGesture = null;
        _tooltipTimer?.Stop();
        _scene.CancelPointer();
        ClearPointerCursors();
        _scene.FinishAnimations();
        ListenForAnimationFrames(false);
        if (_renderProfile == FluentRenderProfile.Performance)
            _selectedGpu?.KeepDisplayForReopen(DispatcherQueue);
        ResetGpuSelectionCore();
        if (_imageTrim != null)
        {
            _imageTrim.Stop();
            _imageTrim.Tick -= TrimIdleImages;
            _imageTrim = null;
        }
        _renderer?.Dispose();
        _renderer = null;
        LastRenderError = null;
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
#if DEBUG
        if (_pendingComposition is { } pending)
        {
            pending.Add(node);
            return;
        }
#endif
        _scene.Add(node);
        _layoutDirty = true;
        RequestFrame();
    }

    internal void Mount(FluentElement? root) =>
        MountSnapshot(root is null ? null : FluentHost.CaptureRoot(root));

    internal void MountSnapshot(RenderNode? root)
    {
#if DEBUG
        if (_pendingComposition is { } pending)
        {
            if (root == null) pending.Unmount();
            else pending.MountSnapshot(root);
            return;
        }
#endif
        if (root == null) _scene.Unmount();
        else _scene.MountSnapshot(root);
        InvalidateSceneLayout();
    }

    internal void SetComposition(Action compose)
    {
        compose();
#if DEBUG
        _compose = compose;
#endif
    }

    internal void ClearComposition()
    {
#if DEBUG
        _compose = null;
#endif
    }

#if DEBUG
    private void QueueRecomposition()
    {
        if (Interlocked.Exchange(ref _reloadQueued, 1) == 0 && !DispatcherQueue.TryEnqueue(Recompose))
            Volatile.Write(ref _reloadQueued, 0);
    }

    private void Recompose()
    {
        Volatile.Write(ref _reloadQueued, 0);
        if (_renderer is null || _compose is null)
            return;

        var composition = new RenderScene(_motionClock);
        _pendingComposition = composition;
        try
        {
            _compose();
            _scene.ReplaceComposition(composition);
            if (_pendingBackground is { } background)
                SetBackgroundScene(background.Scene, background.Material);
            var popups = _pendingPopups;
            _pendingComposition = null;
            _pendingPopups = null;
            if (popups is not null)
                foreach (var popup in popups)
                    _scene.ShowPopupSnapshot(popup.Content, popup.AnchorToFocus ? _scene.Focused : null);
        }
        catch (Exception error)
        {
            System.Diagnostics.Debug.WriteLine(error);
            return;
        }
        finally
        {
            _pendingComposition = null;
            _pendingBackground = null;
            _pendingPopups = null;
        }

        _popupFocusDirty = XamlRoot is { } root &&
            FocusManager.GetFocusedElement(root) is { } focused &&
            (ReferenceEquals(focused, this) || IsEditorSource(focused));
        if (_activePointer is not null)
        {
            _activePointer = null;
            _scrollGesture = null;
            ReleasePointerCaptures();
        }
        InvalidateSceneLayout();
    }
#endif

    internal void ShowPopup(FluentElement content, bool anchorToFocus)
    {
        ArgumentNullException.ThrowIfNull(content);
#if DEBUG
        if (_pendingComposition is not null)
        {
            var snapshot = content.CreateNode();
            // Pending popup validation belongs to the composition transaction.
            // A malformed popup must fail before ReplaceComposition clears the
            // previous root, focus and popup, not during the later commit loop.
            RenderScene.ValidateRoot(snapshot);
            (_pendingPopups ??= []).Add((snapshot, anchorToFocus));
            return;
        }
#endif
        _scene.ShowPopup(content, anchorToFocus ? _scene.Focused : null);
    }

    internal bool DismissPopup()
    {
#if DEBUG
        if (_pendingComposition is not null)
        {
            if (_pendingPopups is not { Count: > 0 } popups) return false;
            popups.RemoveAt(popups.Count - 1);
            return true;
        }
#endif
        return _scene.DismissPopup();
    }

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
