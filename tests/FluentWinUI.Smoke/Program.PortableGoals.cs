using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static void TestPortableGoals()
    {
        TestDepthAndOpacity();
        TestIndependentPlaneClocks();
        TestProjectedRowSlots();
        TestRowRecompositionCache();
        TestShapeAssets();
        TestCubeFaces();
        TestNearPlaneDamage();
    }

    private static void TestDepthAndOpacity()
    {
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(560, 420);
        using var canvas = new SKCanvas(image);
        var scene = new RenderScene(new TestClock());
        int target = 0;

        void Arrange(FluentElement root)
        {
            scene.Mount(root);
            scene.Arrange(image.Width, image.Height, renderer);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas, scene);
        }

        // The ordinary overlay itself supplies the camera; users should not
        // have to write a dummy .Rotate(y: 0) to order their layers.
        Arrange(Panel("layers").Size(180, 120).Overlay().Child(
            Panel("near").Size(120, 90).Background("#FF0000").Depth(40).OnClick(() => target = 1),
            Panel("far").Size(120, 90).Background("#0000FF").Depth(-30).OnClick(() => target = 2)));
        var near = scene.Boxes[1];
        Require(near.Node.TryProject(near.Bounds.X + near.Bounds.Width / 2,
            near.Bounds.Y + near.Bounds.Height / 2, out float x, out float y), "depth center");
        scene.PressPointer(x, y);
        scene.ReleasePointer(x, y)?.Invoke();
        Require(target == 1 && image.GetPixel((int)x, (int)y) == SKColors.Red,
            "depth without parent rotation: near wins paint and hit");
        Require(ReferenceEquals(scene.Boxes[1].Node, near.Node) &&
            scene.Boxes[1].Node.Geometry!.Camera == scene.Boxes[2].Node.Geometry!.Camera,
            "a shared camera without changing layout order");

        foreach (var (projected, opacity, rounded, px, py, expected) in new[]
        {
            (true, 1d, false, 36f, 36f, 0), // ordinary opaque covers projected
            (false, 1d, false, 36f, 36f, 1), // legacy 2D pass-through
            (true, .5d, false, 36f, 36f, 1), // translucent may pass through
            (true, 1d, true, 1f, 1f, 1) // rounded transparent corner
        })
        {
            target = 0;
            var low = Panel("low").Size(140, 80).Background("#FF0000").OnClick(() => target++);
            if (projected) low.Rotate(y: 0);
            Arrange(Panel("cover").Size(160, 100).Overlay().Child(low,
                Panel("high").Size(100, 60).Background("#0000FF").Opacity(opacity)
                    .BorderRadius(rounded ? 60 : 0)));
            scene.PressPointer(px, py);
            scene.ReleasePointer(px, py)?.Invoke();
            Require(target == expected, $"sibling coverage {projected}/{opacity}/{rounded}");
        }
        target = 0;
        Arrange(Panel("dynamic-cover").Size(160,100).Overlay().Child(
            Panel("lower").Size(140,80).Rotate(y:0).Background("#FF0000").OnClick(() => target++),
            Panel("group").Size(100,60).Opacity(() => .5)
                .Child(Panel("opaque-child").Size(100,60).Background("#0000FF"))));
        scene.PressPointer(36,36);
        scene.ReleasePointer(36,36)?.Invoke();
        Require(target == 1, "dynamic ancestor opacity is not certified opaque");
        Console.WriteLine("Portable depth shared camera and sibling opacity passed.");
    }

    private static void TestIndependentPlaneClocks()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(400,300);
        using var canvas = new SKCanvas(image);
        scene.Mount(Panel("flip-depth").Size(180,120).Overlay()
            .Child(Panel("front").Size(100,80).Depth(30))
            .Back(Panel("back").Size(100,80)).FlipOnClick());
        scene.Arrange(400,300,renderer);
        Require(scene.Boxes[1].Node.Geometry!.Depth == 30, "flip alone does not suppress fixed depth");

        double first = -1, second = -1;
        scene.Mount(Panel("stagger-drawing").Size(180,120).Overlay().Stagger(200).Child(
            Panel("a").Size(80,50).Animate(1).Shapes(d => first = d.ElapsedSeconds),
            Panel("static").Size(80,50).Rotate(y:0),
            Panel("b").Size(80,50).Animate(1).Shapes(d => second = d.ElapsedSeconds)));
        scene.Arrange(400,300,renderer);
        renderer.Draw(canvas,scene);
        clock.Advance(100);
        renderer.Draw(canvas,scene);
        Require(first == .1 && second == 0, "stagger includes animated Draw/Shapes but not static Rotate");
        clock.Advance(200);
        renderer.Draw(canvas,scene);
        Require(first == .3 && second == .1, "one scene clock with staggered drawing starts");
        Console.WriteLine("Portable independent flip depth, staggered shape clocks and static siblings passed.");
    }

    private static void TestProjectedRowSlots()
    {
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(560, 420);
        using var canvas = new SKCanvas(image);
        var scene = new RenderScene();
        scene.Mount(VirtualList("list", 1000, 40, i =>
            Panel($"row-{i}").Size(150, 40).Child(Panel("overflow").Size(150, 80)
                .Background(i == 0 ? "#FF0000" : "#00000000").OnClick(() => { })))
            .Size(200, 160).Rotate(y: 30));
        scene.Arrange(image.Width, image.Height, renderer);
        canvas.Clear(SKColors.Transparent);
        renderer.Draw(canvas, scene);
        var row = scene.Boxes[1].Bounds;
        var child = scene.Boxes[2].Node;
        Require(child.TryProject(row.X + 35, row.Y + 45, out float x, out float y), "project overflow test point");
        Require(!child.ContainsProjected(x, y) && image.GetPixel((int)x, (int)y).Alpha == 0,
            $"overflow must be clipped to the virtual row's own slot, in list coordinates; hit={child.ContainsProjected(x,y)} pixel={image.GetPixel((int)x,(int)y)}");
        Require(child.TryProject(row.X + 35, row.Y + 20, out x, out y) &&
            child.ContainsProjected(x, y) && image.GetPixel((int)x, (int)y) == SKColors.Red,
            "clipping must not discard visible row content");
        scene.ScrollTo(scene.Boxes[0].Node, 4000);
        scene.Arrange(image.Width, image.Height, renderer);
        Require(scene.Boxes.Length < 30, "virtual projection keeps realization bounded");
        Console.WriteLine("Portable virtual row clip: paint, hit, and bounded realization passed.");
    }

    private static void TestRowRecompositionCache()
    {
        using var renderer = new SkiaRenderer();
        using var target = SKSurface.Create(new SKImageInfo(560,420));
        var measure = new RowMeasurer(renderer);
        var scene = new RenderScene();
        FluentElement Rows(string bg = "#FFFFFF", int height = 38, string prefix = "Row") =>
            VirtualTextList("rows", 100, height, i => $"{prefix} {i}",
                Button("row").Background(bg).Font("Segoe UI", 15).TextAlign(TextAlignment.Left),
                cachePixels: true).Height(180);

        void Draw(FluentElement list)
        {
            scene.Mount(list);
            measure.Calls = 0;
            scene.Arrange(560, 420, measure);
            target.Canvas.Clear(SKColors.Transparent);
            renderer.Draw(target.Canvas, scene);
        }

        Draw(Rows());
        var oldRow = scene.Boxes[1].Node;
        Require(measure.Calls > 0, "first row measurement");
        Draw(Rows());
        Require(scene.Boxes[1].Node != oldRow && renderer.ReusedRows > 0 && measure.Calls == 0,
            "equivalent recomposition reuses geometry/pixels without reusing mounted identity");
        int reused = renderer.ReusedRows;

        Draw(Rows("#FF0000"));
        using var pixels = target.PeekPixels();
        var box = scene.Boxes[1].Bounds;
        Require(pixels.GetPixelColor((int)(box.X + box.Width/2), (int)(box.Y + 5)) == SKColors.Red,
            "new visual style invalidates reused row pixels");
        Draw(Rows(height: 24));
        Require(measure.Calls > 0 && scene.Boxes[1].Bounds.Height == 24, "new row height invalidates measurement");
        Draw(Rows(height: 24, prefix: "New"));
        Require(measure.Calls > 0 && scene.Boxes[1].Node.Text == "New 0", "new row label invalidates measurement");
        Console.WriteLine($"Portable row recomposition: {reused} pixel snapshots reused, stale style/height/text rejected.");
    }

    private static void TestShapeAssets()
    {
        using var renderer = new SkiaRenderer();
        using var bitmap = new SKBitmap(560,420);
        using var canvas = new SKCanvas(bitmap);
        var scene = new RenderScene();
        string asset = Path.Combine(Path.GetTempPath(), $"fluent-vector-{Guid.NewGuid():N}.svg");
        const string vector = """
            <svg xmlns="http://www.w3.org/2000/svg" width="100" height="50" viewBox="0 0 100 50">
              <rect width="50" height="50" fill="#FF0000"/>
              <rect x="50" width="50" height="50" fill="#0000FF"/>
            </svg>
            """;
        try
        {
            scene.Mount(Panel("unavailable").Size(100,100).Shapes(d => d.Svg(asset,0,0,d.Width,d.Height)));
            scene.Arrange(bitmap.Width, bitmap.Height, renderer);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas,scene);
            Require(bitmap.GetPixel(74,74).Alpha == 0, "missing SVG is transparent");
            File.WriteAllText(asset,vector);
            renderer.InvalidateImage(asset); // also evicts the failed lookup

            foreach (int size in new[] { 32,96,192 })
            {
                scene.Mount(Panel("svg").Size(size,size).Shapes(d => d.Svg(asset,0,0,d.Width,d.Height)));
                scene.Arrange(bitmap.Width,bitmap.Height,renderer);
                canvas.Clear(SKColors.Transparent);
                renderer.Draw(canvas,scene);
                var b = scene.Boxes[0].Bounds;
                SKColor At(float x,float y) => bitmap.GetPixel((int)(b.X+b.Width*x),(int)(b.Y+b.Height*y));
                Require(At(.25f,.5f) == SKColors.Red && At(.75f,.5f) == SKColors.Blue &&
                    At(.5f,.1f).Alpha == 0 && At(.5f,.9f).Alpha == 0,
                    $"SVG contain aspect ratio at {size} DIP");
            }

            const string triangle = "M0 0 L12 0 L0 12 Z";
            scene.Mount(Panel("assets").Size(120,80).Shapes(d => d.Svg(asset,20,20,80,40)
                .Path(triangle,"#00FF00").Curve(2,18,8,24,12,18,"#00FF00")
                .Gradient(20,4,80,8,"#FF0000","#0000FF")));
            scene.Arrange(bitmap.Width,bitmap.Height,renderer);
            renderer.Draw(canvas,scene);
            long raster = renderer.RasterImageCacheBytes, recorded = renderer.EstimatedSvgCacheBytes;
            long warm = MeasureWarmAllocations(renderer,canvas,scene);
            Require(raster > 0 && recorded > 0 && renderer.RasterImageCacheBytes == raster &&
                renderer.EstimatedSvgCacheBytes == recorded, "SVG warming keeps bounded recordings/rasters");
            Require(warm <= 1024, $"cached stable shapes exceed warm draw budget: {warm}");
            Console.WriteLine($"Portable SVG/paths: 3 sizes, missing/invalidated SVG, {warm} B / 256 warmed draws.");
        }
        finally { File.Delete(asset); }
    }

    private static void TestCubeFaces()
    {
        using var renderer = new SkiaRenderer();
        using var image = new SKBitmap(480,360);
        using var canvas = new SKCanvas(image);
        var scene = new RenderScene();
        int hit = -1;
        string[] colors = ["#FF0000","#00FF00","#0000FF","#FFFF00","#FF00FF","#00FFFF"];
        foreach (var (x,y) in new (double,double)[] { (0,0),(0,90),(0,180),(0,270),
            (90,0),(-90,0),(25,30),(45,55),(-15,160),(-30,-50) })
        {
            FluentElement[] faces = Enumerable.Range(0,6).Select(i => Panel($"face{i}").Size(80,80)
                .Background(colors[i]).OnClick(() => hit = i)).ToArray();
            scene.Mount(UI.Cube(80,faces).Rotate(x,y));
            scene.Arrange(image.Width,image.Height,renderer);
            canvas.Clear(SKColors.Transparent);
            renderer.Draw(canvas,scene);
            int visible = 0;
            foreach (var box in scene.Boxes)
            {
                if (!box.Node.Id.StartsWith("face",StringComparison.Ordinal) || !box.Node.IsPlaneVisible) continue;
                int i = int.Parse(box.Node.Id.AsSpan(4));
                visible++;
                Require(box.Node.TryProject(box.Bounds.X+box.Bounds.Width/2,box.Bounds.Y+box.Bounds.Height/2,
                    out float px,out float py), "cube face center");
                hit = -1;
                scene.PressPointer(px,py);
                scene.ReleasePointer(px,py)?.Invoke();
                var color = UiColor.Parse(colors[i]);
                Require(hit == i && image.GetPixel((int)px,(int)py) == new SKColor(color.Red,color.Green,color.Blue,color.Alpha),
                    $"cube face {i}: paint and hit at ({x},{y})");
            }
            Require(visible is >= 1 and <= 3, "convex cube visible face bound");
        }
        Console.WriteLine("Portable cube: 10 poses, custom face pixels and inverse hit verified.");
    }

    private static void TestNearPlaneDamage()
    {
        var clock = new TestClock();
        var scene = new RenderScene(clock);
        using var partial = new SkiaRenderer();
        using var full = new SkiaRenderer();
        using var a = SKSurface.Create(new SKImageInfo(560,420));
        using var b = SKSurface.Create(new SKImageInfo(560,420));
        int frames = 0, fallbacks = 0;
        foreach (int distance in new[] { 90,130,220 })
        {
            scene.Mount(Panel("near-plane").Size(200,170).Background("#335577").BorderRadius(15)
                .Perspective(distance).Rotate(y:Motion.PingPong(0,80,1))
                .Child(Panel("child").Size(160,100).Background("#CC4400")));
            scene.Arrange(560,420,full);
            for (int i=0;i<45;i++)
            {
                if (!partial.TryDrawUpdated(a.Canvas,scene,default,SKColors.White,out _))
                {
                    fallbacks++;
                    a.Canvas.Clear(SKColors.White);
                    partial.Draw(a.Canvas,scene);
                }
                b.Canvas.Clear(SKColors.White);
                full.Draw(b.Canvas,scene);
                using var actual = a.PeekPixels();
                using var expected = b.PeekPixels();
                Require(actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()),
                    $"near plane clipped damage at camera {distance}, frame {i}");
                frames++;
                clock.Advance(40);
            }
        }
        Console.WriteLine($"Portable near plane damage: {frames} exact raster comparisons, {fallbacks} fallback.");
    }
}
