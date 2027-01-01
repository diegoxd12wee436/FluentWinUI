using FluentWinUI.Core;
using FluentWinUI.Hosting;
using static FluentWinUI.Core.FluentElement;

namespace FluentWinUI;

public sealed partial class HomePage : FluentPage
{
    private const int GalleryRowCount = 100_000;
    private const float GalleryRowHeight = 38;
    private bool _showingConfirmation;
    private bool _measuringIdle;
    private bool _canSave = true;
    private double _progress = .35;
    private bool _loading;
    private LauncherWindow? _launcher;
    private MotionWindow? _motionWindow;

    protected override void Compose()
    {
        // Apply the single root so the host can collect it during Debug Hot Reload.
        Panel("control-gallery").VStack(Space.M).Padding(14).Scroll(ScrollAxis.Vertical)
            .Background(ThemeColor.Surface).Border(ThemeColor.Border).BorderRadius(Radius.Panel)
            .Child(
                BuildHeading(),
                BuildButtonSamples(),
                Panel("materials").HStack(Space.M).Child(
                    MaterialSample("blur", "Blur", 8, acrylic: false),
                    MaterialSample("acrylic", "Vidrio · Acrylic", 18, acrylic: true),
                    GradientSample()),
                BuildWidgets(),
                RadioGroup("difficulty", ["Normal", "Difícil"]).Text("Dificultad")
                    .Font(14, TextWeight.SemiBold).Color(ThemeColor.Text).HStack(10),
                Panel("interactive-examples").HStack(Space.M).Child(BuildVirtualList(), BuildCustomDrawing()),
                BuildDiagnostics(),
                Tabs("gallery-tabs", [
                    new("Vista", Toggle("gallery-details").Text("Mostrar detalles").Width(216)),
                    new("Opciones", Checkbox("gallery-labels", isChecked: true).Text("Mostrar etiquetas").Width(216))])
                    .Text("Pestañas de ejemplo").Color(ThemeColor.Text),
                Panel("progress-examples").HStack(Space.M).Child(
                    ProgressBar("progress-bar", ReadProgress).Text("Progreso lineal").Width(210).VAlign(Align.Center),
                    ProgressRing("progress-ring", ReadRingProgress).Text("Progreso circular").VAlign(Align.Center),
                    Toggle("progress-loading").Text("Cargando").Width(170).OnChange(SetLoading)))
            .Apply(this);
    }

    private FluentElement BuildHeading() => Panel("gallery-header").HStack(Space.M).Child(
        UI.Title("Galería de controles", id: "title").Color(ThemeColor.Text).Height(34),
        Button("Abrir launcher", OpenLauncher, id: "open-launcher").Size(148, 34).Accent(),
        Button("Animación", OpenMotion, id: "open-motion").Size(114, 34).UseButtonTheme(),
        Button("Menú", OpenPopupExample, id: "open-popup").Size(88, 34).Subtle());

    private FluentElement BuildWidgets() => Panel("widgets").HStack(10).Child(
        Toggle("toggle").Text("Activar").Variant(ToggleVariant.Outline).ToggleSize(58, 22).Ripple(),
        Checkbox("checkbox", isChecked: null, isThreeState: true).Text("Seleccionar todo"),
        Dropdown("language", ["Español", "English", "Français", "Português"]).Text("Idioma").Width(154).Outline(),
        Slider("slider", 0, 100, 5, 35).Text("Intensidad").OnChange(SetProgress),
        Button("toast").Text("Notificación").Badge("3").Margin(right: 18).Ripple().OnClick(ShowNotification));

    private FluentElement BuildDiagnostics() => Panel("diagnostics").HStack(Space.S).Child(
        DiagnosticButton("profile-auto", "Auto").OnClick(SelectAuto),
        DiagnosticButton("profile-performance", "Rendimiento").OnClick(SelectPerformance),
        DiagnosticButton("profile-saving", "Ahorro").OnClick(SelectBatterySaver),
        DiagnosticButton("backend-raster", "Raster").OnClick(UseRaster),
        DiagnosticButton("gpu-settings", "GPU de Windows").OnClick(OpenGraphicsSettingsAsync),
        DiagnosticButton("render-status", "Estado").OnClick(ShowDiagnosticsAsync));

