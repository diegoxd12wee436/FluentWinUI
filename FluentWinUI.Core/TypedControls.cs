namespace FluentWinUI.Core;

/// <summary>Common fluent calls that preserve the control's event type.</summary>
public abstract partial class FluentControl<T> : FluentElement where T : FluentControl<T>
{
    private protected FluentControl(string id) : base(id) { }
    public new T Text(string text) { base.Text(text); return (T)this; }
    public new T Text(Func<string> text) { base.Text(text); return (T)this; }
    public new T Text(State<string> text) { base.Text(text); return (T)this; }
    public new T Width(double width) { base.Width(width); return (T)this; }
    public new T Width(double min, double max) { base.Width(min, max); return (T)this; }
    public new T Height(double height) { base.Height(height); return (T)this; }
    public new T Height(double min, double max) { base.Height(min, max); return (T)this; }
    public new T Size(double side) { base.Size(side); return (T)this; }
    public new T Size(double width, double height) { base.Size(width, height); return (T)this; }
    public new T Enabled(bool enabled) { base.Enabled(enabled); return (T)this; }
    public new T Enabled(Func<bool> enabled) { base.Enabled(enabled); return (T)this; }
    public new T Bind<TValue>(State<TValue> state) { base.Bind(state); return (T)this; }
    public new T Grow(double weight = 1) { base.Grow(weight); return (T)this; }
    public new T Center() { base.Center(); return (T)this; }
    public new T Icon(string path, double size = 16, double gap = 8) { base.Icon(path, size, gap); return (T)this; }
    public new T Cell(int row, int column, int rowSpan = 1, int columnSpan = 1) { base.Cell(row, column, rowSpan, columnSpan); return (T)this; }
    public new T PollBindings() { base.PollBindings(); return (T)this; }
    public new T Visible(bool visible) { base.Visible(visible); return (T)this; }
    public new T Visible(Func<bool> condition) { base.Visible(condition); return (T)this; }
    public new T Visible(State<bool> condition) { base.Visible(condition); return (T)this; }
    public new T AutomationName(string? name) { base.AutomationName(name); return (T)this; }
    public new T Tooltip(string? text) { base.Tooltip(text); return (T)this; }
    public new T Badge(string? text) { base.Badge(text); return (T)this; }
    public new T TabIndex(int index) { base.TabIndex(index); return (T)this; }
    public new T TabIndex(Func<int> index) { base.TabIndex(index); return (T)this; }
    public new T Style(Action<FluentElement> configure) { base.Style(configure); return (T)this; }
    public new T OnKey(FluentKey key, Action action) { base.OnKey(key, action); return (T)this; }
    public new T MinWidth(double width) { base.MinWidth(width); return (T)this; }
    public new T MaxWidth(double width) { base.MaxWidth(width); return (T)this; }
    public new T MinHeight(double height) { base.MinHeight(height); return (T)this; }
    public new T MaxHeight(double height) { base.MaxHeight(height); return (T)this; }
    public new T HAlign(Align alignment) { base.HAlign(alignment); return (T)this; }
    public new T VAlign(Align alignment) { base.VAlign(alignment); return (T)this; }
    public new T Background(string color) { base.Background(color); return (T)this; }
    public new T Background(ThemeColor color) { base.Background(color); return (T)this; }
    public new T Background(Func<UiColor> color) { base.Background(color); return (T)this; }
    public new T Bg(string color) => Background(color);
    public new T Bg(ThemeColor color) => Background(color);
    public new T Bg(Func<UiColor> color) => Background(color);
    public new T Color(string color) => TextColor(color);
    public new T Color(ThemeColor color) => TextColor(color);
    public new T Color(Func<UiColor> color) => TextColor(color);
    public new T Round(double radius) => BorderRadius(radius);
    public new T Round(double topLeft, double topRight, double bottomRight, double bottomLeft) =>
        BorderRadius(topLeft, topRight, bottomRight, bottomLeft);
    public new T Glow(string color, double radius = 12) { base.Glow(color, radius); return (T)this; }
    public new T Glow(ThemeColor color, double radius = 12) { base.Glow(color, radius); return (T)this; }
    public new T Shadow(string color = "#40000000", double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        base.Shadow(color, offsetX, offsetY, blur);
        return (T)this;
    }
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public new T Shadow(string color, bool inset, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        return AddShadow(color, inset, offsetX, offsetY, blur);
    }
    public new T AddShadow(string color, bool inset = false, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        base.AddShadow(color, inset, offsetX, offsetY, blur);
        return (T)this;
    }
    public new T Border(string color, double width = 1) { base.Border(color, width); return (T)this; }
    public new T BorderRadius(double radius) { base.BorderRadius(radius); return (T)this; }
    public new T BorderRadius(double topLeft, double topRight, double bottomRight, double bottomLeft)
    {
        base.BorderRadius(topLeft, topRight, bottomRight, bottomLeft);
        return (T)this;
    }
    public new T TextColor(string color) { base.TextColor(color); return (T)this; }
    public new T TextColor(Func<UiColor> color) { base.TextColor(color); return (T)this; }
    public new T Font(string family, double? size = null) { base.Font(family, size); return (T)this; }
    public new T Font(double size, TextWeight? weight = null) { base.Font(size, weight); return (T)this; }
    public new T TextColor(ThemeColor color) { base.TextColor(color); return (T)this; }
    public new T Shadow(ThemeColor color, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        base.Shadow(color, offsetX, offsetY, blur);
        return (T)this;
    }
    public new T AddShadow(ThemeColor color, bool inset = false, double offsetX = 0, double offsetY = 4, double blur = 8)
    {
        base.AddShadow(color, inset, offsetX, offsetY, blur);
        return (T)this;
    }
    public new T FontSize(double size) { base.FontSize(size); return (T)this; }
    public new T Bold(bool enabled = true) { base.Bold(enabled); return (T)this; }
    public new T Margin(double all) { base.Margin(all); return (T)this; }
    public new T Margin(double horizontal, double vertical) { base.Margin(horizontal, vertical); return (T)this; }
    public new T Margin(double left, double top, double right, double bottom)
    {
        base.Margin(left, top, right, bottom);
        return (T)this;
    }
    public new T Margin(double? left = null, double? top = null, double? right = null,
        double? bottom = null, double? x = null, double? y = null)
    {
        base.Margin(left, top, right, bottom, x, y);
        return (T)this;
    }
    public new T Visibility(ElementVisibility visibility) { base.Visibility(visibility); return (T)this; }
    public new T Visibility(Func<ElementVisibility> visibility) { base.Visibility(visibility); return (T)this; }
    public new T VisibleWhen(Func<double, bool> condition) { base.VisibleWhen(condition); return (T)this; }
    public new T ShowAtWidth(Func<double, bool> condition) { base.ShowAtWidth(condition); return (T)this; }
    public new T Cursor(CursorKind? kind) { base.Cursor(kind); return (T)this; }
    public new T Gap(double gap) { base.Gap(gap); return (T)this; }
    public new T Rotate(double? x = null, double? y = null) { base.Rotate(x, y); return (T)this; }
    public new T Rotate(Motion? x = null, Motion? y = null) { base.Rotate(x, y); return (T)this; }
    public new T Perspective(double distance) { base.Perspective(distance); return (T)this; }
    public new T Depth(double dip) { base.Depth(dip); return (T)this; }
    public new T Delay(double milliseconds) { base.Delay(milliseconds); return (T)this; }
    public new T Stagger(double milliseconds) { base.Stagger(milliseconds); return (T)this; }
    public new T Float(double amplitude = 6, double seconds = 2) { base.Float(amplitude, seconds); return (T)this; }
    public new T RotateOnHover(double? x = null, double? y = null) { base.RotateOnHover(x, y); return (T)this; }
    public new T Back(FluentElement content) { base.Back(content); return (T)this; }
    public new T FlipOnHover() { base.FlipOnHover(); return (T)this; }
    public new T FlipOnClick() { base.FlipOnClick(); return (T)this; }
    public new T Flipped(bool value = true) { base.Flipped(value); return (T)this; }
    public new T Translate(Motion? x = null, Motion? y = null) { base.Translate(x, y); return (T)this; }
    public new T Animate(double seconds) { base.Animate(seconds); return (T)this; }
    public new T AnimateOnChange(State<double> state, MotionProperty property, int ms = Motion.Slow, AnimationCurve? curve = null)
    { base.AnimateOnChange(state, property, ms, curve); return (T)this; }
    public new T AnimateOnChange(State<bool> state, MotionProperty property, double whenTrue, double whenFalse,
        int ms = Motion.Slow, AnimationCurve? curve = null)
    { base.AnimateOnChange(state, property, whenTrue, whenFalse, ms, curve); return (T)this; }
    public new T Enter(Entrance effect = Entrance.Fade, int ms = Motion.Slow) { base.Enter(effect, ms); return (T)this; }
    public new T Rotate(double degrees) { base.Rotate(degrees); return (T)this; }
    public new T Rotate(Func<double> degrees) { base.Rotate(degrees); return (T)this; }
    public new T Rotate(Motion motion) { base.Rotate(motion); return (T)this; }
    public new T Translate(double x, double y) { base.Translate(x, y); return (T)this; }
    public new T Translate(Func<(double X, double Y)> offset) { base.Translate(offset); return (T)this; }
    public new T Pivot(double x, double y) { base.Pivot(x, y); return (T)this; }
    public new T Scale(double factor) { base.Scale(factor); return (T)this; }
    public new T Scale(double x, double y) { base.Scale(x, y); return (T)this; }
    public new T Scale(Func<double> factor) { base.Scale(factor); return (T)this; }
    public new T Scale(Motion motion) { base.Scale(motion); return (T)this; }
    public new T Gradient(string from, string to, double angle = 0) { base.Gradient(from, to, angle); return (T)this; }
    public new T Gradient(double degrees, string from, string to) { base.Gradient(degrees, from, to); return (T)this; }
    public new T Gradient(ThemeColor from, ThemeColor to, double angle = 0) { base.Gradient(from, to, angle); return (T)this; }
    public new T Gradient(double degrees, ThemeColor from, ThemeColor to) { base.Gradient(degrees, from, to); return (T)this; }
    public new T Gradient(double angle, params ReadOnlySpan<GradientStop> stops) { base.Gradient(angle, stops); return (T)this; }
    public new T Gradient(Motion angle, params ReadOnlySpan<GradientStop> stops) { base.Gradient(angle, stops); return (T)this; }
    public new T ConicBorder(double width, double angle, params ReadOnlySpan<GradientStop> stops) { base.ConicBorder(width, angle, stops); return (T)this; }
    public new T ConicBorder(double width, Motion angle, params ReadOnlySpan<GradientStop> stops) { base.ConicBorder(width, angle, stops); return (T)this; }
    public new T FontFile(string path, double? size = null, int faceIndex = 0)
    {
        base.FontFile(path, size, faceIndex);
        return (T)this;
    }
    public new T LineHeight(double? height) { base.LineHeight(height); return (T)this; }
    public new T LetterSpacing(double spacing) { base.LetterSpacing(spacing); return (T)this; }
    public new T TextAlign(TextAlignment alignment) { base.TextAlign(alignment); return (T)this; }
    public new T Italic(bool enabled = true) { base.Italic(enabled); return (T)this; }
    public new T WrapText(bool enabled = true) { base.WrapText(enabled); return (T)this; }
    public new T TextEllipsis(bool enabled = true) { base.TextEllipsis(enabled); return (T)this; }
    public new T ShowFrom(double width) { base.ShowFrom(width); return (T)this; }
    public new T ShowBelow(double width) { base.ShowBelow(width); return (T)this; }
    public new T StackBelow(double width) { base.StackBelow(width); return (T)this; }
    public new T AtWidth(Func<double, bool> condition, Action<ResponsiveLayout> configure)
    {
        base.AtWidth(condition, configure);
        return (T)this;
    }
    public new T Opacity(double value) { base.Opacity(value); return (T)this; }
    public new T Opacity(Func<double> value) { base.Opacity(value); return (T)this; }
    public new T Opacity(Motion motion) { base.Opacity(motion); return (T)this; }
    public new T Padding(double all) { base.Padding(all); return (T)this; }
    public new T Padding(double horizontal, double vertical) { base.Padding(horizontal, vertical); return (T)this; }
    public new T Padding(double left, double top, double right, double bottom)
    {
        base.Padding(left, top, right, bottom);
        return (T)this;
    }
    public new T Padding(double? left = null, double? top = null, double? right = null,
        double? bottom = null, double? x = null, double? y = null)
    {
        base.Padding(left, top, right, bottom, x, y);
        return (T)this;
    }
    public new T Border(ThemeColor color, double width = 1) { base.Border(color, width); return (T)this; }
    public new T Border(ThemeColor color, BorderLineStyle lineStyle, double width = 1) { base.Border(color, lineStyle, width); return (T)this; }
    public new T Border(string color, BorderLineStyle lineStyle, double width = 1) { base.Border(color, lineStyle, width); return (T)this; }
    public new T Wrap(bool enabled = true) { base.Wrap(enabled); return (T)this; }
    public new T Ellipsis(bool enabled = true) { base.Ellipsis(enabled); return (T)this; }
    public new T FontWeight(TextWeight weight) { base.FontWeight(weight); return (T)this; }
    public new T Elevation(double level) { base.Elevation(level); return (T)this; }
    public new T Animate() { base.Animate(); return (T)this; }
    public new T Animate(AnimationCurve curve, int durationMs = Motion.Normal) { base.Animate(curve, durationMs); return (T)this; }
    public new T Ripple(string color = "#42FFFFFF") { base.Ripple(color); return (T)this; }
    public new T Ripple(ThemeColor color) { base.Ripple(color); return (T)this; }
    public new T Hover(string? bg = null, double? scale = null, double? elevation = null) { base.Hover(bg, scale, elevation); return (T)this; }
    public new T Hover(ThemeColor color, double? scale = null, double? elevation = null) { base.Hover(color, scale, elevation); return (T)this; }
    public new T Pressed(string color, double scale = 1) { base.Pressed(color, scale); return (T)this; }
    public new T Pressed(ThemeColor color, double scale = 1) { base.Pressed(color, scale); return (T)this; }

