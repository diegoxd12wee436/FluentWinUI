namespace FluentWinUI.Core;

/// <summary>Factories for static layouts. Pass a stable ID for items that can move.</summary>
public static class UI
{
    /// <summary>Six outward faces in front, right, back, left, top, bottom order.</summary>
    public static FluentElement Cube(double size, params ReadOnlySpan<FluentElement> faces)
    {
        FluentNumber.Positive(size,nameof(size));
        if (faces.Length is not (0 or 6)) throw new ArgumentException("Supply zero or six faces.",nameof(faces));
        var cube = FluentElement.Panel().Size(size,size).Overlay().AsVolume();
        for (int i = 0; i < 6; i++)
        {
            var side = FluentElement.Panel().Size(size,size).AsVolume(size/2)
                .Rotate(i == 4 ? 90 : i == 5 ? -90 : 0, i < 4 ? 90*i : 0);
            if (faces.IsEmpty)
                side.Background(i switch { 0 => "#3174C6", 1 => "#225289", 2 => "#406698",
                    3 => "#233F70", 4 => "#80BAF2", _ => "#143668" });
            else side.Child(faces[i]);
            cube.Child(side);
        }
        return cube;
    }

    /// <summary>Use Button(text: "Save") or UI.Button("Save") for a visible label without an action.
    /// The by-value FluentElement.Button(id) remains preferred for positional legacy calls.</summary>
    public static FluentElement Button(in string text, string? id = null) =>
        FluentElement.Button(id ?? text).Text(text);

    /// <summary>Creates a checkbox with a visible label and uses the label as its ID.</summary>
    public static FluentCheckbox Checkbox(string text) => Checkbox(text, id: text);

    /// <summary>Creates a labeled checkbox. Use an explicit ID for repeated or translated labels.</summary>
    // With both static imports, C# prefers the legacy by-value ID overload for named state arguments.
    public static FluentCheckbox Checkbox(in string text, string? id = null, bool? isChecked = false, bool isThreeState = false) =>
        FluentElement.Checkbox(id ?? text, isChecked, isThreeState).Text(text);

    /// <summary>Creates body text. The ID defaults to the sibling position.</summary>
    public static FluentElement Text(string text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Body);

    public static FluentElement Text(Func<string> text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Body);

    public static FluentElement Text(State<string> text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Body);

    /// <summary>Creates a title using the title typography role.</summary>
    public static FluentElement Title(string text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Title);

    public static FluentElement Subtitle(string text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Subtitle);

    /// <summary>Creates a caption using the caption typography role.</summary>
    public static FluentElement Caption(string text, string? id = null) =>
        Label(id).Text(text).Style(Typography.Caption);

    /// <summary>Displays a local image. Use Size or Height when the layout provides no height.</summary>
    public static FluentElement Image(string path, ImageFit fit = ImageFit.Cover, string? id = null) =>
        Element(id).ImageFile(path, fit);

    /// <summary>Stacks the supplied children vertically. Use Gap to adjust their spacing.</summary>
    public static FluentElement VStack(params ReadOnlySpan<FluentElement> children) =>
        new FluentElement().VStack().Child(children);

    /// <summary>Creates a vertical stack with a stable ID and its children in declaration order.</summary>
    public static FluentElement VStack(string id, params ReadOnlySpan<FluentElement> children) =>
        FluentElement.Panel(id).VStack().Child(children);

    /// <summary>Stacks the supplied children horizontally. Use Gap to adjust their spacing.</summary>
    public static FluentElement HStack(params ReadOnlySpan<FluentElement> children) =>
        new FluentElement().HStack().Child(children);

    /// <summary>Creates a horizontal stack with a stable ID and its children in declaration order.</summary>
    public static FluentElement HStack(string id, params ReadOnlySpan<FluentElement> children) =>
        FluentElement.Panel(id).HStack().Child(children);

    /// <summary>Sets the gap next to the stack opening, preserving the legacy stack layout.</summary>
    public static FluentElement VStack(double gap, params ReadOnlySpan<FluentElement> children) =>
        new FluentElement().VStack(gap).Child(children);

    public static FluentElement VStack(string id, double gap, params ReadOnlySpan<FluentElement> children) =>
        FluentElement.Panel(id).VStack(gap).Child(children);

    public static FluentElement HStack(double gap, params ReadOnlySpan<FluentElement> children) =>
        new FluentElement().HStack(gap).Child(children);

    public static FluentElement HStack(string id, double gap, params ReadOnlySpan<FluentElement> children) =>
        FluentElement.Panel(id).HStack(gap).Child(children);

    private static FluentElement Element(string? id) =>
        id is null ? new FluentElement() : FluentElement.Panel(id);

    private static FluentElement Label(string? id)
    {
        var element = Element(id);
        element.IsSemanticText = true;
        return element;
    }
}
