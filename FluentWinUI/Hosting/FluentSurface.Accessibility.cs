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

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    protected override AutomationPeer OnCreateAutomationPeer() => new SurfacePeer(this);

    private void OnFluentKeyDown(object sender, KeyRoutedEventArgs args)
    {
        ArrangeScene();
        if (args.Key == VirtualKey.Tab)
        {
            bool reverse = (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift) &
                CoreVirtualKeyStates.Down) != 0;
            args.Handled = _scene.MoveFocus(reverse);
        }
        else if (_scene.Focused is { } node)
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

    private sealed class SurfacePeer(FluentSurface surface) : FrameworkElementAutomationPeer(surface)
    {
        private readonly Dictionary<RenderNode, ElementPeer> _peers = [];

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            foreach (var node in _peers.Keys)
                if (!surface._scene.TryGetInteractiveBox(node, out _))
                    _peers.Remove(node);

            var children = new List<AutomationPeer>();
            foreach (var box in surface._scene.Boxes)
            {
                if (!surface._scene.IsInteractive(box))
                    continue;
                if (!_peers.TryGetValue(box.Node, out var peer))
                    _peers.Add(box.Node, peer = new ElementPeer(surface, this, box.Node));
                children.Add(peer);
            }
            return children;
        }
    }

    private sealed class ElementPeer(FluentSurface surface, SurfacePeer parent, RenderNode node) : AutomationPeer,
        IInvokeProvider, IToggleProvider, IRangeValueProvider
    {
        private ElementControl? Control => node.Control;

        protected override string GetNameCore() => string.IsNullOrWhiteSpace(node.Text) ? node.Id : node.Text;
        protected override string GetAutomationIdCore() => node.Id;
        protected override AutomationControlType GetAutomationControlTypeCore() => Control?.Kind switch
        {
            ControlKind.Toggle => AutomationControlType.CheckBox,
            ControlKind.Slider => AutomationControlType.Slider,
            _ => AutomationControlType.Button
        };
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        protected override bool IsKeyboardFocusableCore() => !IsOffscreenCore();
        protected override bool HasKeyboardFocusCore() => surface._scene.Focused == node;
        protected override bool IsEnabledCore() => !IsOffscreenCore();
        protected override bool IsOffscreenCore() => !surface._scene.TryGetInteractiveBox(node, out _);
        protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface switch
        {
            PatternInterface.Invoke when Control is null => this,
            PatternInterface.Toggle when Control?.Kind == ControlKind.Toggle => this,
            PatternInterface.RangeValue when Control?.Kind == ControlKind.Slider => this,
            _ => null
        };

        protected override Rect GetBoundingRectangleCore()
        {
            if (!surface._scene.TryGetInteractiveBox(node, out var box))
                return Rect.Empty;
            var root = parent.GetBoundingRectangle();
            double scale = surface.XamlRoot?.RasterizationScale ?? 1;
            return new Rect(root.X + box.Bounds.X * scale, root.Y + box.Bounds.Y * scale,
                box.Bounds.Width * scale, box.Bounds.Height * scale);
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
        public ToggleState ToggleState => Control?.Value == 1 ? ToggleState.On : ToggleState.Off;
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
}
