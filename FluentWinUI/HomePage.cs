using FluentWinUI.Core;
using FluentWinUI.Hosting;

namespace FluentWinUI;

public sealed partial class HomePage : FluentPage
{
    private const int GalleryRowCount = 100_000;
    private const float GalleryRowHeight = 38;
    private bool _showingConfirmation;
    private bool _measuringIdle;
    private LauncherWindow? _launcher;
    private MotionWindow? _motionWindow;

    protected override void Compose()
    {
        var page = FluentElement.Panel("control-gallery").VStack(Space.M).Padding(14).Scroll(ScrollAxis.Vertical)
            .Background(ThemeColor.Surface).Border(ThemeColor.Border).BorderRadius(Radius.Panel);

        var heading = FluentElement.Panel("gallery-header").HStack(Space.M);
        FluentElement.Design("title").Text("Galería de controles").Style(Typography.Title)
            .TextColor(ThemeColor.Text).Height(34).Apply(heading);
        FluentElement.Button("open-launcher").Text("Abrir launcher").Size(148, 34)
            .UseButtonTheme(FluentButtonVariant.Accent).OnClick(OpenLauncher).Apply(heading);
        FluentElement.Button("open-motion").Text("Animación").Size(114, 34)
            .UseButtonTheme().OnClick(OpenMotion).Apply(heading);
        FluentElement.Button("open-popup").Text("Menú").Size(88, 34)
            .UseButtonTheme().OnClick(OpenPopupExample).Apply(heading);
        heading.Apply(page);
        AddButtonSamples(page);

        var samples = FluentElement.Panel("materials").HStack(Space.M);
        AddMaterialSample(samples, "blur", "Blur", 8, acrylic: false);
        AddMaterialSample(samples, "acrylic", "Vidrio · Acrylic", 18, acrylic: true);
        AddGradientSample(samples);
        samples.Apply(page);

        var widgets = FluentElement.Panel("widgets").HStack(10);
        FluentElement.Toggle("toggle").Text("Activar").Variant(ToggleVariant.Outline)
            .ToggleSize(58, 22)
            .Ripple().Apply(widgets);
        FluentElement.Checkbox("checkbox", isChecked: null, isThreeState: true).Text("Seleccionar todo").Apply(widgets);
        FluentElement.Dropdown("language", ["Español", "English", "Français", "Português"]).Text("Idioma").Width(154).Apply(widgets);
        double progress = .35;
        FluentElement.Slider("slider", 0, 100, 5, 35).Text("Intensidad")
            .OnValueChanged(value => progress = value / 100).Apply(widgets);
        FluentElement.Button("toast").Text("Notificación").Badge("3").Margin(0, 0, 18, 0).Ripple().OnClick(() =>
        {
            if (!FluentNotification.Show("FluentWinUI", "Pulsa para abrir la galería.", "open-gallery"))
                ShowMessage("Notificación", "Windows no pudo mostrar la notificación.");
        }).Apply(widgets);
        widgets.Apply(page);
        FluentElement.RadioGroup("difficulty", ["Normal", "Difícil"]).Text("Dificultad")
            .FontSize(14).FontWeight(TextWeight.SemiBold).TextColor(ThemeColor.Text).HStack(10).Apply(page);
        var examples = FluentElement.Panel("interactive-examples").HStack(Space.M);
        AddVirtualList(examples);
        AddCustomDrawing(examples);
        examples.Apply(page);

        var diagnostics = FluentElement.Panel("diagnostics").HStack(Space.S);
        AddDiagnosticButton(diagnostics, "profile-auto", "Auto", () => SelectProfile(FluentRenderProfile.Auto));
        AddDiagnosticButton(diagnostics, "profile-performance", "Rendimiento", () => SelectProfile(FluentRenderProfile.Performance));
        AddDiagnosticButton(diagnostics, "profile-saving", "Ahorro", () => SelectProfile(FluentRenderProfile.BatterySaver));
        AddDiagnosticButton(diagnostics, "backend-raster", "Raster", () => RenderBackend = FluentRenderBackend.Raster);
        AddDiagnosticButton(diagnostics, "gpu-settings", "GPU de Windows", OpenGraphicsSettings);
        AddDiagnosticButton(diagnostics, "render-status", "Estado", ShowDiagnostics);
        diagnostics.Apply(page);
        FluentElement.Tabs("gallery-tabs", [
            new("Vista", FluentElement.Toggle("gallery-details").Text("Mostrar detalles").Width(216)),
            new("Opciones", FluentElement.Checkbox("gallery-labels", isChecked: true).Text("Mostrar etiquetas").Width(216))])
            .Text("Pestañas de ejemplo").TextColor(ThemeColor.Text).Apply(page);
        bool loading = false;
        FluentElement.Panel("progress-examples").HStack(Space.M).Child(
            FluentElement.ProgressBar("progress-bar").Text("Progreso lineal").Width(210).VAlign(Align.Center).Progress(() => progress),
            FluentElement.ProgressRing("progress-ring").Text("Progreso circular").VAlign(Align.Center)
                .Progress(() => loading ? null : progress),
            FluentElement.Toggle("progress-loading").Text("Cargando").Width(170).OnToggled(value => loading = value)).Apply(page);
        page.Apply(this);
    }

