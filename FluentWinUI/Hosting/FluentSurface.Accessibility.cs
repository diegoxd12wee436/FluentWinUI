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
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        var peer = new SurfacePeer(this);
        _scene.ControlValueChanged += peer.OnControlValueChanged;
        _scene.PopupChanged += (_, _) => peer.OnPopupChanged();
        return peer;
    }

    private void OnFocusNavigationKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape && _scene.IsPopupOpen)
        {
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
            return;

        ArrangeScene();
        bool reverse = (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift) &
            CoreVirtualKeyStates.Down) != 0;
        if (_scene.MoveFocus(reverse))
        {
            FocusSceneTarget();
            _scene.RequestFocusedTooltip();
            args.Handled = true;
            RequestFrame();
        }
    }

    private void OnFluentKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (IsEditorSource(args.OriginalSource))
            return;

        ArrangeScene();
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
            if (args.Key is VirtualKey.Space or VirtualKey.Enter)
                args.Handled = args.KeyStatus.WasKeyDown || _scene.Activate(node);
            else if ((args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End) &&
                _scene.MoveDropdownFocus(args.Key is VirtualKey.Up or VirtualKey.Home, args.Key is VirtualKey.Home or VirtualKey.End))
            {
                _layoutDirty = true;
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
        }

        if (args.Handled)
            RequestFrame();
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class SurfacePeer(FluentSurface surface) : FrameworkElementAutomationPeer(surface)
    {
        private readonly Dictionary<RenderNode, ElementPeer> _peers = [];

        public void OnPopupChanged()
        {
            foreach (var peer in _peers.Values.ToArray())
                peer.NotifyDropdownState();
        }

        public void OnControlValueChanged(RenderNode node, double previous, double current)
        {
            if (!_peers.TryGetValue(node, out var peer))
                return;

            if (node.Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox)
                peer.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty,
                    ToToggleState(previous), ToToggleState(current));
            else if (node.Control?.Kind == ControlKind.Radio)
            {
                peer.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, previous == 1, current == 1);
                if (current == 1)
                    peer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
            }
            else if (node.Control is { Kind: ControlKind.Dropdown } dropdown)
                peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty,
                    dropdown.GetDropdownLabel((int)previous) ?? "", dropdown.GetDropdownLabel((int)current) ?? "");
        }

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            foreach (var node in _peers.Keys.ToArray())
                if (!IsExposed(node))
                    _peers.Remove(node);

            var children = new List<AutomationPeer>();
            foreach (var box in surface._scene.Boxes)
            {
                if (surface._textBoxes.TryGetValue(box.Node, out var editor))
                {
                    if (editor.Control.Visibility == Visibility.Visible &&
                        FrameworkElementAutomationPeer.CreatePeerForElement(editor.Control) is { } nativePeer)
                        children.Add(nativePeer);
                    continue;
                }
                if (box.Node.RadioGroup is not null || box.Node.DropdownOwner is not null)
                    continue;
                if (!surface._scene.IsInteractive(box) && !surface._scene.TryGetRadioGroupBox(box.Node, out _) &&
                    !surface._scene.TryGetDropdownBox(box.Node, out _) &&
                    !(box.Node.IsScrollContainer && surface._scene.IsFocusable(box)))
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

        private bool IsExposed(RenderNode node) => surface._scene.TryGetInteractiveBox(node, out _) ||
            surface._scene.TryGetRadioGroupBox(node, out _) ||
            surface._scene.TryGetDropdownBox(node, out _) ||
            (node.IsScrollContainer && surface._scene.TryGetScrollViewport(node, out var viewport) && viewport.MaximumOffset > 0);
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class ElementPeer(FluentSurface surface, SurfacePeer parent, RenderNode node) : AutomationPeer,
        IInvokeProvider, IToggleProvider, IRangeValueProvider, ISelectionProvider, ISelectionItemProvider,
        IExpandCollapseProvider, IValueProvider
    {
        private ElementControl? Control => node.Control;
        private bool _dropdownWasOpen = surface._scene.IsDropdownOpen(node);

        protected override string GetNameCore() => string.IsNullOrWhiteSpace(node.Text) ? node.Id : node.Text;
        protected override string GetHelpTextCore() => node.TooltipText ?? "";
        protected override string GetAutomationIdCore() => node.Id;
        protected override AutomationControlType GetAutomationControlTypeCore() => Control?.Kind switch
        {
            ControlKind.Toggle or ControlKind.Checkbox => AutomationControlType.CheckBox,
            ControlKind.Radio => AutomationControlType.RadioButton,
            ControlKind.Slider => AutomationControlType.Slider,
            ControlKind.Dropdown => AutomationControlType.ComboBox,
            _ when node.DropdownOwner is not null => AutomationControlType.ListItem,
            _ when node.IsRadioGroup => AutomationControlType.Group,
            _ => node.IsScrollContainer ? AutomationControlType.Pane : AutomationControlType.Button
        };
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        protected override bool IsKeyboardFocusableCore() => !node.IsRadioGroup && !IsOffscreenCore();
        protected override bool HasKeyboardFocusCore() => surface._scene.Focused == node;
        protected override bool IsEnabledCore() => !IsOffscreenCore();
        protected override bool IsOffscreenCore() => !TryGetAccessibleBounds(out _);
        protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface switch
        {
            PatternInterface.Invoke when Control is null && !node.IsScrollContainer && !node.IsRadioGroup => this,
            PatternInterface.Toggle when Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox => this,
            PatternInterface.RangeValue when Control?.Kind == ControlKind.Slider => this,
            PatternInterface.ExpandCollapse or PatternInterface.Value when Control?.Kind == ControlKind.Dropdown => this,
            PatternInterface.Selection when node.IsRadioGroup => this,
            PatternInterface.SelectionItem when Control?.Kind == ControlKind.Radio => this,
            _ => null
        };

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            if (!node.IsRadioGroup && Control?.Kind != ControlKind.Dropdown)
                return base.GetChildrenCore();

            var options = new List<AutomationPeer>();
            foreach (var box in surface._scene.Boxes)
                if ((box.Node.RadioGroup == node || box.Node.DropdownOwner == node) && surface._scene.IsInteractive(box))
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
            if (surface._scene.TryGetInteractiveBox(node, out var box) || surface._scene.TryGetRadioGroupBox(node, out box) ||
                surface._scene.TryGetDropdownBox(node, out box))
            {
                bounds = box.Bounds;
                return true;
            }
            if (node.IsScrollContainer && surface._scene.TryGetScrollViewport(node, out var viewport) &&
                viewport.MaximumOffset > 0)
            {
                bounds = viewport.Bounds;
                return true;
            }
            bounds = default;
            return false;
        }

        protected override void SetFocusCore()
        {
            if (surface._scene.FocusNode(node))
            {
                surface.Focus(FocusState.Programmatic);
                surface.RequestFrame();
            }
        }

        void IInvokeProvider.Invoke() => Activate();
        void IToggleProvider.Toggle() => Activate();
        void IExpandCollapseProvider.Expand() => surface._scene.ExpandDropdown(node);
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
        IRawElementProviderSimple[] ISelectionProvider.GetSelection() => node.SelectedRadioOption is { } selected
            ? [ProviderFromPeer(parent.PeerFor(selected))] : [];

        bool ISelectionItemProvider.IsSelected => Control?.IsChecked == true;
        IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer => node.RadioGroup is { } group
            ? ProviderFromPeer(parent.PeerFor(group)) : null;
        void ISelectionItemProvider.Select() => Activate();
        void ISelectionItemProvider.AddToSelection()
        {
            if (node.RadioGroup is { } group && group.SelectedRadioOption != node)
                throw new InvalidOperationException("The radio group already has a selected option.");
            Activate();
        }

        void ISelectionItemProvider.RemoveFromSelection()
        {
            if (Control?.IsChecked != true)
                return;
            if (node.RadioGroup is not null)
                throw new InvalidOperationException("The radio group requires a selected option.");
            if (surface._scene.SetControlValue(node, 0))
                surface.RequestFrame();
        }

        public bool IsReadOnly => IsOffscreenCore();
        public double LargeChange => SmallChange * 10;
        public double SmallChange => Control?.Step ?? 0;
        public double Maximum => Control?.Maximum ?? 0;
        public double Minimum => Control?.Minimum ?? 0;
        public double Value => Control?.Value ?? 0;

        public void SetValue(double value)
        {
            if (value < Minimum || value > Maximum || !double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (surface._scene.SetControlValue(node, value))
                surface.RequestFrame();
        }

        private void Activate()
        {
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