    private void SetProgress(double value) => _progress = value / 100;
    private void SetLoading(bool value) => _loading = value;
    private double? ReadProgress() => _progress;
    private double? ReadRingProgress() => _loading ? null : _progress;
    private void SetCanSave(bool? value) => _canSave = value == true;
    private bool CanSave() => _canSave;

    private async Task ShowNotification()
    {
        if (!FluentNotification.Show("FluentWinUI", "Pulsa para abrir la galería.", "open-gallery"))
            await ShowMessageAsync("Notificación", "Windows no pudo mostrar la notificación.");
    }

    private void OpenPopupExample() => ShowPopup(Panel("popup-example").Width(208).Padding(10).VStack(6)
        .Background(ThemeColor.Surface).Border(ThemeColor.Border).BorderRadius(10)
        .Child(
            Button("popup-close").Text("Cerrar menú").UseButtonTheme().OnClick(ClosePopup),
            Button("popup-raster").Text("Usar Raster").UseButtonTheme().OnClick(UseRasterAndClosePopup)));

    private void ClosePopup() => DismissPopup();

    private void UseRasterAndClosePopup()
    {
        UseRaster();
        ClosePopup();
    }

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

    private void SelectAuto() => SelectProfile(FluentRenderProfile.Auto);
    private void SelectPerformance() => SelectProfile(FluentRenderProfile.Performance);
    private void SelectBatterySaver() => SelectProfile(FluentRenderProfile.BatterySaver);
    private void UseRaster() => RenderBackend = FluentRenderBackend.Raster;

    private async Task OpenGraphicsSettingsAsync()
    {
        if (!await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:display-advancedgraphics")))
            await ShowMessageAsync("GPU de Windows", "Abre Configuración → Sistema → Pantalla → Gráficos.");
    }

    private FluentElement BuildButtonSamples() => Panel("button-samples").HStack(10).Child(
        Button("save").Style(ButtonStyle).Text("Guardar").Enabled(CanSave)
            .Tooltip("Prueba la acción del botón Guardar.")
            .Accent().BorderRadius(10).Shadow("#48000000", offsetY: 2, blur: 6)
            .Hover(scale: 1.025).Animate(AnimationCurve.EaseOut, 145).OnClick(SaveExample),
        Button("preview").Style(ButtonStyle).Text("Vista previa")
            .Outline().Animate(AnimationCurve.EaseInOut, 170).OnClick(ShowPreview),
        Button("reset").Style(ButtonStyle).Text("Restaurar")
            .Gradient(28, ("#714337", 0), ("#8A4F50", .58), ("#513346", 1))
            .Color("#FFF2E8").BorderRadius(22).Glow("#36D98567", 7)
            .Hover(bg: "#22FFAD81", scale: 1.04).Animate(AnimationCurve.Spring, Motion.Slow).OnClick(RestoreBackend),
        Checkbox("allow-save", isChecked: true).Text("Permitir guardar").Width(174).OnChange(SetCanSave).Subtle());

    private static void ButtonStyle(FluentElement button) => button.Font(14, TextWeight.SemiBold).Ripple();

    private Task SaveExample() => ShowMessageAsync("Guardar", "El botón sólido recibió el clic.");
    private Task ShowPreview() =>
        ShowMessageAsync("Vista previa", "El fondo cambia al pasar el puntero, con el borde siempre visible.");

    private Task RestoreBackend()
    {
        RenderBackend = FluentRenderBackend.Auto;
        return ShowMessageAsync("Restaurar", "Backend automático activado.");
    }

    private static FluentElement MaterialSample(string id, string title, float amount, bool acrylic)
    {
        var card = (acrylic ? Card(id).HoverElevation(6) : Panel(id)).VStack(5).Padding(10)
            .Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).BorderRadius(14);

        const float previewHeight = 104;
        var stripes = Panel("stripes").HStack(3).Padding(6).Height(previewHeight);
        string[] colors = ["#0AB5AD", "#125C88", "#E7894E", "#00A3A9", "#C86F5E", "#4373A2"];
        for (int i = 0; i < colors.Length; i++)
        {
            stripes.Child(Panel($"stripe-{i}").Height(previewHeight - 12).BorderRadius(5)
                .Gradient(colors[i], "#283953", 90));
        }

        var glass = Panel("glass").Height(62).Padding(10);
        if (acrylic)
            glass.Glass(amount, "#98233247");
        else
            glass.Blur(amount).Border("#9CC6E3EE");

        return card.Child(
            Panel("caption").Text($"{title} · {amount:0} DIP").Height(22)
                .Font(14, TextWeight.SemiBold).Color(ThemeColor.Text),
            Panel("preview").Overlay().Height(previewHeight)
                .Background(ThemeColor.SurfaceInset).BorderRadius(10).Child(
                    stripes,
                    Panel("inset").Padding(x: 16, y: 21).Child(glass.BorderRadius(10))));
    }

