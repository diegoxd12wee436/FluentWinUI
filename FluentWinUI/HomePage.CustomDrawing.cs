using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI;

public sealed partial class HomePage
{
    private float _diamondPosition = .32f;

    private FluentElement BuildCustomDrawing()
    {
        const float radius = 15;
        float grabOffset = 0;
        bool dragging = false;

        return Panel("custom-drawing-example").VStack(4).Child(
            Panel("drawing-title").Text("Dibujo propio · arrastra el rombo").Height(26)
                .Font(15, TextWeight.SemiBold).Color(ThemeColor.Text),
            Panel("diamond-track").Height(108).Background(ThemeColor.SurfaceInset)
                .Border(ThemeColor.Border).BorderRadius(8).Cursor(CursorKind.ResizeEW)
                .DrawShapes(DrawDiamond).HitTest(HitDiamond).OnPointer(MoveDiamond));

        void DrawDiamond(ShapeDrawingContext draw)
        {
            var (start, end) = Track(draw.Width);
            float x = CenterX(draw.Width);
            float y = draw.Height / 2;
            draw.Line(start, y, end, y, "#365164", 2);
            for (int tick = 0; tick <= 4; tick++)
            {
                float tickX = start + (end - start) * tick / 4;
                draw.Line(tickX, y - 6, tickX, y + 6, "#365164", 2);
            }

            string fill = draw.IsPressed ? "#FFFFFF" : draw.IsHovered ? "#CBEAF8" : "#6BA9CC";
            draw.Line(start, y, x, y, "#6BA9CC", 2)
                .Polygon(fill, (x, y - radius), (x + radius, y), (x, y + radius), (x - radius, y))
                .Circle(x, y, 3, "#142337");
        }

        bool HitDiamond(ElementPointerPosition point) =>
            Math.Abs(point.X - CenterX(point.Width)) + Math.Abs(point.Y - point.Height / 2) <= radius;

        void MoveDiamond(ElementPointerEvent input)
        {
            var point = input.Position;
            switch (input.Kind)
            {
                case ElementPointerEventKind.Pressed:
                    grabOffset = point.X - CenterX(point.Width);
                    dragging = true;
                    break;
                case ElementPointerEventKind.Moved when dragging:
                case ElementPointerEventKind.Released when dragging:
                    var (start, end) = Track(point.Width);
                    if (end > start)
                        _diamondPosition = Math.Clamp((point.X - grabOffset - start) / (end - start), 0, 1);
                    dragging = input.Kind == ElementPointerEventKind.Moved;
                    break;
                case ElementPointerEventKind.Canceled:
                    dragging = false;
                    break;
            }
        }

        float CenterX(float width)
        {
            var (start, end) = Track(width);
            return start + (end - start) * _diamondPosition;
        }

        static (float Start, float End) Track(float width)
        {
            float inset = Math.Min(24, width / 2);
            return (inset, width - inset);
        }
    }
}
