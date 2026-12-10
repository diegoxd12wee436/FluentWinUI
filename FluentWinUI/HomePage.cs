using FluentWinUI.Core;
using FluentWinUI.Hosting;

namespace FluentWinUI;

public sealed partial class HomePage : FluentPage
{
    private const int GalleryRowCount = 100_000;
    private const float GalleryRowHeight = 38;
    private bool _showingConfirmation;
    private bool _measuringIdle;

    protected override void Compose()
    {
        var page = FluentElement.Panel("control-gallery").VStack(12).Padding(14)
            .Background("#101B2A").Border("#2B4051").BorderRadius(16);

        FluentElement.Design("title").Text("Galería de controles").FontSize(26).Bold()
            .TextColor("#F1F6FB").Height(34).Apply(page);
        AddButtonSamples(page);

        var samples = FluentElement.Panel("materials").HStack(12);
        AddMaterialSample(samples, "blur", "Blur", 8, acrylic: false);
        AddMaterialSample(samples, "acrylic", "Acrylic", 18, acrylic: true);
        samples.Apply(page);

        var widgets = FluentElement.Panel("widgets").HStack(10);
        FluentElement.Toggle("toggle").Text("Activar").Variant(ToggleVariant.Outline)
            .Ripple().Apply(widgets);
        FluentElement.Slider("slider", 0, 100, 5, 35).Text("Intensidad").Apply(widgets);
        FluentElement.Button("toast").Text("Notificación").Ripple().OnClick(() =>
        {
            if (!FluentNotification.Show("FluentWinUI", "Pulsa para abrir la galería.", "open-gallery"))
                ShowMessage("Notificación", "Windows no pudo mostrar la notificación.");
        }).Apply(widgets);
        widgets.Apply(page);
        AddVirtualList(page);

        var diagnostics = FluentElement.Panel("diagnostics").HStack(8);
        AddDiagnosticButton(diagnostics, "profile-auto", "Auto", () => SelectProfile(FluentRenderProfile.Auto));
        AddDiagnosticButton(diagnostics, "profile-performance", "Rendimiento", () => SelectProfile(FluentRenderProfile.Performance));
        AddDiagnosticButton(diagnostics, "profile-saving", "Ahorro", () => SelectProfile(FluentRenderProfile.BatterySaver));
        AddDiagnosticButton(diagnostics, "backend-raster", "Raster", () => RenderBackend = FluentRenderBackend.Raster);
        AddDiagnosticButton(diagnostics, "gpu-settings", "GPU de Windows", OpenGraphicsSettings);
        AddDiagnosticButton(diagnostics, "render-status", "Estado", ShowDiagnostics);
        diagnostics.Apply(page);
        page.Apply(this);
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

        FluentElement.Button("save").Text("Guardar").FontSize(14).FontWeight(TextWeight.SemiBold)
            .Background("#245FC2").BorderRadius(10).Shadow("#4D123B84", offsetY: 2, blur: 6)
            .Hover(bg: "#2767C9", scale: 1.025f).Animate(AnimationCurve.EaseOut, 145).Ripple()
            .OnClick(() => ShowMessage("Guardar", "El botón sólido recibió el clic."))
            .Apply(buttons);

        FluentElement.Button("preview").Text("Vista previa").FontSize(14).FontWeight(TextWeight.SemiBold)
            .Background("#102236").TextColor("#CBEAF8").Border("#6BA9CC").BorderRadius(8)
            .Hover(bg: "#173C52").Animate(AnimationCurve.EaseInOut, 170).Ripple()
            .OnClick(() => ShowMessage("Vista previa", "El fondo cambia al pasar el puntero, con el borde siempre visible."))
            .Apply(buttons);

        FluentElement.Button("reset").Text("Restaurar").FontSize(14).FontWeight(TextWeight.SemiBold)
            .Gradient("#714337", "#513346", 28).TextColor("#FFF2E8").BorderRadius(22).Glow("#36D98567", 7)
            .Hover(bg: "#22FFAD81", scale: 1.04f).Animate(AnimationCurve.Spring, 190).Ripple()
            .OnClick(() =>
            {
                RenderBackend = FluentRenderBackend.Auto;
                ShowMessage("Restaurar", "Backend automático activado.");
            })
            .Apply(buttons);

        buttons.Apply(parent);
    }

    private static void AddMaterialSample(FluentElement parent, string id, string title, float amount, bool acrylic)
    {
        var card = (acrylic ? FluentElement.Card(id).HoverElevation(6) : FluentElement.Panel(id)).VStack(5).Padding(10)
            .Background("#172535").Border("#365164").BorderRadius(14);
        FluentElement.Design("caption").Text($"{title} · {amount:0} DIP").Height(22)
            .FontSize(14).FontWeight(TextWeight.SemiBold).TextColor("#F1F6FB").Apply(card);

        const float previewHeight = 104;
        var preview = FluentElement.Panel("preview").Overlay().Height(previewHeight)
            .Background("#0D1725").BorderRadius(10);
        var stripes = FluentElement.Panel("stripes").HStack(3).Padding(6).Height(previewHeight);
        string[] colors = ["#0AB5AD", "#125C88", "#E7894E", "#00A3A9", "#C86F5E", "#4373A2"];
        for (int i = 0; i < colors.Length; i++)
        {
            FluentElement.Panel($"stripe-{i}").Height(previewHeight - 12).BorderRadius(5)
                .Gradient(colors[i], "#283953", 90).Apply(stripes);
        }
        stripes.Apply(preview);

        var centered = FluentElement.Panel("inset").Padding(16, 21);
        var glass = FluentElement.Panel("glass").Height(62).Padding(10).BorderRadius(10)
            .Border("#9CC6E3EE");
        if (acrylic)
            glass.Acrylic(amount, "#98233247");
        else
            glass.Blur(amount);

        glass.Apply(centered);
        centered.Apply(preview);
        preview.Apply(card);
        card.Apply(parent);
    }

    private void AddVirtualList(FluentElement parent)
    {
        var list = FluentElement.Panel("list-example").VStack(4);
        FluentElement.Design("list-title").Text("Lista virtualizada · 100 000 filas").Height(26)
            .FontSize(15).FontWeight(TextWeight.SemiBold).TextColor("#D3E6F2").Apply(list);

        FluentElement.VirtualList("activity", GalleryRowCount, GalleryRowHeight, CreateActivityRow)
            .Height(108).Background("#142337").Border("#365164").BorderRadius(8).Apply(list);
        list.Apply(parent);
    }

    private FluentElement CreateActivityRow(int index) =>
        FluentElement.Button($"row-{index}").Text($"Elemento {index + 1:D6}").TextAlign(TextAlignment.Left)
            .FontSize(14).TextColor("#E5F1FA").BorderRadius(0)
            .Background(index % 2 == 0 ? "#192A40" : "#15253A").Hover(bg: "#254661")
            .OnClick(() => ShowMessage("Lista virtualizada", $"Seleccionaste el elemento {index + 1:D6}."));

    private static void AddDiagnosticButton(FluentElement parent, string id, string label, Action action) =>
        FluentElement.Button(id).Text(label).FontSize(13).TextColor("#B6CEDD").Height(34)
            .Background("#152435").Border("#375064").BorderRadius(6).Hover(bg: "#254661")
            .Animate(AnimationCurve.EaseOut, 120).OnClick(action).Apply(parent);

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