    // Styling and input modifiers preserve the typed event API in either order.
    public new T Accent() { base.Accent(); return (T)this; }
    public new T Danger() { base.Danger(); return (T)this; }
    public new T Outline() { base.Outline(); return (T)this; }
    public new T Subtle() { base.Subtle(); return (T)this; }
    public new T UseButtonTheme(FluentButtonVariant variant = FluentButtonVariant.Standard) { base.UseButtonTheme(variant); return (T)this; }
    public new T PressedColor(ThemeColor color) { base.PressedColor(color); return (T)this; }
    public new T HoverElevation(double level) { base.HoverElevation(level); return (T)this; }
    public new T Blur(double amount) { base.Blur(amount); return (T)this; }
    public new T Acrylic(double blurAmount = 16, string tint = "#66232A36") { base.Acrylic(blurAmount, tint); return (T)this; }
    public new T Glass() { base.Glass(); return (T)this; }
    public new T Glass(double blurAmount) { base.Glass(blurAmount); return (T)this; }
    public new T Glass(double blurAmount = 16, string tint = "#662C4354") { base.Glass(blurAmount, tint); return (T)this; }
    public new T RadialGradient((double X, double Y) center, double radius, params ReadOnlySpan<GradientStop> stops)
    { base.RadialGradient(center, radius, stops); return (T)this; }
    public new T ConicGradient(double degrees, (double X, double Y) center, params ReadOnlySpan<GradientStop> stops)
    { base.ConicGradient(degrees, center, stops); return (T)this; }
    public new T ConicGradient(Motion angle, (double X, double Y) center, params ReadOnlySpan<GradientStop> stops)
    { base.ConicGradient(angle, center, stops); return (T)this; }
    public new T ConicGradient((double X, double Y) center, double startAngle, params ReadOnlySpan<GradientStop> stops)
    { base.ConicGradient(center, startAngle, stops); return (T)this; }
    public new T ConicGradient((double X, double Y) center, Motion startAngle, params ReadOnlySpan<GradientStop> stops)
    { base.ConicGradient(center, startAngle, stops); return (T)this; }
    public new T GradientBorder(double width, double angle, params ReadOnlySpan<GradientStop> stops)
    { base.GradientBorder(width, angle, stops); return (T)this; }
    public new T GradientBorder(double width, double angle, BorderLineStyle lineStyle, params ReadOnlySpan<GradientStop> stops)
    { base.GradientBorder(width, angle, lineStyle, stops); return (T)this; }
    public new T Image(string path, ImageFit fit = ImageFit.Cover) { base.Image(path, fit); return (T)this; }
    public new T ImageFile(string path, ImageFit fit = ImageFit.Cover) { base.ImageFile(path, fit); return (T)this; }
    public new T FlowGrow(double weight = 1) { base.FlowGrow(weight); return (T)this; }
    public new T OnPointer(Action<ElementPointerEvent> handler) { base.OnPointer(handler); return (T)this; }
    public new T HitTest(Func<ElementPointerPosition, bool> containsPoint) { base.HitTest(containsPoint); return (T)this; }
    public new T OnDrag(Action<DragGesture> onMove, Action<DragGesture>? onEnd = null,
        Action? onCancel = null, DragAxis axis = DragAxis.Any, float threshold = 8)
    { base.OnDrag(onMove, onEnd, onCancel, axis, threshold); return (T)this; }
    public new T OnSwipe(SwipeDirection direction, Action action, float minimumDistance = 32)
    { base.OnSwipe(direction, action, minimumDistance); return (T)this; }
    public new T OnClick(Action click) { base.OnClick(click); return (T)this; }
    public new T OnClick(Func<Task> click) { base.OnClick(click); return (T)this; }
    public new T OnClickAsync(Func<Task> click) { base.OnClickAsync(click); return (T)this; }
    public new T OnClickAsync(Func<CancellationToken, Task> click, Action<FluentAction>? changed = null)
    { base.OnClickAsync(click, changed); return (T)this; }
}

