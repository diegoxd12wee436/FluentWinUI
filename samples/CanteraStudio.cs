#:project ../FluentWinUI.Skia/FluentWinUI.Skia.csproj
#:property PublishAot=false

using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

// Desde la raíz del repositorio, con el SDK de .NET 10 o posterior.
// dotnet run --file samples/CanteraStudio.cs -c Release
// Agrega -- --measure para comparar la onda con 72 paneles.
Preview.Run(args.Contains("--measure"));

sealed class Studio
{
    readonly State<string> label = new("Guardar mezcla");

    public FluentElement Build()
    {
        return Build(Wave());
    }

    public FluentElement Build(FluentElement wave)
    {
        var header = HStack(
            Icon(),
            VStack(
                Title("Cantera Studio").Color("#F5F8FF").Height(33),
                Text("Mezcla 04   /   Estéreo   /   48 kHz").Color("#ABB7D3").Height(22)
            ).Width(360).Gap(3).Margin(left: 16),
            Spacer(),
            HStack(
                Panel().Size(8).BorderRadius(4).Background("#63F6CA").VAlign(Align.Center),
                Text("En vivo").Color("#73F9CE").Font(14, TextWeight.SemiBold).Width(58)
            ).Size(103, 34).Padding(x: 14).Gap(9).Background("#143237").Border("#26514F")
                .BorderRadius(17).VAlign(Align.Center)
        ).Height(58);

        var footer = HStack(
            Toggle("monitor", true).Text("Monitor").Variant(ToggleVariant.Pill)
                .ToggleSize(48, 26).ToggleColors("#63EACB", "#394667", "#122239")
                .Background("#00000000").Color("#E5EBFF").Font(16, TextWeight.Medium)
                .Width(152).VAlign(Align.Center).TextAlign(TextAlignment.Left),
            Spacer(), SaveButton()
        ).Height(52);

        return VStack(header, wave, footer).Size(660, 334).Gap(24).Padding(30)
            .BorderRadius(32).Gradient(37, "#15273A", "#191D36").Border("#46516E");
    }

    // El ejemplo solo cambia la etiqueta. No escribe archivos de audio.
    void Save()
    {
        label.Value = "Mezcla guardada";
    }

    FluentElement SaveButton()
    {
        return Button("Guardar mezcla", Save, id: "save").Text(label)
            .Size(184, 52).BorderRadius(26).Background("#121A30")
            .ConicBorder(2, Motion.Loop(0, 360, 3),
                ("#64F9D5", 0), ("#34567D", .16), ("#9982FF", .46),
                ("#DEACFF", .53), ("#393567", .74), ("#64F9D5", 1))
            .Color("#F3F6FF").Font(16, TextWeight.SemiBold)
            .Hover("#233553").Pressed("#2C4267").Animate();
    }

    static FluentElement Icon()
    {
        return HStack(Bar(12), Bar(24), Bar(33), Bar(21), Bar(10))
            .Size(58).Gap(3).Padding(x: 13).BorderRadius(17)
            .Gradient(60, "#62F4D5", "#72BDFF");
    }

    static FluentElement Bar(int h)
    {
        return Panel().Size(4, h).VAlign(Align.Center).BorderRadius(2).Background("#101C30");
    }

    static FluentElement Wave()
    {
        // The bars lie inside the rounded frame. Use a rectangular drawing
        // child so Skia's rounded AA clip does not change their reference pixels.
        return WaveFrame(Panel()).Child(Panel().Size(600, 116).DrawShapes(DrawWave));
    }

    static void DrawWave(ShapeDrawingContext canvas)
    {
        for (int i = 0; i < bars.Length; i++)
        {
            var (height, color) = bars[i];
            canvas.Rectangle(14 + i * 8, (canvas.Height - height) / 2, 4, height, color, radius: 2);
        }
    }

    static FluentElement WaveFrame(FluentElement panel)
    {
        return panel.Size(600, 116).BorderRadius(18)
            .Gradient(15, "#0A1724", "#171731").Border("#2B314A");
    }

    // Los dos diseños comparten las mismas muestras sintéticas, preparadas una vez.
    static readonly (double Height, string Color)[] bars = MakeBars();

