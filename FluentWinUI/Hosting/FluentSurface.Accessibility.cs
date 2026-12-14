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

        if (args.Key != VirtualKey.Tab)
            return;

        ArrangeScene();
        bool reverse = (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift) &
            CoreVirtualKeyStates.Down) != 0;
        if (_scene.MoveFocus(reverse))
        {
            FocusSceneTarget();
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

        public void OnControlValueChanged(RenderNode node, double previous, double current)
        {
            if (node.Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox && _peers.TryGetValue(node, out var peer))
                peer.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty,
                    ToToggleState(previous), ToToggleState(current));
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
                if (!surface._scene.IsInteractive(box) &&
                    !(box.Node.IsScrollContainer && surface._scene.IsFocusable(box)))
                    continue;
                if (!_peers.TryGetValue(box.Node, out var peer))
                    _peers.Add(box.Node, peer = new ElementPeer(surface, this, box.Node));
                children.Add(peer);
            }
            return children;
        }

        private bool IsExposed(RenderNode node) => surface._scene.TryGetInteractiveBox(node, out _) ||
            (node.IsScrollContainer && surface._scene.TryGetScrollViewport(node, out var viewport) && viewport.MaximumOffset > 0);
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class ElementPeer(FluentSurface surface, SurfacePeer parent, RenderNode node) : AutomationPeer,
        IInvokeProvider, IToggleProvider, IRangeValueProvider
    {
        private ElementControl? Control => node.Control;

        protected override string GetNameCore() => string.IsNullOrWhiteSpace(node.Text) ? node.Id : node.Text;
        protected override string GetAutomationIdCore() => node.Id;
        protected override AutomationControlType GetAutomationControlTypeCore() => Control?.Kind switch
        {
            ControlKind.Toggle or ControlKind.Checkbox => AutomationControlType.CheckBox,
            ControlKind.Slider => AutomationControlType.Slider,
            _ => node.IsScrollContainer ? AutomationControlType.Pane : AutomationControlType.Button
        };
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        protected override bool IsKeyboardFocusableCore() => !IsOffscreenCore();
        protected override bool HasKeyboardFocusCore() => surface._scene.Focused == node;
        protected override bool IsEnabledCore() => !IsOffscreenCore();
        protected override bool IsOffscreenCore() => !TryGetAccessibleBounds(out _);
        protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface switch
        {
            PatternInterface.Invoke when Control is null && !node.IsScrollContainer => this,
            PatternInterface.Toggle when Control?.Kind is ControlKind.Toggle or ControlKind.Checkbox => this,
            PatternInterface.RangeValue when Control?.Kind == ControlKind.Slider => this,
            _ => null
        };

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
            if (surface._scene.TryGetInteractiveBox(node, out var box))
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
        public ToggleState ToggleState => ToToggleState(Control?.Value ?? 0);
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
