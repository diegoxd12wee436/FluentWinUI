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
        scene.Palette = FluentPalette.CreateHighContrast(background, text, highlight, background, disabled);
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
