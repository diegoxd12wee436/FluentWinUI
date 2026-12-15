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
}
