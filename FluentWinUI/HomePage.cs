using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI;

public sealed partial class HomePage : FluentPage
{
    private bool _showingConfirmation;
    private bool _measuringIdle;

    protected override void Compose()
    {
        var page = FluentElement.Panel("material-lab").VStack(18);
        var heading = FluentElement.Panel("heading").VStack(1).Padding(14, 8)
            .Background("#172535").Border("#365164").BorderRadius(14);

        FluentElement.Design("title").Text("Laboratorio de materiales").FontSize(30).Bold()
            .TextColor("#F1F6FB").Apply(heading);
        FluentElement.Design("subtitle").Text("Compara el desenfoque sobre la misma escena.")
            .TextColor("#ACC0D0").Apply(heading);
        heading.Apply(page);

        var controls = FluentElement.Panel("controls").Grid(minColumnWidth: 128, gap: 8);
        AddControl(controls, "backend-auto", "Automático", () => RenderBackend = FluentRenderBackend.Auto);
        AddControl(controls, "backend-raster", "Raster", () => RenderBackend = FluentRenderBackend.Raster);
        AddControl(controls, "backend-gpu", "GPU", () => RenderBackend = FluentRenderBackend.Gpu);
        AddControl(controls, "diagnostics", "Estado del render", ShowDiagnostics);
        AddControl(controls, "save", "Guardar", Save);
        controls.Apply(page);

        var samples = FluentElement.Panel("samples").Grid(minColumnWidth: 265, gap: 14);
        AddSample(samples, "clear", "Sin desenfoque", 0, acrylic: false);
        AddSample(samples, "blur", "Blur suave", 6, acrylic: false);
        AddSample(samples, "acrylic", "Acrylic", 18, acrylic: true);
        samples.Apply(page);
        page.Apply(this);
    }

    private static void AddSample(FluentElement parent, string id, string title, float amount, bool acrylic)
    {
        var card = FluentElement.Panel(id).VStack(9).Padding(14)
            .Background("#172535").Border("#365164").BorderRadius(14);
        FluentElement.Design("title").Text(title).FontSize(18).Bold().TextColor("#F1F6FB").Apply(card);
        FluentElement.Design("sigma").Text($"Sigma {amount:0} DIP").FontSize(13).TextColor("#AAC4D5").Apply(card);

        var preview = FluentElement.Panel("preview").Overlay().Height(154)
            .Background("#0D1725").BorderRadius(10);
        var stripes = FluentElement.Panel("stripes").HStack(3).Padding(8).Height(154);
        string[] colors = ["#0AB5AD", "#125C88", "#E7894E", "#00A3A9", "#C86F5E", "#4373A2"];
        for (int i = 0; i < colors.Length; i++)
        {
            FluentElement.Panel($"stripe-{i}").Height(138).BorderRadius(5)
                .Gradient(colors[i], "#283953", 90).Apply(stripes);
        }
        stripes.Apply(preview);

        var centered = FluentElement.Panel("inset").Padding(21, 31);
        var glass = FluentElement.Panel("glass").Height(91).Padding(12).BorderRadius(12)
            .Border("#B3C6E3EE").Text("FluentWinUI").FontSize(18).Bold()
            .TextAlign(TextAlignment.Center).TextColor("#F3FAFF");
        if (acrylic)
            glass.Acrylic(amount, "#90233247");
        else
            glass.Blur(amount).Background("#5020334A");

        glass.Apply(centered);
        centered.Apply(preview);
        preview.Apply(card);
        card.Apply(parent);
    }

    private static void AddControl(FluentElement parent, string id, string label, Action action) =>
        FluentElement.Button(id).Text(label).FontWeight(TextWeight.SemiBold)
            .Background(id == "save" ? "#0C5DA8" : "#22364B")
            .Hover(bg: "#325878", scale: 1.025f).Animate(AnimationCurve.EaseOut, 150)
            .Border("#536C7A").OnClick(action).Apply(parent);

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
            $"\nCuadros nuevos en 500 ms: {RenderedFrameCount - start}" +
            $"\nRAM privada del proceso: {process.PrivateMemorySize64 / 1048576d:F1} MiB" +
            $"\nCaché de GPU de Skia: {GpuCacheBytes / 1048576d:F2} MiB";
        if (GpuInitializationError is string error)
            report += $"\nInicio de GPU: {error}";
        if (GpuRendererName is string renderer)
            report += $"\nControlador: {renderer}";

        return report;
    }

    private void Save() => ShowMessage("Guardar", "El botón recibió la acción.");

    private async void ShowMessage(string title, string content)
    {
        if (_showingConfirmation || XamlRoot is null)
            return;

        _showingConfirmation = true;
        try
        {
            await new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = title,
                Content = content,
                CloseButtonText = "Cerrar"
            }.ShowAsync();
        }
        finally
        {
            _showingConfirmation = false;
        }
    }
}
