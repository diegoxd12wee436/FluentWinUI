namespace FluentWinUI.Core;

/// <summary>Opt-in, canonical authoring factories. Import this class instead of mixing the two legacy static imports.
/// Builders, rendering, events and mounted nodes are the same as FluentElement and UI.</summary>
public static partial class Fluent
{
    public const Align Start = Align.Start;
    public const Align Center = Align.Center;
    public const Align End = Align.End;
    public const Align Stretch = Align.Stretch;

    public static FluentElement Panel(string? id = null) =>
        (id is null ? FluentElement.Panel() : FluentElement.Panel(id)).WithCompactDefaults();

    /// <summary>A semantic card renderable in both Raster and GPU. The legacy FluentElement.Card is the explicit GPU-card factory.</summary>
    public static FluentElement Card(string? id = null) =>
        FluentElement.CreateCard(Panel(id), gpuCard: false).WithCompactDefaults(card: true);

    /// <summary>The first string is a visible label; id defaults to the label.</summary>
    public static FluentElement Button(string text, string? id = null) =>
        UI.Button(text, id).WithCompactDefaults().Cursor(CursorKind.Hand);

    public static FluentElement Button(string text, Action click, string? id = null) =>
        FluentElement.Button(text, click, id).WithCompactDefaults().Cursor(CursorKind.Hand);

    public static FluentElement Button(string text, Func<Task> click, string? id = null) =>
        FluentElement.Button(text, click, id).WithCompactDefaults().Cursor(CursorKind.Hand);

    public static FluentElement Button(State<string> text, Action click, string id) =>
        FluentElement.Button(id).Text(text).OnClick(click).WithCompactDefaults().Cursor(CursorKind.Hand);

    /// <summary>Text measures its font naturally. Supply height only when the design needs a fixed height.</summary>
    public static FluentElement Text(string text, double? size = null, TextWeight? weight = null,
        ColorRef? color = null, double? height = null, bool wrap = false, string? id = null) =>
        UI.Text(text, id).WithCompactText(size, weight, color, height, wrap);

    public static FluentElement Text(State<string> text, double? size = null, TextWeight? weight = null,
        ColorRef? color = null, double? height = null, bool wrap = false, string? id = null) =>
        UI.Text(text, id).WithCompactText(size, weight, color, height, wrap);

    public static FluentElement Text(Func<string> text, double? size = null, TextWeight? weight = null,
        ColorRef? color = null, double? height = null, bool wrap = false, string? id = null) =>
        UI.Text(text, id).WithCompactText(size, weight, color, height, wrap);

    public static FluentElement Title(string text, string? id = null) =>
        UI.Title(text, id).WithCompactText(null, null, null, null, false);

    public static FluentElement Subtitle(string text, string? id = null) =>
        UI.Subtitle(text, id).WithCompactText(null, null, null, null, false);

    public static FluentElement Caption(string text, string? id = null) =>
        UI.Caption(text, id).WithCompactText(null, null, null, null, false);

    public static FluentElement VStack(params ReadOnlySpan<FluentElement> children) =>
        UI.VStack(children).WithCompactDefaults();
    public static FluentElement VStack(string id, params ReadOnlySpan<FluentElement> children) =>
        UI.VStack(id, children).WithCompactDefaults();
    public static FluentElement VStack(double gap, params ReadOnlySpan<FluentElement> children) =>
        UI.VStack(gap, children).WithCompactDefaults();
    public static FluentElement VStack(string id, double gap, params ReadOnlySpan<FluentElement> children) =>
        UI.VStack(id, gap, children).WithCompactDefaults();

    public static FluentElement HStack(params ReadOnlySpan<FluentElement> children) =>
        UI.HStack(children).WithCompactDefaults();
    public static FluentElement HStack(string id, params ReadOnlySpan<FluentElement> children) =>
        UI.HStack(id, children).WithCompactDefaults();
    public static FluentElement HStack(double gap, params ReadOnlySpan<FluentElement> children) =>
        UI.HStack(gap, children).WithCompactDefaults();
    public static FluentElement HStack(string id, double gap, params ReadOnlySpan<FluentElement> children) =>
        UI.HStack(id, gap, children).WithCompactDefaults();

    public static FluentElement Overlay(params ReadOnlySpan<FluentElement> children) =>
        Panel().Overlay().Child(children);
    public static FluentElement Overlay(string id, params ReadOnlySpan<FluentElement> children) =>
        Panel(id).Overlay().Child(children);

