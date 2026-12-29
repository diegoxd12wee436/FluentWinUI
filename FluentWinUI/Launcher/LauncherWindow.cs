using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.Skia;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Windows.UI;
using TextAlignment = FluentWinUI.Core.TextAlignment;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

namespace FluentWinUI;

internal sealed class LauncherWindow : FluentWindow
{
    private const float FeatureHeight = 250;
    private static readonly LauncherScene[] JournalScenes = Enum.GetValues<LauncherScene>();
    private readonly LauncherArtwork _artwork = new();
    private readonly State<int> _journalSelection = new((int)LauncherScene.Signal);
    private readonly State<double> _journalDragOffset = new(0);
    private readonly State<bool> _expeditionPrepared = new(false);
    private bool _dialogOpen;

    public LauncherWindow()
    {
        Title = "Cantera · Launcher";
        PaletteChanged += (_, _) => ApplyTitleBarTheme();
        ApplyTitleBarTheme();
        var host = (FrameworkElement)Content;
        host.Loaded += SizeWindow;
        Closed += (_, _) => _artwork.Dispose();
        SetBackground(Panel("window-background").Bg(ThemeColor.SurfaceInset));
        SetComposition(Compose);
    }

    private void Compose() =>
        LauncherLayout.Create(
                Navigation(),
                UI.Title("CANTERA", id: "brand").Font(24).Height(40).Color(ThemeColor.Text).LetterSpacing(3),
                LauncherControls.Status("expedition-status", _expeditionPrepared),
                Feature(),
                Profile(),
                Journal(),
                Caption("Mundo local  ·  Prototipo interactivo", id: "session-note")
                    .Height(23).Color(ThemeColor.Muted).Margin(top: 2).Opacity(.88))
            .Apply(this);

    private FluentElement Navigation() =>
        VStack("navigation",
            Panel("cantera-mark").Height(52).Draw(LauncherArtwork.Mark),
            LauncherControls.RailButton("Jugar", LauncherIcon.Play, PrepareExpeditionAsync, primary: true),
            LauncherControls.RailButton("Bitácora", LauncherIcon.Journal, OpenJournalAsync),
            LauncherControls.RailButton("Perfil", LauncherIcon.Profile, OpenProfileAsync),
            Spacer(),
            LauncherControls.RailButton("Ajustes", LauncherIcon.Settings, OpenSettingsAsync))
            .Gap(10).Size(70, 527).Padding(9)
            .Bg(ThemeColor.SurfaceInset).Border(ThemeColor.Border).Round(14);

    private FluentElement Feature() =>
        Panel("copper-pass").Overlay().Height(FeatureHeight).Round(14).Border(ThemeColor.Border)
            .Child(
                Panel("cover").AutomationName("Un arco de cobre entre islas flotantes")
                    .Height(FeatureHeight).Draw(_artwork.DrawHero),
                VStack("feature-copy",
                    Text("EXPEDICIÓN PRINCIPAL", id: "edition").Font(11, TextWeight.Bold).Height(22)
                        .Color("#9AE9CB").LetterSpacing(1.6),
                    UI.Title("Umbral de cobre", id: "hero-title").Font(34).Height(50).Color("#EFF5F4"),
                    Text("Cruza las islas de la cantera\ny descubre qué hay tras la puerta.", id: "hero-description")
                        .Font(14).Height(49).Color("#C3D4D6").LineHeight(20),
                    LauncherControls.ActionButton("prepare", "Preparar partida", PrepareExpeditionAsync, primary: true)
                        .Size(174, 40).Padding(left: 14)
                        .Shapes(draw => draw.Polyline(1.5f, (15, 14), (24, 20), (15, 26), (15, 14))))
                    .Gap(6).Size(348, FeatureHeight).Padding(left: 23, top: 21, right: 10, bottom: 15));

    private FluentElement Profile() =>
        VStack("pilot-card",
            Panel("pilot-art").Height(105).Draw(LauncherArtwork.Pilot),
            Subtitle("Nora Vela", id: "pilot-name").Bold().Height(31).Color(ThemeColor.Text)
                .TextAlign(TextAlignment.Center),
            Text("Exploradora local", id: "pilot-role").Font(13).Height(24)
                .Color(ThemeColor.SecondaryText).TextAlign(TextAlignment.Center),
            LauncherControls.ActionButton("open-profile", "Ver perfil", OpenProfileAsync).Height(36))
            .Gap(6).Size(196, FeatureHeight).Padding(13)
            .Bg(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).Round(14);

    private FluentElement Journal() =>
        VStack("journal",
            Subtitle("Bitácora de expediciones", id: "journal-title").Font(19, TextWeight.Bold).Height(28)
                .Color(ThemeColor.Text),
            Panel("entries").Carousel(_journalSelection, _journalDragOffset,
                itemWidthRatio: .52, gap: Space.M, minimumItemWidth: 210)
                .Height(164).Padding(11).Bg(ThemeColor.SurfaceInset).Border(ThemeColor.Border).Round(13).Child(
                    Entry(LauncherScene.Copper,
                        "Los exploradores encontraron un arco intacto al borde del barranco. Sigue las balizas ámbar para localizarlo."),
                    Entry(LauncherScene.Signal,
                        "La nueva baliza vuelve a transmitir. Escucha sus pulsos para encontrar el camino entre las islas."),
                    Entry(LauncherScene.Outpost,
                        "El puesto del oeste ya tiene luz y suministros. Es el último refugio antes de cruzar la cantera.")))
            .Gap(Space.S);

