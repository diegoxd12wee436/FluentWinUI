using FluentWinUI.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace FluentWinUI.Hosting;

internal sealed partial class FluentSurface
{
    private readonly Dictionary<RenderNode, NativeTextBox> _textBoxes = [];
    private readonly Action<RenderNode, float, UiColor?> _paintTextBox;
    private Canvas? _editorLayer;
    private int _editorLayoutVersion;

    private void ArrangeTextBoxes(float width, float height)
    {
        int version = ++_editorLayoutVersion;
        int retained = 0;
        foreach (ref readonly var box in _scene.Boxes)
        {
            if (box.Node.TextBox is not { } field)
                continue;

            if (!_textBoxes.TryGetValue(box.Node, out var editor))
            {
                editor = CreateTextBox(box.Node, field);
                _textBoxes.Add(box.Node, editor);
            }

            if (editor.LayoutVersion != version)
            {
                editor.LayoutVersion = version;
                retained++;
            }
            PositionTextBox(editor, box, width, height);
        }

        if (_textBoxes.Count == retained)
            return;

        // Detaching a focused editor can run WinUI callbacks. Finish enumerating first.
        var removed = new List<RenderNode>(_textBoxes.Count - retained);
        foreach (var (node, editor) in _textBoxes)
            if (editor.LayoutVersion != version)
                removed.Add(node);
        foreach (var node in removed)
        {
            if (!_textBoxes.Remove(node, out var editor))
                continue;
            editor.Dispose();
            _editorLayer!.Children.Remove(editor.Control);
        }
    }

    private NativeTextBox CreateTextBox(RenderNode node, FluentTextBox field)
    {
        if (_editorLayer is null)
        {
            _editorLayer = new Canvas { IsTabStop = false };
            Canvas.SetZIndex(_editorLayer, 1);
            Children.Add(_editorLayer);
        }

        var editor = new NativeTextBox(field, node, this);
        if (node.TooltipText is { } help)
            AutomationProperties.SetHelpText(editor.Control, help);
        if (node.BadgeText is { } status)
            AutomationProperties.SetItemStatus(editor.Control, status);
        editor.ApplyColors(node.Style.ResolveColors(Palette), Palette.IsHighContrast);
        _editorLayer.Children.Add(editor.Control);
        return editor;
    }

    private void PositionTextBox(NativeTextBox editor, in LayoutBox box, float width, float height)
    {
        var content = box.ContentBounds;
        var ancestor = box.ClipBounds ?? new UiRect(0, 0, width, height);
        float left = Math.Max(0, Math.Max(ancestor.X, content.X));
        float top = Math.Max(0, Math.Max(ancestor.Y, content.Y));
        float right = Math.Min(width, Math.Min(ancestor.Right, content.Right));
        float bottom = Math.Min(height, Math.Min(ancestor.Bottom, content.Bottom));
        bool visible = right > left && bottom > top && _scene.IsTextBoxVisible(box);
        editor.SetEnabled(box.IsEnabled);
        editor.ApplyPaint(box.EffectiveOpacity, null);
        editor.Arrange(visible, content, new UiRect(left - content.X, top - content.Y, right - left, bottom - top));
    }

    private void RefreshTextBoxEnabledStates()
    {
        foreach (var (node, editor) in _textBoxes)
            editor.SetEnabled(_scene.IsEnabled(node));
    }

    private void PaintTextBox(RenderNode node, float opacity, UiColor? foreground)
    {
        if (_textBoxes.TryGetValue(node, out var editor))
            editor.ApplyPaint(opacity, foreground);
    }

