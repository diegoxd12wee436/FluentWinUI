using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;
using static FluentWinUI.Skia.Shape;

namespace Orbita;

// Coordinates are local DIPs. Each plate is a composition a regular Window can mount.
internal static class Laminas
{
    const string Ink = "#171A27", Paper = "#F6F1E6", Red = "#F45330", Blue = "#2638BB";
    const string Night = "#102532", Ice = "#D2E6D5", Sun = "#FFC260";

    static FluentElement Label(string text, int x, int y, int size, string color, TextWeight weight = TextWeight.Normal) =>
        Text(text, size, weight).Color(color).Place(x, y);

    static FluentElement Layer(string color, params ReadOnlySpan<Shape> marks) =>
        Panel().Size(880, 524).Shapes(color, marks).Place(0, 0);

    static FluentElement Face(string paper, string ink, params ReadOnlySpan<Shape> marks) =>
        Panel().Size(176).Bg(paper).Shapes(ink, marks);

    static FluentElement TypeCube() => Cube(176,
        Face(Red, Ink, Shape.Circle(88, 88, 61)),
        Face(Ink, Paper, Arrow(37, 139, 141, 35, 17)),
        Face("#FAC330", Ink, Rectangle(31, 31, 114, 114, 18)),
        Face(Blue, Paper, Rectangle(28, 15, 20, 146), Rectangle(78, 15, 20, 146), Rectangle(128, 15, 20, 146)),
        Face("#FFCA34", Ink, Polygon((18, 146), (88, 21), (158, 146))),
        Face("#87C6B3", Ink, Curve(20, 25, 88, 260, 156, 25, 18)))
        .Rotate(x: 24, y: 33).DragRotate().AutomationName("Girar cubo. Flechas para girar, Inicio para restaurar.");

    public static FluentElement Taller(Action next) => Overlay(
        Layer(Ink, Rectangle(38, 35, 14, 14), Line(38, 72, 842, 72, 1.5),
            Line(38, 452, 842, 452, 1.5), Arrow(791, 115, 838, 91, 3)),
        Layer(Red, Shape.Circle(62, 42, 7)),
        Layer(Blue, Polygon((71,49), (78,34), (85,49))),
        Label("TALLER DE FORMA", 100, 31, 14, Ink, TextWeight.Bold).LetterSpacing(1.8),
        Label("SERIE  01    /    02", 722, 31, 13, Ink, TextWeight.SemiBold),
        Label("Cubo", 34, 103, 88, Ink, TextWeight.Black),
        Label("óptico", 34, 182, 88, Blue, TextWeight.Black),
        Label("Arrastra una cara para girar.", 40, 322, 18, Ink, TextWeight.SemiBold),
        Label("Usa las flechas o pulsa Inicio para volver.", 40, 353, 15, Ink),
        Layer("#DED9CC", Ellipse(620, 402, 139, 16)),
        TypeCube().Place(530, 165),
        Label("VOLUMEN     /     6 CARAS", 39, 478, 13, Ink, TextWeight.Bold).LetterSpacing(1.3),
        Button("Ver paisaje   →", next).Size(162, 40).Round(20).Bg(Ink).Color(Paper).Place(680, 463)
    ).Size(880, 524).Background(Paper).Center();

    public static FluentElement Sierra(Action back) => Overlay(
        Layer("#254858", Line(38, 75, 842, 75), Line(38, 150, 842, 150), Line(38, 225, 842, 225),
            Line(38, 300, 842, 300), Line(530, 75, 530, 325), Line(640, 75, 640, 325), Line(750, 75, 750, 325)),
        Layer(Sun, Shape.Circle(668, 189, 88), Arrow(796, 58, 827, 28, 3)),
        Layer(Night, Rectangle(569, 193, 198, 3), Rectangle(569, 209, 198, 5), Rectangle(569, 225, 198, 8)),
        Layer("#487C81", Polygon((0,335),(131,256),(195,282),(363,176),(404,207),(449,185),(551,254),
            (638,217),(687,257),(811,175),(880,213),(880,434),(0,434))),
        Layer(Ice, Polygon((303,214),(363,176),(404,207),(449,185),(505,223),(446,204),(431,219),
            (411,214),(385,227),(360,199),(334,217))),
        Layer("#245666", Polygon((0,299),(143,367),(245,307),(315,323),(489,242),(555,269),(633,318),
            (769,249),(813,272),(880,235),(880,435),(0,435))),
        Layer("#173C48", Polygon((0,368),(116,333),(236,385),(406,344),(488,372),(640,321),
            (691,335),(880,279),(880,448),(0,448))),
        Layer(Sun, Polyline(3,(72,398),(184,371),(263,379),(346,351),(395,305),(459,291),(493,252)),
            Shape.Circle(72,398,7), Shape.Circle(346,351,7), Shape.Circle(493,252,7)),
        Layer(Night, Shape.Circle(72,398,3), Shape.Circle(346,351,3), Shape.Circle(493,252,3)),
        Label("ATLAS DE ALTURA", 38, 29, 14, Ice, TextWeight.Bold).LetterSpacing(2),
        Label("CORDILLERA    /    02", 578, 30, 13, Ice, TextWeight.SemiBold),
        Label("Sierra", 35, 78, 69, Paper, TextWeight.Black),
        Label("del Sol", 35, 143, 69, Paper, TextWeight.Black),
        Label("PASO NORTE", 512, 248, 12, Paper, TextWeight.Bold).LetterSpacing(1),
        Label("REFUGIO", 311, 367, 12, Paper, TextWeight.Bold).LetterSpacing(1),
        Label("RUTA  07", 39, 472, 14, Sun, TextWeight.Bold),
        Label("Valle bajo   /   Refugio   /   Paso norte", 157, 470, 16, Ice),
        Button("←   Ver cubo", back).Size(162, 40).Round(20).Bg(Sun).Color(Night).Place(680, 463)
    ).Size(880, 524).Bg(Night).Center();
}