    static (double, string)[] MakeBars()
    {
        var data = new (double, string)[72];
        for (int i = 0; i < data.Length; i++)
        {
            double envelope = .52 + .23 * Math.Sin(i * .32 - .9) + .22 * Math.Sin(i * .13 - 2.7);
            double height = 6 + 97 * envelope * (.43 + .57 * Math.Abs(Math.Sin(i * 2.08 + .1)));
            string color = i < 16 ? "#61E9CC" : i < 29 ? "#54D6EE" : i < 42 ? "#799BFF" :
                           i < 55 ? "#BB96FF" : "#4E5475";
            data[i] = (height, color);
        }
        return data;
    }

    public FluentElement BuildWithPanels()
    {
        var children = new FluentElement[bars.Length];
        for (int i = 0; i < children.Length; i++)
        {
            var (height, color) = bars[i];
            children[i] = Panel().Size(4, height).BorderRadius(2).Background(color).VAlign(Align.Center);
        }
        return Build(WaveFrame(HStack(children).Padding(x: 14).Gap(4)));
    }
}

// Render fuera de pantalla. La tarjeta se puede usar por separado con Mount(new Studio().Build()).
static class Preview
{
    const int Width = 804, Height = 464;

    public static void Run(bool measure)
    {
        if (measure)
        {
            byte[] panels = Render(new Studio().BuildWithPanels, true, false);
            byte[] shapes = Render(new Studio().Build, true, false);
            if (!panels.AsSpan().SequenceEqual(shapes))
                throw new InvalidOperationException("La imagen de referencia y la optimizada difieren.");
            Console.WriteLine($"Coinciden los {Width * Height * 4} píxeles al 200 %.");
        }
        Render(new Studio().Build, false, true);
    }

    static byte[] Render(Func<FluentElement> build, bool measure, bool save)
    {
        using var renderer = new SkiaRenderer();
        var clock = new Clock();
        var scene = new RenderScene(clock) { Palette = FluentPalette.Dark };
        if (measure)
        {
            for (int i = 0; i < 16; i++) GC.KeepAlive(build());
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 32; i++) GC.KeepAlive(build());
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"{build.Method.Name}, 32 construcciones, {bytes} B administrados.");
        }

        scene.Mount(Panel("bg").Size(Width, Height).Overlay().Padding(72, 65)
            .Gradient(26, ("#104451", 0), ("#090F20", .45), ("#302554", 1)).Child(build()));
        scene.ArrangeBackground(Width, Height, renderer);
        using var bitmap = new SKBitmap(Width * 2, Height * 2);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(2);
        renderer.Draw(canvas, scene);
        clock.Ms = 280;
        renderer.Draw(canvas, scene);
        var pixels = measure ? bitmap.Bytes : Array.Empty<byte>();
        if (measure)
        {
            DrawFrames(32);
            long start = GC.GetAllocatedBytesForCurrentThread();
            DrawFrames(128);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"{scene.Boxes.Length} cajas, 128 dibujos, {bytes} B administrados.");
        }
        if (save)
        {
            var path = Path.Combine("artifacts", "ui-review", "CanteraStudio.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var file = File.Create(path);
            if (!bitmap.Encode(file, SKEncodedImageFormat.Png, 100))
                throw new IOException("No se pudo guardar la muestra.");
            Console.WriteLine(Path.GetFullPath(path));
        }
        if (scene.NeedsBindingPoll || !scene.HasActiveAnimations || !scene.Activate(FindSave()))
            throw new InvalidOperationException("Revisa la animación, el estado y el botón.");
        scene.ArrangeBackground(Width, Height, renderer);
        if (FindSave().Text != "Mezcla guardada")
            throw new InvalidOperationException("El clic no actualizó la etiqueta.");
        scene.Unmount();
        return pixels;

        RenderNode FindSave()
        {
            foreach (var box in scene.Boxes)
                if (box.Node.Id == "save") return box.Node;
            throw new InvalidOperationException("Falta el botón.");
        }

        void DrawFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                clock.Ms += 16;
                renderer.Draw(canvas, scene);
            }
        }
    }

    sealed class Clock : TimeProvider
    {
        public long Ms;
        public override long TimestampFrequency { get { return 1000; } }
        public override long GetTimestamp() { return Ms; }
    }
}
