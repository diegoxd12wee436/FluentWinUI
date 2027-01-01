using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;

namespace Orbita;

public sealed partial class MainWindow : Window
{
    readonly FluentHost host;
    readonly FluentRenderBackend requested;
    readonly string? output = Environment.GetEnvironmentVariable("ORBITA_REPORT");

    public MainWindow()
    {
        InitializeComponent();
        var args = Environment.GetCommandLineArgs();
        requested = args.Contains("--raster") ? FluentRenderBackend.Raster : FluentRenderBackend.Gpu;
        Title = $"Órbita    /    Estudios geométricos     ·     {requested}";
        var view = args.Contains("--sierra") ? Laminas.Sierra(VerCubo) : Laminas.Taller(VerSierra);
        host = view.Apply(this).Host!;
        host.RenderBackend = requested;
        host.Loaded += OnLoaded;
    }

    void VerCubo() => host.Mount(Laminas.Taller(VerSierra));
    void VerSierra() => host.Mount(Laminas.Sierra(VerCubo));

    async void OnLoaded(object sender, RoutedEventArgs e)
    {
        host.Loaded -= OnLoaded;
        var scale = host.XamlRoot.RasterizationScale;
        AppWindow.ResizeClient(new((int)Math.Ceiling(880 * scale), (int)Math.Ceiling(524 * scale)));
        if (output is null) return;
        for (int i = 0; i < 100 && host.RenderedFrameCount == 0; i++) await Task.Delay(50);
        await Task.Delay(500);
        var state = new { pid = Environment.ProcessId, scale, expected = requested.ToString(),
            actual = host.ActualRenderBackend?.ToString(), frames = host.RenderedFrameCount,
            error = host.LastRenderError?.Message, width = host.ActualWidth, height = host.ActualHeight };
        File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(state));
    }
}