    private static FluentElement GradientSample()
    {
        const ThemeColor surface = ThemeColor.SurfaceRaised;
        var radial = Panel("radial").Height(80).BorderRadius(10)
            .RadialGradient((.42, .44), .64, ("#F1CD82", 0), ("#438F8A", .42), ("#132539", 1));
        var ring = Panel("conic-ring").Size(72).Overlay().Padding(9).BorderRadius(36)
            .Margin(top: 3)
            .ConicGradient((.5, .5), -90, ("#75E5BC", 0), ("#2AA48D", .72), ("#2D4558", .72), ("#2D4558", 1))
            .Child(Panel("ring-center").Size(54).BorderRadius(27).Background(surface));
        return UI.VStack("gradients",
            UI.Text("Radial y cónico", id: "caption").Height(22)
                .Font(14, TextWeight.SemiBold).Color(ThemeColor.Text),
            UI.HStack("previews", radial, ring).Gap(10).Height(104).Padding(y: 12))
            .Gap(5).Padding(10).Background(surface)
            .BorderRadius(18, 7, 18, 7)
            .GradientBorder(1.5, 28, ("#58747F", 0), ("#365164", .48), ("#5FAC99", 1))
            .Shadow("#68000000", offsetY: 6, blur: 7)
            .Shadow("#323B9C98", inset: false, offsetY: 1, blur: 3)
            .Shadow("#26DBFAF4", inset: true, offsetY: 2, blur: 1);
    }

    private FluentElement BuildVirtualList() => Panel("list-example").VStack(Space.XS).Child(
        Panel("list-title").Text("Lista virtualizada · 100 000 filas").Height(26)
            .Font(15, TextWeight.SemiBold).Color(ThemeColor.Text),
        VirtualTextList("activity", GalleryRowCount, GalleryRowHeight, RowLabel,
            ActivityRow(ThemeColor.SurfaceRaised), ActivityRow(ThemeColor.SurfaceInset), SelectActivity)
            .Height(108).Background(ThemeColor.SurfaceInset).Border(ThemeColor.Border).BorderRadius(Radius.Control));

    private static string RowLabel(int index) => $"Elemento {index + 1:D6}";
    private Task _selectionDialog = Task.CompletedTask;

    private void SelectActivity(int index)
    {
        if (_selectionDialog.IsCompleted)
            _selectionDialog = ObserveSelectionDialogAsync(index);
    }

    private async Task ObserveSelectionDialogAsync(int index)
    {
        // VirtualTextList's callback is synchronous. This bridge observes the
        // task itself, instead of leaking an async-void exception to WinUI.
        try { await ShowMessageAsync("Lista virtualizada", $"Seleccionaste el elemento {index + 1:D6}."); }
        catch (OperationCanceledException) { }
        catch (Exception error) { System.Diagnostics.Trace.TraceError("Selection dialog failed: {0}", error); }
    }

    private static FluentElement ActivityRow(ThemeColor color) =>
        Button("row").TextAlign(TextAlignment.Left).Font(14).BorderRadius(0)
            .Background(color).Hover(ThemeColor.ButtonHover);

    private static FluentElement DiagnosticButton(string id, string label) =>
        Button(id).Text(label).Font(13).Height(34)
            .Border(ThemeColor.Border).BorderRadius(6).Animate(AnimationCurve.EaseOut, Motion.Fast);

    private async Task ShowDiagnosticsAsync()
    {
        if (_measuringIdle || _showingConfirmation)
            return;

        _measuringIdle = true;
        try
        {
            await ShowMessageAsync("Estado del render", await MeasureRenderingAsync());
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
        if (LastRenderError is { } renderingError)
            report += $"\nDibujo: {renderingError.Message}";
        if (GpuRendererName is string renderer)
            report += $"\nControlador: {renderer}";
        if (GpuSelectionDetail is string selection)
            report += $"\nSelección GPU: {selection}";

        return report;
    }

    private async Task ShowMessageAsync(string title, string content)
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