    private void OpenPopupExample() => ShowPopup(FluentElement.Panel("popup-example").Width(208).Padding(10).VStack(6)
        .Background(ThemeColor.Surface).Border(ThemeColor.Border).BorderRadius(10)
        .Child(FluentElement.Button("popup-close").Text("Cerrar menú").UseButtonTheme().OnClick(() => DismissPopup()),
            FluentElement.Button("popup-raster").Text("Usar Raster").UseButtonTheme().OnClick(() =>
            {
                RenderBackend = FluentRenderBackend.Raster;
                DismissPopup();
            })));

    private void OpenLauncher()
    {
        if (_launcher is null)
        {
            _launcher = new LauncherWindow();
            _launcher.Closed += (_, _) => _launcher = null;
        }
        _launcher.Activate();
    }

    private void OpenMotion()
    {
        if (_motionWindow is null)
        {
            _motionWindow = new MotionWindow();
            _motionWindow.Closed += (_, _) => _motionWindow = null;
        }
        _motionWindow.Activate();
    }

    private void SelectProfile(FluentRenderProfile profile)
    {
        RenderProfile = profile;
        RenderBackend = FluentRenderBackend.Auto;
    }

    private async void OpenGraphicsSettings()
    {
        if (!await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:display-advancedgraphics")))
            ShowMessage("GPU de Windows", "Abre Configuración → Sistema → Pantalla → Gráficos.");
    }

    private void AddButtonSamples(FluentElement parent)
    {
        var buttons = FluentElement.Panel("button-samples").HStack(10);
        bool canSave = true;

        FluentElement.Button("save").Style(ButtonStyle).Text("Guardar")
            .Enabled(() => canSave)
            .Tooltip("Prueba la acción del botón Guardar.")
            .UseButtonTheme(FluentButtonVariant.Accent).BorderRadius(10).Shadow("#48000000", offsetY: 2, blur: 6)
            .Hover(scale: 1.025).Animate(AnimationCurve.EaseOut, 145)
            .OnClick(() => ShowMessage("Guardar", "El botón sólido recibió el clic."))
            .Apply(buttons);

        FluentElement.Button("preview").Style(ButtonStyle).Text("Vista previa")
            .Background(ThemeColor.SurfaceRaised).TextColor(ThemeColor.AccentText)
            .Border(ThemeColor.Border, BorderLineStyle.Dashed).BorderRadius(Radius.Control)
            .Hover(ThemeColor.ButtonHover).Animate(AnimationCurve.EaseInOut, 170)
            .OnClick(() => ShowMessage("Vista previa", "El fondo cambia al pasar el puntero, con el borde siempre visible."))
            .Apply(buttons);

        FluentElement.Button("reset").Style(ButtonStyle).Text("Restaurar")
            .Gradient(28, ("#714337", 0), ("#8A4F50", .58), ("#513346", 1))
            .TextColor("#FFF2E8").BorderRadius(22).Glow("#36D98567", 7)
            .Hover(bg: "#22FFAD81", scale: 1.04).Animate(AnimationCurve.Spring, Motion.Slow)
            .OnClick(() =>
            {
                RenderBackend = FluentRenderBackend.Auto;
                ShowMessage("Restaurar", "Backend automático activado.");
            })
            .Apply(buttons);

        FluentElement.Checkbox("allow-save", isChecked: true).Text("Permitir guardar").Width(174)
            .OnCheckedChanged(value => canSave = value == true).Apply(buttons);
        buttons.Apply(parent);

        static void ButtonStyle(FluentElement button) => button.FontSize(14).FontWeight(TextWeight.SemiBold).Ripple();
    }

    private static void AddMaterialSample(FluentElement parent, string id, string title, float amount, bool acrylic)
    {
        var card = (acrylic ? FluentElement.Card(id).HoverElevation(6) : FluentElement.Panel(id)).VStack(5).Padding(10)
            .Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).BorderRadius(14);
        FluentElement.Design("caption").Text($"{title} · {amount:0} DIP").Height(22)
            .FontSize(14).FontWeight(TextWeight.SemiBold).TextColor(ThemeColor.Text).Apply(card);

        const float previewHeight = 104;
        var preview = FluentElement.Panel("preview").Overlay().Height(previewHeight)
            .Background(ThemeColor.SurfaceInset).BorderRadius(10);
        var stripes = FluentElement.Panel("stripes").HStack(3).Padding(6).Height(previewHeight);
        string[] colors = ["#0AB5AD", "#125C88", "#E7894E", "#00A3A9", "#C86F5E", "#4373A2"];
        for (int i = 0; i < colors.Length; i++)
        {
            FluentElement.Panel($"stripe-{i}").Height(previewHeight - 12).BorderRadius(5)
                .Gradient(colors[i], "#283953", 90).Apply(stripes);
        }
        stripes.Apply(preview);

        var centered = FluentElement.Panel("inset").Padding(16, 21);
        var glass = FluentElement.Panel("glass").Height(62).Padding(10);
        if (acrylic)
            glass.Glass(amount, "#98233247");
        else
            glass.Blur(amount).Border("#9CC6E3EE");

        glass.BorderRadius(10).Apply(centered);
        centered.Apply(preview);
        preview.Apply(card);
        card.Apply(parent);
    }

