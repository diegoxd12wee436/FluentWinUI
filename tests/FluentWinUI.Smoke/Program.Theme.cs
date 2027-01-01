using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void CheckThemeColors()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(240, 60);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        int activations = 0;
        FluentElement.Panel("theme").Grid("60, 60, 60, 60", gap: 0).Background(ThemeColor.Surface)
            .Child(
                FluentElement.Button("accent").Size(52, 40).UseButtonTheme(FluentButtonVariant.Accent)
                    .OnClick(() => activations++),
                FluentElement.Button("custom").Size(52, 40).UseButtonTheme()
                    .Background(ThemeColor.SurfaceRaised).TextColor(ThemeColor.AccentText)
                    .Border(ThemeColor.Border, 2),
                FluentElement.Button("fixed").Size(52, 40).UseButtonTheme()
                    .Background("#452310").TextColor("#FFFFFF").Hover(bg: "#502A10").Border("#654321"),
                FluentElement.Design("hover").Size(52, 40).Hover(ThemeColor.ButtonHover))
            .Apply(scene);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var accent = FindBox(scene, "accent");
        var custom = FindBox(scene, "custom");
        var fixedColor = FindBox(scene, "fixed");
        var (x, y) = Center(accent);

        Draw();
        RequirePixel(accent, scene.Palette[ThemeColor.AccentButton]);
        RequirePixel(custom, scene.Palette[ThemeColor.SurfaceRaised]);
        RequirePixel(fixedColor, UiColor.Parse("#452310"));
        Require(scene.MovePointer(x, y), "The themed button responds to hover.");
        Draw();
        RequirePixel(accent, scene.Palette[ThemeColor.AccentButtonHover]);
        Require(scene.PressPointer(x, y), "The themed button responds to a press.");
        Draw();
        RequirePixel(accent, scene.Palette[ThemeColor.AccentButtonPressed]);

        scene.Palette = FluentPalette.Dark;
        Draw();
        RequirePixel(accent, scene.Palette[ThemeColor.AccentButtonPressed]);
        RequirePixel(custom, scene.Palette[ThemeColor.SurfaceRaised]);
        RequirePixel(fixedColor, UiColor.Parse("#452310"));
        var style = custom.Node.Style.ResolveColors(scene.Palette);
        Require(style.Foreground == scene.Palette[ThemeColor.AccentText] &&
            style.Border == new ElementBorder(scene.Palette[ThemeColor.Border], 2),
            "Foreground and border tokens resolve from the current palette.");
        Require(scene.Pressed == accent.Node && scene.Focused == accent.Node,
            "Changing the palette keeps the mounted button, pointer capture and focus.");
        scene.ReleasePointer(x, y)?.Invoke();
        Require(activations == 1, "Release still activates the original button once.");

        var background = new UiColor(0, 0, 0);
        var text = new UiColor(255, 255, 255);
        var highlight = new UiColor(255, 255, 0);
        var disabled = new UiColor(128, 128, 128);
        var contrastPalette = FluentPalette.CreateHighContrast(background, text, highlight, background, disabled);
        scene.Palette = contrastPalette;
        Draw();
        RequirePixel(accent, highlight);
        RequirePixel(custom, background);
        var contrastStyle = accent.Node.Style.ResolveColors(scene.Palette);
        Require(contrastStyle.Foreground == background && contrastStyle.FocusColor == text &&
            scene.Palette[ThemeColor.TextDisabled] == disabled && scene.Focused == accent.Node,
            "High contrast uses system text, highlight, focus and disabled colors while retaining focus.");

        scene.Palette = FluentPalette.Light;
        Draw();
        RequirePixel(accent, FluentPalette.Light[ThemeColor.AccentButtonHover]);

        (x, y) = Center(FindBox(scene, "hover"));
        scene.MovePointer(x, y);
        Require(scene.Hovered?.Id == "hover", "A hover token participates in hit testing on a plain element.");
        CheckDefaultControlColors(renderer);
        CheckDesignTokens(renderer, contrastPalette);
        CheckSharedVariants(renderer, contrastPalette);
        Console.WriteLine("Semantic colors, theme changes and button states passed.");

        void Draw()
        {
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
        }

        void RequirePixel(LayoutBox box, UiColor color)
        {
            var (centerX, centerY) = Center(box);
            Require(bitmap.GetPixel((int)centerX, (int)centerY) == new SKColor(color.Red, color.Green, color.Blue, color.Alpha),
                $"The fill of {box.Node.Id} matches the current style.");
        }
    }

    private static void CheckSharedVariants(SkiaRenderer renderer, FluentPalette contrastPalette)
    {
        var scene = new RenderScene();
        bool enabled = true;
        FluentElement.Panel("variants").HStack(8).Child(
            FluentElement.Button("standard").Size(64, 40),
            FluentElement.Checkbox("subtle").Size(64, 40).UseButtonTheme(FluentButtonVariant.Subtle),
            FluentElement.Dropdown("outline", ["A", "B"]).Size(64, 40).UseButtonTheme(FluentButtonVariant.Outline),
            FluentElement.Radio("local").Size(64, 40).Border(ThemeColor.Danger, 0)
                .UseButtonTheme(FluentButtonVariant.Outline),
            FluentElement.Button("danger-default").Size(64, 40).UseButtonTheme(FluentButtonVariant.Danger),
            FluentElement.Button("danger").Size(64, 40).Background("#123456")
                .UseButtonTheme(FluentButtonVariant.Danger).Hover("#654321")
                .PressedColor(ThemeColor.DangerButtonPressed).TextColor(ThemeColor.AccentText)
                .BorderRadius(0).Enabled(() => enabled)).Apply(scene);
        using var bitmap = new SKBitmap(448, 56);
        using var canvas = new SKCanvas(bitmap);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var danger = FindBox(scene, "danger");
        var (x, y) = Center(danger);

        foreach (var palette in new[] { FluentPalette.Light, FluentPalette.Dark, contrastPalette })
        {
            scene.Palette = palette;
            Require(Style("standard").Background == palette[ThemeColor.Button] &&
                Style("subtle").Background.Alpha == 0 && !Style("subtle").Border.IsVisible &&
                Style("outline").Background.Alpha == 0 && Style("outline").Border.Color == palette[ThemeColor.Border] &&
                !Style("local").Border.IsVisible, "Named surfaces override theme defaults and accept a local border.");
            Require(Style("danger-default").Background == palette[ThemeColor.DangerButton] &&
                Style("danger-default").Foreground == palette[ThemeColor.OnDanger] &&
                Style("danger-default").HoverBackground == palette[ThemeColor.DangerButtonHover] &&
                Style("danger").Foreground == palette[ThemeColor.AccentText] &&
                Style("danger").FocusColor == palette[ThemeColor.Focus], "Local foreground and themed focus resolve together.");
            CheckPixel((int)x, (int)y, UiColor.Parse("#123456"));
            scene.MovePointer(x, y);
            CheckPixel((int)x, (int)y, UiColor.Parse("#654321"));
            scene.PressPointer(x, y);
            CheckPixel((int)x, (int)y, palette[ThemeColor.DangerButtonPressed]);
            Require(scene.Focused == danger.Node, "Press gives the styled button focus.");
            CheckPixel((int)danger.Bounds.X, (int)y, palette[ThemeColor.DangerButtonPressed]);
            Require(scene.ActivateFocused(FluentKey.Enter, repeat: true), "Keyboard modality restores the focus indicator without repeating activation.");
            CheckPixel((int)danger.Bounds.X, (int)y, palette[ThemeColor.Focus]);
            enabled = false;
            scene.RefreshEnabled();
            CheckPixel((int)x, (int)y, palette[ThemeColor.Button]);
            Require(scene.Focused is null && scene.Pressed is null && scene.Hovered is null &&
                !scene.PressPointer(x, y), "Disabled state wins over the local and variant appearance and blocks input.");
            enabled = true;
            scene.RefreshEnabled();
            scene.LeavePointer();
        }

        ElementStyle Style(string id) => FindBox(scene, id).Node.ResolvePaintStyle(scene.Palette);

        void CheckPixel(int x, int y, UiColor color)
        {
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            Require(bitmap.GetPixel(x, y) == new SKColor(color.Red, color.Green, color.Blue, color.Alpha),
                $"Expected {color} at ({x}, {y}) in the variant state.");
        }
    }

    private static void CheckDesignTokens(SkiaRenderer renderer, FluentPalette contrastPalette)
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        FluentElement.Panel("layout").HStack(Space.S).Padding(Space.M).BorderRadius(Radius.Panel).Child(
            FluentElement.Design("heading").Text("Tokens").Style(Typography.Title).FontSize(18).Size(84, 32),
            FluentElement.Button("action").Text("Abrir").Style(Typography.Body).Size(72, 32)
                .Animate(AnimationCurve.Linear, Motion.Fast)).Apply(scene);
        scene.Arrange(280, 126, renderer);
        var panel = FindBox(scene, "layout");
        var heading = FindBox(scene, "heading");
        var action = FindBox(scene, "action");

        RequireNear(heading.Bounds.X - panel.Bounds.X, Space.M, "Panel padding");
        RequireNear(action.Bounds.X - heading.Bounds.Right, Space.S, "Gap between controls");
        Require(panel.Node.Style.Radius == Radius.Panel && action.Node.Style.Radius == Radius.Control,
            "Corner tokens provide the explicit panel radius and the default control radius.");
        Require(heading.Node.Style.Typography is { Size: 18, Weight: TextWeight.Bold } &&
            action.Node.Style.Typography is { Size: 15, Weight: TextWeight.Normal },
            "Typography roles work with local font overrides.");

        var (x, y) = Center(action);
        scene.MovePointer(x, y);
        clock.Advance(Motion.Fast / 2);
        scene.AdvanceAnimations();
        RequireNear(scene.GetVisualState(action.Node).Hover, .5f, "Half of the fast transition");

        foreach (var role in new[] { ThemeColor.Success, ThemeColor.Warning, ThemeColor.Danger, ThemeColor.Muted })
        {
            Require(FluentPalette.Light[role] != FluentPalette.Dark[role] && contrastPalette[role] == contrastPalette[ThemeColor.Text],
                $"{role} follows the current palette and uses system text in high contrast.");
        }
        byte scrimAlpha = FluentPalette.Light[ThemeColor.Scrim].Alpha;
        Require(scrimAlpha is > 0 and < 255 &&
            contrastPalette[ThemeColor.Scrim] == (contrastPalette[ThemeColor.Surface] with { Alpha = scrimAlpha }),
            "The scrim is translucent and follows the system background in high contrast.");
    }

    private static void CheckDefaultControlColors(SkiaRenderer renderer)
    {
        var scene = new RenderScene();
        FluentElement.Panel("controls").Grid("100, 100, 100, 100", gap: 0).Child(
            FluentElement.Button("button").Size(96, 40),
            FluentElement.Card("card").Size(96, 40),
            FluentElement.Toggle("switch", true).Size(96, 40),
            FluentElement.Slider("slider", 0, 100, 5, 50).Size(96, 40)).Apply(scene);
        using var bitmap = new SKBitmap(448, 88);
        using var canvas = new SKCanvas(bitmap);
        scene.Arrange(bitmap.Width, bitmap.Height, renderer);
        var button = FindBox(scene, "button");
        var card = FindBox(scene, "card");
        var toggle = FindBox(scene, "switch");
        var slider = FindBox(scene, "slider");

        foreach (var palette in new[] { FluentPalette.Light, FluentPalette.Dark })
        {
            scene.Palette = palette;
            scene.SetHardwareCardsEnabled(false);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
            CheckPixel(card, 32, ThemeColor.SurfaceRaised, yOffset: 8);

            scene.SetHardwareCardsEnabled(true);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);

            var buttonStyle = button.Node.Style.ResolveColors(palette);
            Require(buttonStyle.Foreground == palette[ThemeColor.Text] &&
                buttonStyle.HoverBackground == palette[ThemeColor.ButtonHover] &&
                buttonStyle.PressedBackground == palette[ThemeColor.ButtonPressed] &&
                buttonStyle.FocusColor == palette[ThemeColor.Focus], "An unstyled button follows the standard variant.");
            CheckPixel(button, 32, ThemeColor.Button);
            CheckPixel(card, 32, ThemeColor.SurfaceRaised, yOffset: 8);
            CheckPixel(toggle, toggle.Bounds.Width - 31, ThemeColor.AccentButton);
            CheckPixel(slider, 25, ThemeColor.AccentButton);
            CheckPixel(slider, 70, ThemeColor.SecondaryText);
            Require(toggle.Node.Control?.IsChecked == true && slider.Node.Control?.Value == 50,
                "Switch and slider values survive the theme change.");
        }

        void CheckPixel(LayoutBox box, float offset, ThemeColor token, float? yOffset = null)
        {
            var color = scene.Palette[token];
            var actual = bitmap.GetPixel((int)(box.Bounds.X + offset), (int)(box.Bounds.Y + (yOffset ?? box.Bounds.Height / 2)));
            var expected = new SKColor(color.Red, color.Green, color.Blue, color.Alpha);
            Require(actual == expected, $"{box.Node.Id} uses {token}: expected {expected}, got {actual} at {box.Bounds}.");
        }
    }
}