public sealed class FluentToggle : FluentControl<FluentToggle>
{
    internal FluentToggle(string id) : base(id) { }
    internal DayNightParts? Parts { get; private set; }

    /// <summary>Shows the moon when on and the sun when off. ToggleColors sets the night/day skies.
    /// An explicit shared thumb color overrides both disks. Use #AARRGGBB to fade or hide details.</summary>
    public FluentToggle DayNight(string? sun = null, string? moon = null, string? clouds = null, string? stars = null)
    {
        var defaults = DayNightParts.Default;
        Parts = sun is null && moon is null && clouds is null && stars is null ? defaults : new(
            sun is null ? defaults.Sun : UiColor.Parse(sun),
            moon is null ? defaults.Moon : UiColor.Parse(moon),
            clouds is null ? defaults.Clouds : UiColor.Parse(clouds),
            stars is null ? defaults.Stars : UiColor.Parse(stars));
        return Variant(ToggleVariant.DayNight);
    }

    public FluentToggle OnChange(Action<bool> handler) { OnToggled(handler); return this; }
    public new FluentToggle Variant(ToggleVariant variant) { base.Variant(variant); return this; }
    public new FluentToggle ToggleColors(string on, string off, string? thumb = null)
    {
        base.ToggleColors(on, off, thumb);
        return this;
    }
    public FluentToggle ToggleColors(ThemeColor on, ThemeColor off, ThemeColor? thumb = null)
    {
        SetToggleColors(on, off, thumb);
        return this;
    }
    public new FluentToggle ToggleSize(double width, double height, double? radius = null, double? thumbInset = null)
    {
        base.ToggleSize(width, height, radius, thumbInset);
        return this;
    }
}