    private static void AddGradientSample(FluentElement parent)
    {
        const ThemeColor surface = ThemeColor.SurfaceRaised;
        var radial = FluentElement.Panel("radial").Height(80).BorderRadius(10)
            .RadialGradient((.42, .44), .64, ("#F1CD82", 0), ("#438F8A", .42), ("#132539", 1));
        var ring = FluentElement.Panel("conic-ring").Size(72, 72).Overlay().Padding(9).BorderRadius(36)
            .Margin(0, 3, 0, 0)
            .ConicGradient((.5, .5), -90, ("#75E5BC", 0), ("#2AA48D", .72), ("#2D4558", .72), ("#2D4558", 1))
            .Child(FluentElement.Panel("ring-center").Size(54, 54).BorderRadius(27).Background(surface));
        FluentElement.Panel("gradients").VStack(5).Padding(10).Background(surface)
            .BorderRadius(18, 7, 18, 7)
            .GradientBorder(1.5, 28, ("#58747F", 0), ("#365164", .48), ("#5FAC99", 1))
            .Shadow("#68000000", offsetY: 6, blur: 7)
            .Shadow("#323B9C98", inset: false, offsetY: 1, blur: 3)
            .Shadow("#26DBFAF4", inset: true, offsetY: 2, blur: 1)
            .Child(
                FluentElement.Design("caption").Text("Radial y cónico").Height(22)
                    .FontSize(14).FontWeight(TextWeight.SemiBold).TextColor(ThemeColor.Text),
                FluentElement.Panel("previews").HStack(10).Height(104).Padding(0, 12).Child(radial, ring))
            .Apply(parent);
    }

    private void AddVirtualList(FluentElement parent)
    {
        var list = FluentElement.Panel("list-example").VStack(Space.XS);
        FluentElement.Design("list-title").Text("Lista virtualizada · 100 000 filas").Height(26)
            .FontSize(15).FontWeight(TextWeight.SemiBold).TextColor(ThemeColor.Text).Apply(list);

        FluentElement.VirtualList("activity", GalleryRowCount, GalleryRowHeight, CreateActivityRow)
            .Height(108).Background(ThemeColor.SurfaceInset).Border(ThemeColor.Border).BorderRadius(Radius.Control).Apply(list);
        list.Apply(parent);
    }

    private FluentElement CreateActivityRow(int index) =>
        FluentElement.Button($"row-{index}").Text($"Elemento {index + 1:D6}").TextAlign(TextAlignment.Left)
            .FontSize(14).BorderRadius(0)
            .Background(index % 2 == 0 ? ThemeColor.SurfaceRaised : ThemeColor.SurfaceInset).Hover(ThemeColor.ButtonHover)
            .OnClick(() => ShowMessage("Lista virtualizada", $"Seleccionaste el elemento {index + 1:D6}."));

    private static void AddDiagnosticButton(FluentElement parent, string id, string label, Action action) =>
        FluentElement.Button(id).Text(label).FontSize(13).Height(34)
            .Border(ThemeColor.Border).BorderRadius(6)
            .Animate(AnimationCurve.EaseOut, Motion.Fast).OnClick(action).Apply(parent);

    private async void ShowDiagnostics()
    {
        if (_measuringIdle || _showingConfirmation)
            return;

        _measuringIdle = true;
        try
        {
            ShowMessage("Estado del render", await MeasureRenderingAsync());
        }
        finally
        {
            _measuringIdle = false;
        }
    }

    internal async Task<string> MeasureRenderingAsync()
    {
        // Let the button transition finish before observing any repaints.
        await Task.Delay(200);
        long start = RenderedFrameCount;
        await Task.Delay(500);
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        string report =
            $"Backend solicitado: {RenderBackend}\nBackend activo: {ActualRenderBackend?.ToString() ?? "Sin dibujar"}" +
            $"\nPerfil: {RenderProfile}\nAhorro activo: {(IsBatterySaving ? "Sí" : "No")}" +
            $"\nCuadros nuevos en 500 ms: {RenderedFrameCount - start}" +
            $"\nRAM privada del proceso: {process.PrivateMemorySize64 / 1048576d:F1} MiB" +
            $"\nCaché de GPU de Skia: {GpuCacheBytes / 1048576d:F2} MiB";
        if (GpuInitializationError is string error)
            report += $"\nInicio de GPU: {error}";
        if (GpuRendererName is string renderer)
            report += $"\nControlador: {renderer}";
        if (GpuSelectionDetail is string selection)
            report += $"\nSelección GPU: {selection}";

        return report;
    }

    private async void ShowMessage(string title, string content)
    {
        if (_showingConfirmation || XamlRoot is null)
            return;

        _showingConfirmation = true;
        try
        {
            await FluentDialog.ShowAsync(this, title, content);
        }
        finally
        {
            _showingConfirmation = false;
        }
    }
}