    private FluentElement Entry(LauncherScene scene, string description)
    {
        string title = EntryTitle(scene);
        return LauncherControls.NewsCard(title, context => _artwork.DrawNews(context, scene, _journalSelection.Value == (int)scene),
                () => ActivateEntryAsync(title, scene, description))
            .TabIndex(() => _journalSelection.Value == (int)scene ? 0 : -1)
            .OnKey(FluentKey.Left, () => SelectJournal(AdjacentJournal(-1)))
            .OnKey(FluentKey.Right, () => SelectJournal(AdjacentJournal(1)))
            .OnKey(FluentKey.Home, () => SelectJournal(JournalScenes[0]))
            .OnKey(FluentKey.End, () => SelectJournal(JournalScenes[^1]))
            .OnDrag(drag =>
            {
                float limit = drag.Position.Width * .45f;
                _journalDragOffset.Value = Math.Clamp(drag.DeltaX, -limit, limit);
            }, onEnd: drag =>
            {
                if (Math.Abs(drag.DeltaX) >= Math.Clamp(drag.Position.Width * .2f, 16, 56))
                    SelectJournal(AdjacentJournal(drag.DeltaX < 0 ? 1 : -1));
                else
                    ResetDragOffset();
            }, onCancel: ResetDragOffset, axis: DragAxis.Horizontal);

        void ResetDragOffset()
        {
            _journalDragOffset.Value = 0;
        }
    }

    private static string EntryTitle(LauncherScene scene) => scene switch
    {
        LauncherScene.Copper => "La puerta de cobre",
        LauncherScene.Signal => "Señales del abismo",
        LauncherScene.Outpost => "Refugio al anochecer",
        _ => throw new ArgumentOutOfRangeException(nameof(scene))
    };

    private LauncherScene AdjacentJournal(int direction) =>
        JournalScenes[(_journalSelection.Value + direction + JournalScenes.Length) % JournalScenes.Length];

    private void SelectJournal(LauncherScene scene)
    {
        _journalSelection.Value = (int)scene;
        _journalDragOffset.Value = 0;
        FocusElement(EntryTitle(scene));
    }

    private Task ActivateEntryAsync(string title, LauncherScene scene, string description)
    {
        if (_journalSelection.Value == (int)scene)
            return ShowAsync(title, description);

        _journalSelection.Value = (int)scene;
        return Task.CompletedTask;
    }

    private async Task PrepareExpeditionAsync()
    {
        if (await ShowAsync("Umbral de cobre",
            "Prepararás la expedición local. Esta galería simula la selección de partida.", "Preparar"))
            _expeditionPrepared.Value = true;
    }

    private Task OpenProfileAsync() => ShowAsync("Nora Vela",
        "Exploradora local de Cantera. Expedición asignada: Umbral de cobre.");

    private Task OpenJournalAsync() => ShowAsync("Bitácora de expediciones",
        "La baliza del abismo vuelve a transmitir y el refugio oeste ya tiene suministros. Abre una tarjeta para leer el hallazgo completo.");

    private async Task OpenSettingsAsync()
    {
        bool raster = ActualRenderBackend == FluentRenderBackend.Raster;
        var themePicker = new ComboBox
        {
            Header = "Tema",
            ItemsSource = new[] { "Sistema", "Claro", "Oscuro" },
            SelectedIndex = (int)Theme,
            MinWidth = 160
        };
        AutomationProperties.SetName(themePicker, "Tema");
        themePicker.SelectionChanged += (_, _) =>
        {
            if (themePicker.SelectedIndex >= 0)
                Theme = (FluentTheme)themePicker.SelectedIndex;
        };

        var options = new StackPanel { Spacing = 16 };
        options.Children.Add(themePicker);
        options.Children.Add(new TextBlock { Text = $"Backend activo: {ActualRenderBackend}." });
        var dialog = FluentDialog.Design("Ajustes de Cantera").Content(options)
            .PrimaryButton(raster ? "Probar GPU" : "Probar Raster");
        if (await ShowDialogAsync(dialog))
            RenderBackend = raster ? FluentRenderBackend.Gpu : FluentRenderBackend.Raster;
    }

    private Task<bool> ShowAsync(string title, string body, string? confirm = null) =>
        ShowDialogAsync(FluentDialog.Design(title).Text(body).Size(confirm is null ? 420 : 460, 224)
            .BorderRadius(confirm is null ? 12 : 18).PrimaryButton(confirm));

    private async Task<bool> ShowDialogAsync(FluentDialogBuilder dialog)
    {
        if (_dialogOpen)
            return false;

        var previousFocus = FocusedElement;
        _dialogOpen = true;
        try
        {
            return await dialog.ShowAsync(this) == ContentDialogResult.Primary;
        }
        finally
        {
            _dialogOpen = false;
            if (previousFocus is not null)
                FocusElement(previousFocus);
        }
    }

    private void ApplyTitleBarTheme()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
            return;

        var titleBar = AppWindow.TitleBar;
        titleBar.BackgroundColor = titleBar.ButtonBackgroundColor = ToWindows(Palette[ThemeColor.Surface]);
        titleBar.ForegroundColor = titleBar.ButtonForegroundColor = ToWindows(Palette[ThemeColor.Text]);
        titleBar.InactiveBackgroundColor = titleBar.ButtonInactiveBackgroundColor = titleBar.BackgroundColor;
        titleBar.InactiveForegroundColor = titleBar.ButtonInactiveForegroundColor = ToWindows(Palette[ThemeColor.SecondaryText]);
        titleBar.ButtonHoverBackgroundColor = ToWindows(Palette[ThemeColor.ButtonHover]);
        titleBar.ButtonHoverForegroundColor = titleBar.ForegroundColor;
        titleBar.ButtonPressedBackgroundColor = ToWindows(Palette[ThemeColor.ButtonPressed]);
        titleBar.ButtonPressedForegroundColor = titleBar.ForegroundColor;
    }

    private static Color ToWindows(UiColor color) => Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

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
