using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckCompactText()
    {
        using var renderer = new SkiaRenderer();
        var scene = new RenderScene();
        var label = new State<string>("a");
        int clicks = 0;
        Fluent.VStack("root", gap: 0,
            Fluent.Text("legacy compare", size: 10, color: ThemeColor.Muted, id: "natural").Pad(2),
            UI.Text("legacy compare", "legacy").Font(10).Padding(2),
            Fluent.Text("explicit", size: 10, height: 18, id: "explicit"),
            Fluent.Text(label, size: 12, wrap: true, id: "bound").Width(60),
            Fluent.Button("Save", () => clicks++, id: "button"),
            Fluent.Checkbox("Keep", id: "checkbox").Pad(2).Align(Fluent.Center, Fluent.Start),
            Fluent.Caption("Caption", "caption")).Apply(scene);
        scene.Arrange(320, 240, renderer);
        var natural = FindBox(scene, "natural");
        var legacy = FindBox(scene, "legacy");
        Require(natural.Bounds.Height < legacy.Bounds.Height &&
            Math.Abs(natural.Bounds.Height - renderer.MeasureText("legacy compare", natural.Node.Style.Typography).Height - 4) < .01,
            "Compact label uses measured font height plus padding, while legacy min remains.");
        RequireNear(legacy.Bounds.Height, 36, "Legacy label retains 32 DIP minimum");
        RequireNear(FindBox(scene, "explicit").Bounds.Height, 18, "Explicit compact height is preserved");
        Require(FindBox(scene, "caption").Bounds.Height < 32, "Compact caption is intrinsic.");
        var first = FindBox(scene, "bound").Bounds.Height;
        label.Value = "a longer label with many words to wrap";
        scene.Arrange(320, 240, renderer);
        Require(FindBox(scene, "bound").Bounds.Height > first, "State-bound compact wrap remeasures on update.");
        var button = FindBox(scene, "button");
        Require(button.Bounds.Height >= 44 && button.Node.DisplayText == "Save", "Semantic Button still has label and target height.");
        var (x, y) = Center(button);
        Require(scene.PressPointer(x, y), "Compact button captures pointer.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(clicks == 1 && scene.Focused == button.Node && scene.VisibleFocus is null,
            "Compact button activates, retains logical focus, hides keyboard cue on mouse.");
        Require(scene.MoveFocus(false) && scene.VisibleFocus is not null, "Keyboard focus cue remains available.");
        Require(FindBox(scene, "checkbox").Bounds.Height >= 44, "Typed checkbox style preserves touch height.");

        // All three gap overload forms + legacy stack: exact spacing.
        foreach (var tree in new[] {
            Fluent.HStack(gap: 9, Fluent.Panel("left").Size(20,20), Fluent.Panel("right").Size(20,20)),
            Fluent.HStack("row", gap: 9, Fluent.Panel("left").Size(20,20), Fluent.Panel("right").Size(20,20)),
            UI.HStack(id: "row", gap: 9, FluentElement.Panel("left").Size(20,20), FluentElement.Panel("right").Size(20,20)),
            UI.HStack(FluentElement.Panel("left").Size(20,20), FluentElement.Panel("right").Size(20,20)).Gap(9)
        })
        {
            var layout = new RenderScene();
            tree.Apply(layout);
            layout.Arrange(200, 70, renderer);
            RequireNear(FindBox(layout, "right").Bounds.X - FindBox(layout, "left").Bounds.Right, 9, "Stack gap placement");
        }

        // Explicit text size/height/literal color must match legacy pixels, not just box size.
        foreach (float dpi in new[] { 1f, 1.25f, 2f })
        {
            var oldScene = new RenderScene();
            var newScene = new RenderScene();
            UI.Text("Aurora", "label").Height(18).Font(11, TextWeight.Bold).Color("#FFFFFF").Apply(oldScene);
            Fluent.Text("Aurora", 11, TextWeight.Bold, "#FFFFFF", height:18, id:"label").Apply(newScene);
            oldScene.Arrange(120, 50, renderer);
            newScene.Arrange(120, 50, renderer);
            using var a = new SKBitmap((int)(120*dpi),(int)(50*dpi));
            using var b = new SKBitmap(a.Width,a.Height);
            using var ca = new SKCanvas(a); using var cb = new SKCanvas(b);
            ca.Clear(SKColors.Black); cb.Clear(SKColors.Black);
            ca.Scale(dpi); cb.Scale(dpi);
            renderer.Draw(ca, oldScene); renderer.Draw(cb, newScene);
            Require(a.GetPixelSpan().SequenceEqual(b.GetPixelSpan()), $"Compact explicit text pixel parity {dpi}.");
        }

        var high = FluentPalette.CreateHighContrast(new(0,0,0), new(255,255,255), new(255,255,0),
            new(0,0,0), new(100,100,100));
        var custom = FluentPalette.Dark.With(ThemeColor.Muted,"#A3B0C8")
            .With(ThemeColor.SurfaceRaised, new UiColor(42,53,75));
        Require(custom[ThemeColor.Muted] == UiColor.Parse("#A3B0C8") &&
            custom[ThemeColor.SurfaceRaised] == new UiColor(42,53,75) &&
            FluentPalette.Dark[ThemeColor.Muted] != custom[ThemeColor.Muted],
            "Custom palette overrides compose without mutating global defaults.");
        Throws<InvalidOperationException>(() => high.With(ThemeColor.Text, "#ABCDEF"));
        Throws<ArgumentOutOfRangeException>(() => FluentPalette.Light.With((ThemeColor)(-1), "#ABCDEF"));

        var glass = new RenderScene();
        Fluent.VStack(gap:4,
            Fluent.Card("themed").Size(90,44).Glass(),
            Fluent.Panel("blur").Size(90,44).Glass(20),
            Fluent.Card("literal").Size(90,44).Glass(20,"#80506078"),
            Fluent.Card("explicit-fill").Size(90,44).Bg(ThemeColor.SurfaceRaised).Glass(),
            FluentElement.Panel("legacy-glass").Size(90,44).Glass(),
            FluentElement.Panel("legacy-exact").Size(90,44).Glass(16,"#662C4354")).Apply(glass);
        glass.Arrange(120,300,renderer);
        var themed = FindBox(glass, "themed").Node.Style;
        Require(themed.ResolveColors(custom).Background.Alpha == 0, "Compact card's implicit opaque fill does not hide glass.");
        Require(FindBox(glass, "explicit-fill").Node.Style.ResolveColors(custom).Background == custom[ThemeColor.SurfaceRaised],
            "Explicit fill is never removed by Glass.");
        Require(themed.ResolveColors(FluentPalette.Light).Backdrop.Tint != themed.ResolveColors(custom).Backdrop.Tint,
            "Themed glass updates color with palette.");
        var hc = themed.ResolveColors(high).Backdrop;
        Require(!hc.HasBlur && hc.Tint == (high[ThemeColor.SurfaceRaised] with { Alpha = 255 }),
            "High contrast themed glass is solid and without blur.");
        RequireNear(FindBox(glass, "blur").Node.Style.ResolveColors(custom).Backdrop.BlurAmount, 20, "Explicit blur in theme material");
        Require(FindBox(glass, "literal").Node.Style.ResolveColors(custom).Backdrop.Tint == UiColor.Parse("#80506078"),
            "Explicit glass tint survives palette changes.");
        Require(FindBox(glass, "legacy-glass").Node.Style == FindBox(glass, "legacy-exact").Node.Style,
            "Legacy Glass() retains old literal material.");
        Require(FindBox(glass, "legacy-glass").Node.Style.ResolveColors(high).Backdrop.HasBlur,
            "Existing explicit/legacy effects are not silently changed.");
        using var bitmap = new SKBitmap(120,300);
        using var canvas = new SKCanvas(bitmap);
        foreach (var palette in new[] { FluentPalette.Light, custom, high })
        {
            glass.Palette=palette;
            canvas.Clear(SKColors.White);
            renderer.Draw(canvas,glass);
        }

#pragma warning disable FW0006 // Deliberately do not mount invalid builders in these runtime exception tests.
        double zero = 0, invalid = double.NaN, negative = -1;
        Throws<ArgumentOutOfRangeException>(()=> { _ = Fluent.Text("bad", size:zero); });
        Throws<ArgumentOutOfRangeException>(()=> { _ = Fluent.Text("bad", size:invalid); });
        Throws<ArgumentOutOfRangeException>(()=> { _ = Fluent.Text("bad", height:negative); });
        Throws<FormatException>(()=> { string bad = "bad"; _ = Fluent.Text("bad", color:bad); });
        Throws<ArgumentOutOfRangeException>(()=> { _ = Fluent.HStack(gap:invalid); });
        Throws<ArgumentOutOfRangeException>(()=> { _ = Fluent.Panel().Align(Fluent.Center, (Align)999); });

#pragma warning restore FW0006

        using var warmImage = new SKBitmap(320,240);
        using var warmCanvas = new SKCanvas(warmImage);
        for(int i=0;i<20;i++) renderer.Draw(warmCanvas,scene);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<128;i++) renderer.Draw(warmCanvas,scene);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        Require(bytes==0,$"Compact text/button/layout warm allocation expected 0; got {bytes}.");
        Console.WriteLine($"Compact text: intrinsic + legacy + exact text pixels (3 DPI), state/wrap, gap overloads, input, palette/Glass modes; {bytes} B/128 hot draws.");

        static void Throws<T>(Action action) where T:Exception
        {
            try { action(); }
            catch(T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }
    }
}