    private bool IsEditorSource(object? source)
    {
        if (_editorLayer is null)
            return false;

        for (var current = source as DependencyObject; current is UIElement; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, _editorLayer))
                return true;
            if (ReferenceEquals(current, this))
                break;
        }
        return false;
    }

    private void FocusSceneTarget()
    {
        var state = _scene.Focused is null || _scene.VisibleFocus is not null ? FocusState.Keyboard : FocusState.Pointer;
        if (_scene.Focused is { } node && _textBoxes.TryGetValue(node, out var editor))
            editor.Control.Focus(state);
        else
            Focus(state);
    }

    private void ClearTextBoxes()
    {
        foreach (var editor in _textBoxes.Values)
            editor.Dispose();
        _textBoxes.Clear();
        if (_editorLayer is not null)
        {
            _editorLayer.Children.Clear();
            Children.Remove(_editorLayer);
            _editorLayer = null;
        }
    }

    private sealed class NativeTextBox : IDisposable
    {
        private readonly FluentTextBox _field;
        private readonly bool _hasPaintBackground;
        private SolidColorBrush? _foregroundBrush;
        private UiColor? _appliedForeground;
        private bool _syncing;

        private readonly RoutedEventHandler _gotFocus;
        private readonly PointerEventHandler _pointerPressed;
        private RectangleGeometry? _clip;
        private UiRect _bounds, _clipBounds;
        private bool _enabled = true;
        private float _opacity = 1;
        internal bool Visible { get; private set; } = true;

        internal NativeTextBox(FluentTextBox field, RenderNode node, FluentSurface surface)
        {
            _field = field;
            _hasPaintBackground = node.HasPaintBackground;
            var style = node.Style;
            var typography = style.Typography;
            Control = new TextBox
            {
                Text = field.Text,
                Header = new TextBlock { Text = field.Label },
                PlaceholderText = field.PlaceholderText,
                AcceptsReturn = field.AcceptsReturn,
                TextWrapping = field.AcceptsReturn ? TextWrapping.Wrap : TextWrapping.NoWrap,
                IsReadOnly = field.IsReadOnly,
                FontFamily = new FontFamily(typography.Family),
                FontSize = typography.Size,
                FontWeight = new Windows.UI.Text.FontWeight { Weight = (ushort)typography.Weight },
                FontStyle = typography.Italic ? Windows.UI.Text.FontStyle.Italic : Windows.UI.Text.FontStyle.Normal,
                MinWidth = 0,
                MinHeight = 0
            };

            AutomationProperties.SetAutomationId(Control, node.Id);
            AutomationProperties.SetName(Control, node.AutomationName ?? field.Label);
            ScrollViewer.SetVerticalScrollBarVisibility(Control,
                field.AcceptsReturn ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
            var corners = style.Corners;
            Control.CornerRadius = new CornerRadius(corners.TopLeft, corners.TopRight, corners.BottomRight, corners.BottomLeft);

            _gotFocus = (sender, _) =>
            {
                // A delayed GotFocus must not undo a newer Tab movement.
                if (surface.XamlRoot is not { } root || !ReferenceEquals(Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(root), sender))
                    return;
                if (surface._scene.FocusNodeCore(node))
                    surface._scene.SetFocusIndicatorVisible(Control.FocusState != FocusState.Pointer);
                surface.RequestFrame();
            };
            _pointerPressed = (_, _) =>
            {
                if (surface._scene.SetFocusIndicatorVisible(false)) surface.RequestPaintFrame();
            };
            Control.AddHandler(UIElement.PointerPressedEvent, _pointerPressed, true);
            Control.GotFocus += _gotFocus;
            Control.TextChanged += OnNativeTextChanged;
            _field.TextChanged += OnFieldTextChanged;
        }

        internal void ApplyColors(ElementStyle style, bool highContrast)
        {
            if (highContrast)
            {
                Control.ClearValue(TextBox.ForegroundProperty);
                Control.ClearValue(TextBox.BackgroundProperty);
                Control.Resources.Remove("TextControlBackgroundPointerOver");
                Control.Resources.Remove("TextControlBackgroundFocused");
                _foregroundBrush = null;
                _appliedForeground = null;
                return;
            }

            if (style.HasCustomForeground)
            {
                if (_foregroundBrush is null)
                {
                    _foregroundBrush = new SolidColorBrush();
                    Control.Foreground = _foregroundBrush;
                }
                ApplyForeground(style.Foreground);
            }
            if (_hasPaintBackground || style.Background.Alpha > 0 || style.HasGradient || style.Backdrop.HasBlur)
            {
                var transparent = new SolidColorBrush(Colors.Transparent);
                Control.Background = transparent;
                Control.Resources["TextControlBackgroundPointerOver"] = transparent;
                Control.Resources["TextControlBackgroundFocused"] = transparent;
            }
        }

        internal void SetEnabled(bool enabled)
        {
            if (_enabled != enabled)
                Control.IsEnabled = _enabled = enabled;
        }

        internal void Arrange(bool visible, UiRect bounds, UiRect clip)
        {
            if (Visible != visible)
            {
                Visible = visible;
                Control.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!visible) return;

            if (_clip == null || _bounds.X != bounds.X) Canvas.SetLeft(Control, bounds.X);
            if (_clip == null || _bounds.Y != bounds.Y) Canvas.SetTop(Control, bounds.Y);
            if (_clip == null || _bounds.Width != bounds.Width) Control.Width = bounds.Width;
            if (_clip == null || _bounds.Height != bounds.Height) Control.Height = bounds.Height;
            _bounds = bounds;
            if (_clip == null || _clipBounds != clip)
            {
                _clipBounds = clip;
                var rect = new Rect(clip.X, clip.Y, clip.Width, clip.Height);
                if (_clip == null) Control.Clip = _clip = new RectangleGeometry { Rect = rect };
                else _clip.Rect = rect;
            }
        }

        internal void ApplyPaint(float opacity, UiColor? foreground)
        {
            if (_opacity != opacity)
                Control.Opacity = _opacity = opacity;
            if (foreground is { } color)
                ApplyForeground(color);
        }

        private void ApplyForeground(UiColor color)
        {
            if (_foregroundBrush is not { } brush || _appliedForeground == color)
                return;
            brush.Color = Windows.UI.Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);
            _appliedForeground = color;
        }

        internal TextBox Control { get; }
        // A managed projection may otherwise disappear while a row is scrolled
        // out of view. Preserve identity only for editors queried by automation.
        private AutomationPeer? _peer;
        internal AutomationPeer? Peer => _peer ??= FrameworkElementAutomationPeer.CreatePeerForElement(Control);
        internal int LayoutVersion { get; set; }

        private void OnFieldTextChanged(string _)
        {
            if (Control.Text == _field.Text)
                return;

            _syncing = true;
            try
            {
                Control.Text = _field.Text;
            }
            finally
            {
                _syncing = false;
            }
        }

        private void OnNativeTextChanged(object sender, TextChangedEventArgs args)
        {
            if (!_syncing)
                _field.Text = Control.Text;
        }

        public void Dispose()
        {
            _peer = null;
            Control.RemoveHandler(UIElement.PointerPressedEvent, _pointerPressed);
            Control.GotFocus -= _gotFocus;
            Control.TextChanged -= OnNativeTextChanged;
            _field.TextChanged -= OnFieldTextChanged;
        }
    }
}