    public static FluentElement Spacer(string? id = null) =>
        (id is null ? FluentElement.Spacer() : FluentElement.Spacer(id)).WithCompactDefaults();

    public static FluentElement Image(string path, ImageFit fit = ImageFit.Cover, string? id = null) =>
        UI.Image(path, fit, id).WithCompactDefaults();

    /// <summary>Displays a real local image/SVG as a standalone square icon.</summary>
    public static FluentElement Icon(string path, double size = 16, string? id = null) =>
        Image(path, ImageFit.Contain, id).Size(size);

    public static FluentElement Cube(double size, params ReadOnlySpan<FluentElement> faces) =>
        UI.Cube(size, faces).WithCompactDefaults();

    private static T CompactControl<T>(T element) where T : FluentElement
    {
        element.WithCompactDefaults();
        return element;
    }

    public static FluentTextBox TextBox(string id, string label) => CompactControl(FluentElement.TextBox(id, label));
    public static FluentToggle Toggle(string id, bool isOn = false) => CompactControl(FluentElement.Toggle(id, isOn));
    public static FluentCheckbox Checkbox(string text, string? id = null, bool? isChecked = false, bool isThreeState = false) =>
        CompactControl(UI.Checkbox(text, id, isChecked, isThreeState));
    public static FluentRadio Radio(string id, bool isSelected = false) => CompactControl(FluentElement.Radio(id, isSelected));
    public static FluentSelection RadioGroup(string id, ReadOnlySpan<string> labels, int selectedIndex = 0,
        Action<int>? selectionChanged = null) => CompactControl(FluentElement.RadioGroup(id, labels, selectedIndex, selectionChanged));
    public static FluentSelection Dropdown(string id, ReadOnlySpan<string> items, int selectedIndex = 0,
        Action<int>? selectionChanged = null) => CompactControl(FluentElement.Dropdown(id, items, selectedIndex, selectionChanged));
    public static FluentSelection Tabs(string id, ReadOnlySpan<FluentTab> items, int selectedIndex = 0,
        Action<int>? selectionChanged = null) => CompactControl(FluentElement.Tabs(id, items, selectedIndex, selectionChanged));
    public static FluentSlider Slider(string id, double minimum, double maximum, double step, double value) =>
        CompactControl(FluentElement.Slider(id, minimum, maximum, step, value));
    public static FluentSlider ValueSlider(string id, double value, double min = 0, double max = 100, double step = 1) =>
        CompactControl(FluentElement.ValueSlider(id, value, min, max, step));

    public static FluentElement ProgressBar(string id, double? value = null) => FluentElement.ProgressBar(id, value).WithCompactDefaults();
    public static FluentElement ProgressBar(string id, Func<double?> value) => FluentElement.ProgressBar(id, value).WithCompactDefaults();
    public static FluentElement ProgressRing(string id, double? value = null) => FluentElement.ProgressRing(id, value).WithCompactDefaults();
    public static FluentElement ProgressRing(string id, Func<double?> value) => FluentElement.ProgressRing(id, value).WithCompactDefaults();

    public static FluentElement VirtualList(string id, int itemCount, double itemHeight, Func<int, FluentElement> createItem) =>
        FluentElement.VirtualList(id, itemCount, itemHeight, createItem).WithCompactDefaults();
    public static FluentElement VirtualTextList(string id, int itemCount, double itemHeight, Func<int, string> label,
        FluentElement row, FluentElement? alternate = null, Action<int>? onClick = null, bool cachePixels = false) =>
        FluentElement.VirtualTextList(id, itemCount, itemHeight, label, row, alternate, onClick, cachePixels).WithCompactDefaults();
    public static FluentElement TextList(string id, int count, double height, Func<int, string> label,
        FluentElement row, FluentElement? alternate = null, Action<int>? onClick = null) =>
        FluentElement.TextList(id, count, height, label, row, alternate, onClick).WithCompactDefaults();
    public static FluentElement TextRows(string id, IEnumerable<string> items, double height) =>
        FluentElement.TextRows(id, items, height).WithCompactDefaults();
    public static FluentElement List<T, TKey>(string id, IEnumerable<T> items, Func<T, FluentElement> row,
        double height, Func<T, TKey> key) where TKey : notnull =>
        FluentElement.List(id, items, row, height, key).WithCompactDefaults();
}