public sealed class FluentCheckbox : FluentControl<FluentCheckbox>
{
    internal FluentCheckbox(string id) : base(id) { }
    public FluentCheckbox OnChange(Action<bool?> handler) { OnCheckedChanged(handler); return this; }
}

public sealed class FluentRadio : FluentControl<FluentRadio>
{
    internal FluentRadio(string id) : base(id) { }
    public FluentRadio OnChange(Action<bool> handler) { OnToggled(handler); return this; }
}

public sealed class FluentSlider : FluentControl<FluentSlider>
{
    internal FluentSlider(string id) : base(id) { }
    public FluentSlider OnChange(Action<double> handler) { OnValueChanged(handler); return this; }
}

public sealed class FluentSelection : FluentControl<FluentSelection>
{
    internal FluentSelection(string id) : base(id) { }
    public FluentSelection OnSelect(Action<int> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        SetSelectionHandler(handler);
        return this;
    }
}

public partial class FluentElement
{
    private protected void SetSelectionHandler(Action<int> handler)
    {
        if (_tabs is { } tabs) _tabs = (tabs.Items, tabs.SelectedIndex, handler);
        else if (_radioGroup is { } group) _radioGroup = (group.Labels, group.SelectedIndex, handler);
        else OnValueChanged(index => handler((int)index));
    }
}
