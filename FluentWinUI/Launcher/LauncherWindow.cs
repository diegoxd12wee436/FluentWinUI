using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Windows.UI;
using TextAlignment = FluentWinUI.Core.TextAlignment;

namespace FluentWinUI;

internal sealed class LauncherWindow : FluentWindow
{
    private const float FeatureHeight = 250;
    private readonly LauncherArtwork _artwork = new();
    private bool _expeditionPrepared;
    private bool _dialogOpen;

    public LauncherWindow()
    {
        Title = "Cantera · Launcher";
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var titleBar = AppWindow.TitleBar;
            var background = Color.FromArgb(255, 20, 27, 32);
            var foreground = Color.FromArgb(255, 239, 245, 244);
            titleBar.BackgroundColor = background;
            titleBar.ForegroundColor = foreground;
            titleBar.ButtonBackgroundColor = background;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 54, 76, 84);
        }
        var host = (FrameworkElement)Content;
        host.RequestedTheme = ElementTheme.Dark;
        host.Loaded += SizeWindow;
        Closed += (_, _) => _artwork.Dispose();
        Compose();
    }

    private void Compose()
    {
        var shell = FluentElement.Panel("launcher").HStack(14).Padding(12)
            .Background("#141B20").Border("#29363D").BorderRadius(20);
        Navigation().Apply(shell);

        var main = FluentElement.Panel("main").VStack(13);
        var header = FluentElement.Panel("header").HStack(12);
        LauncherControls.Label("brand", "CANTERA", 24, 40, bold: true).LetterSpacing(3).Apply(header);
        LauncherControls.Status("expedition-status", () => _expeditionPrepared).Width(187).Apply(header);
        header.Apply(main);

        var featured = FluentElement.Panel("featured").HStack(13);
        Feature().Apply(featured);
        Profile().Apply(featured);
        featured.Apply(main);

        var journal = FluentElement.Panel("journal").VStack(8);
        LauncherControls.Label("journal-title", "Bitácora de expediciones", 19, 28, bold: true).Apply(journal);
        var entries = FluentElement.Panel("entries").HStack(12);
        AddEntry(entries, "La puerta de cobre", LauncherScene.Copper,
            "Los exploradores encontraron un arco intacto al borde del barranco. Sigue las balizas ámbar para localizarlo.");
        AddEntry(entries, "Señales del abismo", LauncherScene.Signal,
            "La nueva baliza vuelve a transmitir. Escucha sus pulsos para encontrar el camino entre las islas.");
        AddEntry(entries, "Refugio al anochecer", LauncherScene.Outpost,
            "El puesto del oeste ya tiene luz y suministros. Es el último refugio antes de cruzar la cantera.");
        entries.Apply(journal);
        journal.Apply(main);

        LauncherControls.Label("session-note", "Mundo local  ·  Prototipo interactivo", 12, 23, LauncherControls.Muted)
            .Apply(main);
        main.Apply(shell);
        shell.Apply(this);
    }

    private FluentElement Navigation()
    {
        var rail = FluentElement.Panel("navigation").VStack(10).Size(70, 527).Padding(9)
            .Background("#10171B").Border("#29363D").BorderRadius(14);
        FluentElement.Design("cantera-mark").Height(52).Draw(LauncherArtwork.Mark).Apply(rail);
        LauncherControls.RailButton("Jugar", LauncherIcon.Play, () => _ = PrepareExpeditionAsync(), primary: true).Apply(rail);
        LauncherControls.RailButton("Bitácora", LauncherIcon.Journal, () => _ = OpenJournalAsync()).Apply(rail);
        LauncherControls.RailButton("Perfil", LauncherIcon.Profile, () => _ = OpenProfileAsync()).Apply(rail);
        FluentElement.Design("navigation-space").Height(174).Apply(rail);
        LauncherControls.RailButton("Ajustes", LauncherIcon.Settings, () => _ = OpenSettingsAsync()).Apply(rail);
        return rail;
    }

    private FluentElement Feature()
    {
        var feature = FluentElement.Panel("copper-pass").Overlay().Height(FeatureHeight)
            .BorderRadius(14).Border("#35464B");
        FluentElement.Design("cover").Height(FeatureHeight).Draw(_artwork.DrawHero).Apply(feature);

        var copy = FluentElement.Panel("feature-copy").Width(348).Height(FeatureHeight)
            .VStack(6).Padding(23, 21, 10, 15);
        LauncherControls.Label("edition", "EXPEDICIÓN PRINCIPAL", 11, 22, LauncherControls.Accent, true)
            .LetterSpacing(1.6f).Apply(copy);
        LauncherControls.Label("hero-title", "Umbral de cobre", 34, 50, bold: true).Apply(copy);
        LauncherControls.Label("hero-description", "Cruza las islas de la cantera\ny descubre qué hay tras la puerta.",
            14, 49, LauncherControls.Subtitle).LineHeight(20).Apply(copy);
        LauncherControls.ActionButton("prepare", "Preparar partida", primary: true)
            .Size(166, 40).OnClickAsync(PrepareExpeditionAsync).Apply(copy);
        copy.Apply(feature);
        return feature;
    }

    private FluentElement Profile()
    {
        var profile = FluentElement.Panel("pilot-card").Size(196, FeatureHeight).VStack(6).Padding(13)
            .Background("#1D282E").Border("#35464B").BorderRadius(14);
        FluentElement.Design("pilot-art").Height(105).Draw(LauncherArtwork.Pilot).Apply(profile);
        LauncherControls.Label("pilot-name", "Nora Vela", 20, 31, bold: true).TextAlign(TextAlignment.Center).Apply(profile);
        LauncherControls.Label("pilot-role", "Exploradora local", 13, 24, LauncherControls.Subtitle)
            .TextAlign(TextAlignment.Center).Apply(profile);
        LauncherControls.ActionButton("open-profile", "Ver perfil").Height(36)
            .OnClickAsync(OpenProfileAsync).Apply(profile);
        return profile;
    }

    private void AddEntry(FluentElement parent, string title, LauncherScene scene, string description) =>
        LauncherControls.NewsCard(title, context => _artwork.DrawNews(context, scene),
            () => _ = ShowAsync(title, description)).Apply(parent);

    private async Task PrepareExpeditionAsync()
    {
        if (await ShowAsync("Umbral de cobre",
            "Prepararás la expedición local. Esta galería simula la selección de partida.", "Preparar"))
        {
            _expeditionPrepared = true;
            InvalidateDrawing();
        }
    }

    private Task OpenProfileAsync() => ShowAsync("Nora Vela",
        "Exploradora local de Cantera. Expedición asignada: Umbral de cobre.");

    private Task OpenJournalAsync() => ShowAsync("Bitácora de expediciones",
        "La baliza del abismo vuelve a transmitir y el refugio oeste ya tiene suministros. Abre una tarjeta para leer el hallazgo completo.");

    private async Task OpenSettingsAsync()
    {
        bool raster = RenderBackend == FluentRenderBackend.Raster;
        if (await ShowAsync("Render de Cantera", $"Backend activo: {ActualRenderBackend}.",
            raster ? "Probar GPU" : "Probar Raster"))
        {
            RenderBackend = raster ? FluentRenderBackend.Gpu : FluentRenderBackend.Raster;
        }
    }

    private async Task<bool> ShowAsync(string title, string body, string? confirm = null)
    {
        if (_dialogOpen)
            return false;

        _dialogOpen = true;
        try
        {
            var dialog = FluentDialog.Design(title).Text(body).Style(LauncherControls.DialogStyle);
            if (confirm is null)
                dialog.Size(420, 198).BorderRadius(12).Background("#26343A");
            else
                dialog.Size(460, 224).BorderRadius(18).Background("#1D282E")
                    .PrimaryButton(confirm, background: LauncherControls.Accent, textColor: "#10211C");

            return await dialog.ShowAsync(this) == ContentDialogResult.Primary;
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private void SizeWindow(object sender, RoutedEventArgs args)
    {
        var host = (FrameworkElement)sender;
        host.Loaded -= SizeWindow;
        double scale = host.XamlRoot?.RasterizationScale ?? 1;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min(area.Width, (int)(1100 * scale));
        int height = Math.Min(area.Height, (int)(652 * scale));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2,
            area.Y + (area.Height - height) / 2, width, height));
    }
}
