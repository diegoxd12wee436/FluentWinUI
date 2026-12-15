using FluentWinUI.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        foreach (ref readonly var box in _scene.Boxes)
        {
            if (box.Node.TextBox is not { } field)
                continue;

            if (!_textBoxes.TryGetValue(box.Node, out var editor))
            {
                editor = CreateTextBox(box.Node, field);
                _textBoxes.Add(box.Node, editor);
            }

            editor.LayoutVersion = version;
            PositionTextBox(editor.Control, box, width, height);
        }

        if (_textBoxes.Count == 0)
            return;

        foreach (var (node, editor) in _textBoxes.ToArray())
        {
            if (editor.LayoutVersion == version)
                continue;
            editor.Dispose();
            _editorLayer!.Children.Remove(editor.Control);
            _textBoxes.Remove(node);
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

        var editor = new NativeTextBox(field, node);
        if (node.TooltipText is { } help)
            AutomationProperties.SetHelpText(editor.Control, help);
        if (node.BadgeText is { } status)
            AutomationProperties.SetItemStatus(editor.Control, status);
        editor.ApplyColors(node.Style.ResolveColors(Palette), Palette.IsHighContrast);
        editor.Control.GotFocus += (_, _) =>
        {
            _scene.FocusNode(node);
            RequestFrame();
        };
        _editorLayer.Children.Add(editor.Control);
        return editor;
    }

    private void PositionTextBox(TextBox editor, in LayoutBox box, float width, float height)
    {
        var content = box.ContentBounds;
        var ancestor = box.ClipBounds ?? new UiRect(0, 0, width, height);
        float left = Math.Max(0, Math.Max(ancestor.X, content.X));
        float top = Math.Max(0, Math.Max(ancestor.Y, content.Y));
        float right = Math.Min(width, Math.Min(ancestor.Right, content.Right));
        float bottom = Math.Min(height, Math.Min(ancestor.Bottom, content.Bottom));
        bool visible = right > left && bottom > top && _scene.IsTextBoxVisible(box);
        editor.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        editor.IsEnabled = box.IsEnabled;
        editor.Opacity = box.EffectiveOpacity;
        if (!visible)
            return;

        Canvas.SetLeft(editor, content.X);
        Canvas.SetTop(editor, content.Y);
        editor.Width = content.Width;
        editor.Height = content.Height;
        editor.Clip = new RectangleGeometry { Rect = new Rect(left - content.X, top - content.Y, right - left, bottom - top) };
    }

    private void RefreshTextBoxEnabledStates()
    {
        foreach (var (node, editor) in _textBoxes)
            editor.Control.IsEnabled = _scene.IsEnabled(node);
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
        if (_scene.Focused is { } node && _textBoxes.TryGetValue(node, out var editor))
            editor.Control.Focus(FocusState.Keyboard);
        else
            Focus(FocusState.Keyboard);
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

        internal NativeTextBox(FluentTextBox field, RenderNode node)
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

        internal void ApplyPaint(float opacity, UiColor? foreground)
        {
            if (Control.Opacity != opacity)
                Control.Opacity = opacity;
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
            Control.TextChanged -= OnNativeTextChanged;
            _field.TextChanged -= OnFieldTextChanged;
        }
    }
}
