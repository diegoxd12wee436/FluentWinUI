using FluentWinUI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

[assembly: WinRT.GeneratedWinRTExposedExternalType(typeof(List<AutomationPeer>))]

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private SurfacePeer? _observedPeer;

#if FLUENT_WINUI_TEST_HOST
    // Diagnostic only: warm the actual visible automation cache, without
    // calling GetChildren, so recompose/scroll lifetime can be measured.
    internal int ProbeCacheVisibleAutomationPeer(RenderNode node)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(this) as SurfacePeer;
        return peer?.ProbeCacheVisible(node) ?? -1;
    }

    internal int ProbePruneAutomationPeers()
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(this) as SurfacePeer;
        if (peer is null) return -1;
        _ = peer.GetChildren();
        return peer.ProbeCacheCount;
    }
#endif

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        var peer = new SurfacePeer(this);
        if (IsLoaded) ObservePeer(peer);
        return peer;
    }

    private void ObservePeer(SurfacePeer? peer)
    {
        if (ReferenceEquals(peer, _observedPeer)) return;
        if (_observedPeer is { } old)
        {
            _scene.FocusChanged -= old.QueueFocusChanged;
            _scene.NodeNameChanged -= old.QueueNameChanged;
            _scene.ControlValueChanged -= old.OnControlValueChanged;
            _scene.EnabledStateChanged -= old.OnEnabledStateChanged;
            _scene.PopupChanged -= old.OnPopupChanged;
            old.Reset();
        }
        _observedPeer = peer;
        if (peer == null) return;
        _scene.FocusChanged += peer.QueueFocusChanged;
        _scene.NodeNameChanged += peer.QueueNameChanged;
        _scene.ControlValueChanged += peer.OnControlValueChanged;
        _scene.EnabledStateChanged += peer.OnEnabledStateChanged;
        _scene.PopupChanged += peer.OnPopupChanged;
        peer.QueueFocusChanged();
    }

    private void OnFocusNavigationKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape && _scene.IsPopupOpen)
        {
            if (_scene.SetFocusIndicatorVisible(true)) RequestPaintFrame();
            if (!args.KeyStatus.WasKeyDown)
            {
                _scene.DismissPopup();
                ArrangeScene();
            }
            args.Handled = true;
            return;
        }

        if (args.Key == VirtualKey.Escape && _scene.DismissTooltip())
        {
            args.Handled = true;
            return;
        }

        if (args.Key != VirtualKey.Tab)
        {
            if (IsEditorSource(args.OriginalSource) && ToFluentKey(args.Key) is { } editorKey)
            {
                ArrangeScene();
                TryHandleCustomKey(args, editorKey);
            }
            return;
        }

        if (NavigateTab(IsShiftDown()))
            args.Handled = true;
    }

    internal bool NavigateTab(bool reverse)
    {
        ArrangeScene();
        var previousVisual = _scene.VisibleFocus;
        if (!_scene.MoveFocus(reverse))
        {
            if (previousVisual != _scene.VisibleFocus) RequestPaintFrame();
            return false;
        }
        FocusSceneTarget();
        _scene.RequestFocusedTooltip();
        RequestPaintFrame();
        return true;
    }

    private void OnFluentKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (IsEditorSource(args.OriginalSource))
            return;

        ArrangeScene();
        var key = ToFluentKey(args.Key);
        if ((key.HasValue || args.Key is VirtualKey.PageUp or VirtualKey.PageDown or VirtualKey.Home or VirtualKey.End) &&
            _scene.SetFocusIndicatorVisible(true)) RequestPaintFrame();
        if (key is { } custom && TryHandleCustomKey(args, custom))
            return;
        if ((args.Key is VirtualKey.PageUp or VirtualKey.PageDown) &&
            _scene.ScrollFocusedPage(args.Key == VirtualKey.PageDown))
        {
            _layoutDirty = true;
            FocusSceneTarget();
            args.Handled = true;
            RequestFrame();
            return;
        }
        if (_scene.Focused is { } node)
        {
            if (key is FluentKey.Space or FluentKey.Enter)
                args.Handled = _scene.ActivateFocused(key.Value, args.KeyStatus.WasKeyDown);
            else if ((args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End) &&
                _scene.MoveDropdownFocus(args.Key is VirtualKey.Up or VirtualKey.Home, args.Key is VirtualKey.Home or VirtualKey.End))
            {
                _layoutDirty = true;
                args.Handled = true;
            }
            else if ((args.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Home or VirtualKey.End) &&
                _scene.MoveTabFocus(args.Key is VirtualKey.Left or VirtualKey.Home, args.Key is VirtualKey.Home or VirtualKey.End))
            {
                _scene.RequestFocusedTooltip();
                args.Handled = true;
            }
            else if ((args.Key is VirtualKey.Left or VirtualKey.Up or VirtualKey.Right or VirtualKey.Down) &&
                _scene.MoveRadioFocus(args.Key is VirtualKey.Left or VirtualKey.Up))
            {
                _scene.RequestFocusedTooltip();
                args.Handled = true;
            }
            else if (node.Control is { Kind: ControlKind.Slider } slider &&
                args.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End)
            {
                double value = args.Key switch
                {
                    VirtualKey.Home => slider.Minimum,
                    VirtualKey.End => slider.Maximum,
                    VirtualKey.Right or VirtualKey.Up => slider.Value + slider.Step,
                    _ => slider.Value - slider.Step
                };
                _scene.SetControlValue(node, value);
                args.Handled = true;
            }
            else if ((args.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Home or VirtualKey.End) &&
                _scene.TryGetScrollViewport(node, out var viewport) && viewport.Axis == ScrollAxis.Horizontal &&
                _scene.ScrollTo(node, args.Key switch
                {
                    VirtualKey.Home => 0,
                    VirtualKey.End => viewport.MaximumOffset,
                    VirtualKey.Left => viewport.Offset - 32,
                    _ => viewport.Offset + 32
                }))
            {
                _layoutDirty = true;
                args.Handled = true;
            }
            else if (key is { } direction && _scene.MoveFocus(direction))
            {
                FocusSceneTarget();
                _scene.RequestFocusedTooltip();
                args.Handled = true;
                RequestPaintFrame();
                return;
            }
        }

        if (args.Handled)
            RequestFrame();
    }

    private bool TryHandleCustomKey(KeyRoutedEventArgs args, FluentKey key)
    {
        if (!_scene.HandleKey(key, args.KeyStatus.WasKeyDown))
            return false;
        args.Handled = true;
        RequestFrame();
        return true;
    }

    private static bool IsShiftDown() => (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift) &
        CoreVirtualKeyStates.Down) != 0;

    private static FluentKey? ToFluentKey(VirtualKey key) => key switch
    {
        VirtualKey.Enter => FluentKey.Enter,
        VirtualKey.Space => FluentKey.Space,
        VirtualKey.Escape => FluentKey.Escape,
        VirtualKey.Left => FluentKey.Left,
        VirtualKey.Right => FluentKey.Right,
        VirtualKey.Up => FluentKey.Up,
        VirtualKey.Down => FluentKey.Down,
        VirtualKey.Home => FluentKey.Home,
        VirtualKey.End => FluentKey.End,
        VirtualKey.PageUp => FluentKey.PageUp,
        VirtualKey.PageDown => FluentKey.PageDown,
        _ => null
    };

    private static bool IsNamedContent(RenderNode node) => node.AutomationName is not null &&
        !node.IsActionable && node.Control is null && node.TextBox is null && !node.IsScrollContainer &&
        !node.IsRadioGroup && !node.IsTabGroup && node.TabPanelOwner is null && node.DropdownOwner is null;

    private UiRect VisibleAutomationBounds(in LayoutBox box)
    {
        var viewport = new UiRect(0, 0, (float)ActualWidth, (float)ActualHeight);
        if (box.Node.HasProjection)
            return box.Node.IsPlaneVisible ? box.ProjectedBounds.Intersect(viewport) : default;
        return box.Bounds.Intersect(box.ClipBounds ?? viewport).Intersect(viewport);
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class SurfacePeer(FluentSurface surface) : FrameworkElementAutomationPeer(surface)
    {
        private readonly Dictionary<RenderNode, ElementPeer> _peers = [];
        private ElementPeer? _announcedFocus;
        private bool _focusChangeQueued;

#if FLUENT_WINUI_TEST_HOST
        internal int ProbeCacheCount => _peers.Count;
        internal int ProbeCacheVisible(RenderNode node)
        {
            if (!IsExposed(node)) return -1;
            _ = PeerFor(node);
            return _peers.Count;
        }
#endif

        private ElementPeer? FocusedScenePeer =>
            surface.XamlRoot is { } root && ReferenceEquals(FocusManager.GetFocusedElement(root), surface) &&
            surface._scene.Focused is { } node && IsExposed(node) ? PeerFor(node) : null;

        protected override object GetFocusedElementCore() => FocusedScenePeer ?? base.GetFocusedElementCore();

        public void QueueFocusChanged()
        {
            // WinUI raises focus events for its own editors. Forget the last scene
            // target so that returning to it can produce a fresh announcement.
            if (surface._scene.Focused?.TextBox != null)
            {
                _announcedFocus = null;
                return;
            }
            if (!_focusChangeQueued)
                _focusChangeQueued = surface.DispatcherQueue.TryEnqueue(NotifyFocusChanged);
        }

        private void NotifyFocusChanged()
        {
            _focusChangeQueued = false;
            if (surface._observedPeer != this) return;
            var focused = FocusedScenePeer;
            if (focused == _announcedFocus)
                return;
            _announcedFocus = focused;
            if (ListenerExists(AutomationEvents.AutomationFocusChanged))
                focused?.RaiseAutomationEvent(AutomationEvents.AutomationFocusChanged);
        }

        public void Reset()
        {
            _peers.Clear();
            _announcedFocus = null;
        }

        public void QueueNameChanged(RenderNode node, string before, string after)
        {
            // Do not notify automation from inside a provisional layout.
            if (!_peers.TryGetValue(node, out var peer)) return;
            surface.DispatcherQueue.TryEnqueue(() =>
            {
                if (surface._observedPeer != this || !IsExposed(node)) return;
                peer.RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, before, after);
            });
        }

        public void OnPopupChanged(object? sender, EventArgs args)
        {
            foreach (var peer in _peers.Values.ToArray())
                peer.NotifyDropdownState();
        }

        public void OnEnabledStateChanged(object? sender, EventArgs args)
        {
            foreach (var peer in _peers.Values.ToArray())
                peer.NotifyEnabledState();
        }

        public void OnControlValueChanged(RenderNode node, double previous, double current)
        {
            if (!_peers.TryGetValue(node, out var peer))
                return;

            if (node.Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox)
                peer.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty,
                    ToToggleState(previous), ToToggleState(current));
            else if (node.Control?.Kind is ControlKind.Radio or ControlKind.Tab)
            {
                peer.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, previous == 1, current == 1);
                if (current == 1)
                    peer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
            }
            else if (node.Control is { Kind: ControlKind.Dropdown } dropdown)
                peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty,
                    dropdown.GetDropdownLabel((int)previous) ?? "", dropdown.GetDropdownLabel((int)current) ?? "");
            else if (node.Control?.Kind == ControlKind.Slider || node.Control?.IsProgressIndicator == true)
                peer.RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, previous, current);
        }

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            // IsExposed only reads the scene. Dictionary.Remove permits enumeration.
            foreach (var node in _peers.Keys)
                if (!IsExposed(node))
                    _peers.Remove(node);
            return GetScenePeers();
        }

        public IList<AutomationPeer> GetScenePeers(RenderNode? panel = null)
        {
            var children = new List<AutomationPeer>();
            var boxes = surface._scene.Boxes;
            int first = 0;
            int end = boxes.Length;
            if (panel is not null)
            {
                while (first < end && boxes[first].Node != panel)
                    first++;
                if (first == end)
                    return children;
                end = boxes[first++].LastDescendantIndex + 1;
            }

            for (int i = first; i < end; i++)
            {
                ref readonly var box = ref boxes[i];
                if (!box.Node.IsPlaneVisible) continue;
                if (box.Node.TabPanelOwner is not null)
                {
                    i = box.LastDescendantIndex;
                    continue;
                }
                if (box.Node.TextBox != null && surface._textBoxes.TryGetValue(box.Node, out var editor))
                {
                    if (editor.Visible && editor.Peer is { } nativePeer)
                        children.Add(nativePeer);
                    continue;
                }
                if (box.Node.ChoiceGroup is not null || box.Node.DropdownOwner is not null)
                    continue;
                if (!surface._scene.IsButtonVisible(box) && !surface._scene.TryGetRadioGroupBox(box.Node, out _) &&
                    !surface._scene.TryGetDropdownBox(box.Node, out _) && !surface._scene.TryGetTabBox(box.Node, out _) &&
                    !surface._scene.TryGetProgressBox(box.Node, out _) && !IsVisibleNamedContent(box.Node) &&
                    !(box.Node.IsScrollContainer && surface._scene.TryGetVisibleBox(box.Node, out _) && surface._scene.TryGetScrollViewport(box.Node, out var viewport) && viewport.MaximumOffset > 0))
                    continue;
                children.Add(PeerFor(box.Node));
            }
            return children;
        }

        public ElementPeer PeerFor(RenderNode node)
        {
            if (!_peers.TryGetValue(node, out var peer))
                _peers.Add(node, peer = new ElementPeer(surface, this, node));
            return peer;
        }

        private bool IsExposed(RenderNode node) => surface._scene.TryGetButtonBox(node, out _) ||
            surface._scene.TryGetRadioGroupBox(node, out _) ||
            surface._scene.TryGetDropdownBox(node, out _) ||
            surface._scene.TryGetTabBox(node, out _) ||
            surface._scene.TryGetProgressBox(node, out _) || IsVisibleNamedContent(node) ||
            (node.IsScrollContainer && surface._scene.TryGetVisibleBox(node, out _) && surface._scene.TryGetScrollViewport(node, out var viewport) && viewport.MaximumOffset > 0);

        private bool IsVisibleNamedContent(RenderNode node) => IsNamedContent(node) && surface._scene.TryGetVisibleBox(node, out _);
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class ElementPeer(FluentSurface surface, SurfacePeer parent, RenderNode node) : AutomationPeer,
        IInvokeProvider, IToggleProvider, IRangeValueProvider, ISelectionProvider, ISelectionItemProvider,
        IExpandCollapseProvider, IValueProvider
    {
        private ElementControl? Control => node.Control;
        private bool _dropdownWasOpen = surface._scene.IsDropdownOpen(node);
        private bool _wasEnabled = surface._scene.IsEnabled(node);

        protected override string GetNameCore() => node.AutomationName ?? node.TabPanelOwner?.Text ??
            (string.IsNullOrWhiteSpace(node.Text) ? node.Id : node.Text);
        protected override string GetHelpTextCore() => node.TooltipText ?? "";
        protected override string GetItemStatusCore() => node.BadgeText ?? "";
        protected override string GetAutomationIdCore() => node.Id;
        protected override AutomationControlType GetAutomationControlTypeCore() => Control?.Kind switch
        {
            ControlKind.Checkbox => AutomationControlType.CheckBox,
            ControlKind.Toggle => AutomationControlType.Button,
            ControlKind.Radio => AutomationControlType.RadioButton,
            ControlKind.Tab => AutomationControlType.TabItem,
            ControlKind.Slider => AutomationControlType.Slider,
            ControlKind.ProgressBar or ControlKind.ProgressRing => AutomationControlType.ProgressBar,
            ControlKind.Dropdown => AutomationControlType.ComboBox,
            _ when node.DropdownOwner is not null => AutomationControlType.ListItem,
            _ when node.IsRadioGroup => AutomationControlType.Group,
            _ when node.IsTabGroup => AutomationControlType.Tab,
            _ when node.TabPanelOwner is not null => AutomationControlType.Pane,
            _ when IsNamedContent(node) => node.IsSemanticText || node.IsVirtualTextRow || !string.IsNullOrWhiteSpace(node.Text)
                ? AutomationControlType.Text : AutomationControlType.Image,
            _ => node.IsScrollContainer ? AutomationControlType.Pane : AutomationControlType.Button
        };
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        protected override bool IsKeyboardFocusableCore() => !node.IsRadioGroup && !node.IsTabGroup &&
            node.TabPanelOwner is null && !IsNamedContent(node) && Control?.IsProgressIndicator != true && IsEnabledCore();
        protected override bool HasKeyboardFocusCore() => surface._scene.Focused == node;
        protected override bool IsEnabledCore() => surface._scene.IsEnabled(node) && !IsOffscreenCore();
        protected override bool IsOffscreenCore() => !TryGetAccessibleBounds(out _);

        public void NotifyEnabledState()
        {
            bool enabled = surface._scene.IsEnabled(node);
            if (enabled == _wasEnabled)
                return;
            bool previous = _wasEnabled;
            _wasEnabled = enabled;
            RaisePropertyChangedEvent(AutomationElementIdentifiers.IsEnabledProperty, previous, enabled);
        }
        protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface switch
        {
            PatternInterface.Invoke when Control is null && !node.IsScrollContainer &&
                !node.IsRadioGroup && !node.IsTabGroup && node.TabPanelOwner is null && !IsNamedContent(node) => this,
            PatternInterface.Toggle when Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox => this,
            PatternInterface.RangeValue when Control?.Kind == ControlKind.Slider => this,
            PatternInterface.RangeValue when Control is { IsProgressIndicator: true, ProgressValue: not null } => this,
            PatternInterface.ExpandCollapse or PatternInterface.Value when Control?.Kind == ControlKind.Dropdown => this,
            PatternInterface.Selection when node.IsRadioGroup || node.IsTabGroup => this,
            PatternInterface.SelectionItem when Control?.Kind is ControlKind.Radio or ControlKind.Tab => this,
            _ => null
        };

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            if (node.TabPanel is { } panel)
                return surface._scene.TryGetTabBox(panel, out _) ? [parent.PeerFor(panel)] : [];
            if (node.TabPanelOwner is not null)
                return parent.GetScenePeers(node);
            if (!node.IsRadioGroup && !node.IsTabGroup && Control?.Kind != ControlKind.Dropdown)
                return base.GetChildrenCore();

            var options = new List<AutomationPeer>();
            foreach (var box in surface._scene.Boxes)
                if ((box.Node.ChoiceGroup == node || box.Node.DropdownOwner == node) && surface._scene.IsButtonVisible(box))
                    options.Add(parent.PeerFor(box.Node));
            return options;
        }

        protected override Rect GetBoundingRectangleCore()
        {
            if (!TryGetAccessibleBounds(out var bounds))
                return Rect.Empty;
            var root = parent.GetBoundingRectangle();
            double scale = surface.XamlRoot?.RasterizationScale ?? 1;
            return new Rect(root.X + bounds.X * scale, root.Y + bounds.Y * scale,
                bounds.Width * scale, bounds.Height * scale);
        }

        private bool TryGetAccessibleBounds(out UiRect bounds)
        {
            if (surface._scene.TryGetButtonBox(node, out var box) || surface._scene.TryGetRadioGroupBox(node, out box) ||
                surface._scene.TryGetDropdownBox(node, out box) || surface._scene.TryGetTabBox(node, out box) ||
                surface._scene.TryGetProgressBox(node, out box) || (IsNamedContent(node) && surface._scene.TryGetVisibleBox(node, out box)))
            {
                bounds = surface.VisibleAutomationBounds(box);
                return bounds.Width > 0 && bounds.Height > 0;
            }
            if (node.IsScrollContainer && surface._scene.TryGetVisibleBox(node, out _) && surface._scene.TryGetScrollViewport(node, out var viewport) &&
                viewport.MaximumOffset > 0)
            {
                var owner = surface._scene.Boxes[viewport.OwnerBoxIndex];
                bounds = owner.Node.HasProjection ? surface.VisibleAutomationBounds(owner) : viewport.Bounds;
                return bounds.Width > 0 && bounds.Height > 0;
            }
            bounds = default;
            return false;
        }

        protected override void SetFocusCore()
        {
            surface.ArrangeScene();
            if (surface._scene.FocusNode(node))
            {
                surface.Focus(FocusState.Programmatic);
                surface.RequestFrame();
            }
        }

        void IInvokeProvider.Invoke() => Activate();
        void IToggleProvider.Toggle() => Activate();
        void IExpandCollapseProvider.Expand()
        {
            surface.ArrangeScene();
            surface._scene.ExpandDropdown(node);
        }
        void IExpandCollapseProvider.Collapse() => surface._scene.CollapseDropdown(node);
        ExpandCollapseState IExpandCollapseProvider.ExpandCollapseState => DropdownState(surface._scene.IsDropdownOpen(node));
        bool IValueProvider.IsReadOnly => true;
        string IValueProvider.Value => Control?.SelectedLabel ?? "";
        void IValueProvider.SetValue(string value) => throw new InvalidOperationException("Select an item from the dropdown list.");

        public void NotifyDropdownState()
        {
            if (Control?.Kind != ControlKind.Dropdown)
                return;

            bool isOpen = surface._scene.IsDropdownOpen(node);
            if (_dropdownWasOpen == isOpen)
                return;

            var previous = DropdownState(_dropdownWasOpen);
            _dropdownWasOpen = isOpen;
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, previous, DropdownState(isOpen));
        }

        private static ExpandCollapseState DropdownState(bool isOpen) => isOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public ToggleState ToggleState => ToToggleState(Control?.Value ?? 0);
        bool ISelectionProvider.CanSelectMultiple => false;
        bool ISelectionProvider.IsSelectionRequired => true;
        IRawElementProviderSimple[] ISelectionProvider.GetSelection() => (node.SelectedRadioOption ?? node.SelectedTab) is { } selected
            ? [ProviderFromPeer(parent.PeerFor(selected))] : [];

        bool ISelectionItemProvider.IsSelected => Control?.Value == 1;
        IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer => node.ChoiceGroup is { } group
            ? ProviderFromPeer(parent.PeerFor(group)) : null;
        void ISelectionItemProvider.Select() => Activate();
        void ISelectionItemProvider.AddToSelection()
        {
            if (node.ChoiceGroup is { } group && (group.SelectedRadioOption ?? group.SelectedTab) != node)
                throw new InvalidOperationException("The group already has a selected item.");
            Activate();
        }

        void ISelectionItemProvider.RemoveFromSelection()
        {
            if (Control?.Value != 1)
                return;
            if (node.ChoiceGroup is not null)
                throw new InvalidOperationException("The group requires a selected item.");
            if (surface._scene.SetControlValue(node, 0))
                surface.RequestFrame();
        }

        public bool IsReadOnly => Control?.IsProgressIndicator == true || !IsEnabledCore();
        public double LargeChange => SmallChange * 10;
        public double SmallChange => Control?.IsProgressIndicator == true ? double.NaN : Control?.Step ?? 0;
        public double Maximum => Control?.Maximum ?? 0;
        public double Minimum => Control?.Minimum ?? 0;
        public double Value => Control?.Value ?? 0;

        public void SetValue(double value)
        {
            surface.ArrangeScene();
            if (Control?.IsProgressIndicator == true)
                throw new InvalidOperationException("This range is read-only.");
            if (value < Minimum || value > Maximum || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (surface._scene.SetControlValue(node, value))
                surface.RequestFrame();
        }

        private void Activate()
        {
            surface.ArrangeScene();
            if (surface._scene.Activate(node))
                surface.RequestFrame();
        }
    }

    private static ToggleState ToToggleState(double value) => value switch
    {
        1 => ToggleState.On,
        2 => ToggleState.Indeterminate,
        _ => ToggleState.Off
    };
}
