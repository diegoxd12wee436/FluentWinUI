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

namespace FluentWinUI;

internal sealed class LauncherWindow : FluentWindow
{
    private const float FeatureHeight = 250;
    private static readonly LauncherScene[] JournalScenes = Enum.GetValues<LauncherScene>();
    private readonly LauncherArtwork _artwork = new();
    private LauncherScene _journalSelection = LauncherScene.Signal;
    private double _journalDragOffset;
    private bool _expeditionPrepared;
    private bool _dialogOpen;

    public LauncherWindow()
    {
        Title = "Cantera · Launcher";
        PaletteChanged += (_, _) => ApplyTitleBarTheme();
        ApplyTitleBarTheme();
        var host = (FrameworkElement)Content;
        host.Loaded += SizeWindow;
        Closed += (_, _) => _artwork.Dispose();
        SetBackground(FluentElement.Panel("window-background").Background(ThemeColor.SurfaceInset));
        Compose();
    }

    private void Compose() =>
        LauncherLayout.Create(
                Navigation(),
                LauncherControls.Label("brand", "CANTERA", 24, 40, bold: true).LetterSpacing(3),
                LauncherControls.Status("expedition-status", () => _expeditionPrepared),
                Feature(),
                Profile(),
                Journal(),
                LauncherControls.Label("session-note", "Mundo local  ·  Prototipo interactivo", 12, 23, ThemeColor.SecondaryText)
                    .Margin(0, 2, 0, 0).Opacity(.88))
            .Apply(this);

    private FluentElement Navigation() =>
        FluentElement.Panel("navigation").VStack(10).Size(70, 527).Padding(9)
            .Background(ThemeColor.SurfaceInset).Border(ThemeColor.Border).BorderRadius(14)
            .Child(
                FluentElement.Design("cantera-mark").Height(52).Draw(LauncherArtwork.Mark),
                LauncherControls.RailButton("Jugar", LauncherIcon.Play, () => _ = PrepareExpeditionAsync(), primary: true),
                LauncherControls.RailButton("Bitácora", LauncherIcon.Journal, () => _ = OpenJournalAsync()),
                LauncherControls.RailButton("Perfil", LauncherIcon.Profile, () => _ = OpenProfileAsync()),
                FluentElement.Spacer("navigation-space"),
                LauncherControls.RailButton("Ajustes", LauncherIcon.Settings, () => _ = OpenSettingsAsync()));

    private FluentElement Feature() =>
        FluentElement.Panel("copper-pass").Overlay().Height(FeatureHeight).BorderRadius(14).Border(ThemeColor.Border)
            .Child(
                FluentElement.Design("cover").Height(FeatureHeight).Draw(_artwork.DrawHero),
                FluentElement.Panel("feature-copy").Width(348).Height(FeatureHeight).VStack(6).Padding(23, 21, 10, 15)
                    .Child(
                        LauncherControls.Label("edition", "EXPEDICIÓN PRINCIPAL", 11, 22, bold: true)
                            .TextColor("#9AE9CB").LetterSpacing(1.6),
                        LauncherControls.Label("hero-title", "Umbral de cobre", 34, 50, bold: true).TextColor("#EFF5F4"),
                        LauncherControls.Label("hero-description", "Cruza las islas de la cantera\ny descubre qué hay tras la puerta.",
                            14, 49).TextColor("#C3D4D6").LineHeight(20),
                        LauncherControls.ActionButton("prepare", "Preparar partida", primary: true)
                            .Size(174, 40).Padding(14, 0, 0, 0)
                            .Shapes(draw => draw.Polyline(1.5f, (15, 14), (24, 20), (15, 26), (15, 14)))
                            .OnClickAsync(PrepareExpeditionAsync)));

    private FluentElement Profile() =>
        FluentElement.Panel("pilot-card").Size(196, FeatureHeight).VStack(6).Padding(13)
            .Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border).BorderRadius(14)
            .Child(
                FluentElement.Design("pilot-art").Height(105).Draw(LauncherArtwork.Pilot),
                LauncherControls.Label("pilot-name", "Nora Vela", 20, 31, bold: true).TextAlign(TextAlignment.Center),
                LauncherControls.Label("pilot-role", "Exploradora local", 13, 24, ThemeColor.SecondaryText).TextAlign(TextAlignment.Center),
                LauncherControls.ActionButton("open-profile", "Ver perfil").Height(36).OnClickAsync(OpenProfileAsync));

    private FluentElement Journal() =>
        FluentElement.Panel("journal").VStack(8).Child(
            LauncherControls.Label("journal-title", "Bitácora de expediciones", 19, 28, bold: true),
            FluentElement.Panel("entries").CenteredStrip(() => (int)_journalSelection, () => _journalDragOffset,
                itemWidthRatio: .52, gap: 12, minimumItemWidth: 210)
                .Height(164).Padding(11).Background(ThemeColor.SurfaceInset).Border(ThemeColor.Border).BorderRadius(13).Child(
                Entry(LauncherScene.Copper,
                    "Los exploradores encontraron un arco intacto al borde del barranco. Sigue las balizas ámbar para localizarlo."),
                Entry(LauncherScene.Signal,
                    "La nueva baliza vuelve a transmitir. Escucha sus pulsos para encontrar el camino entre las islas."),
                Entry(LauncherScene.Outpost,
                    "El puesto del oeste ya tiene luz y suministros. Es el último refugio antes de cruzar la cantera.")));

    private FluentElement Entry(LauncherScene scene, string description)
    {
        string title = EntryTitle(scene);
        float startX = 0;
        float startY = 0;
        bool pressed = false;
        bool dragging = false;
        bool suppressClick = false;

        return LauncherControls.NewsCard(title, context => _artwork.DrawNews(context, scene, _journalSelection == scene), ActivateAsync)
            .TabIndex(() => _journalSelection == scene ? 0 : -1)
            .OnKey(FluentKey.Left, () => SelectJournalByKey(AdjacentJournal(-1)))
            .OnKey(FluentKey.Right, () => SelectJournalByKey(AdjacentJournal(1)))
            .OnKey(FluentKey.Home, () => SelectJournalByKey(JournalScenes[0]))
            .OnKey(FluentKey.End, () => SelectJournalByKey(JournalScenes[^1]))
            .OnPointer(TrackPointer);

        Task ActivateAsync()
        {
            if (!suppressClick)
                return ActivateEntryAsync(title, scene, description);

            suppressClick = false;
            return Task.CompletedTask;
        }

        void TrackPointer(ElementPointerEvent input)
        {
            if (input.Kind == ElementPointerEventKind.Pressed)
            {
                startX = input.SceneX;
                startY = input.SceneY;
                pressed = true;
                suppressClick = false;
                return;
            }

            if (!pressed)
                return;

            float distance = input.SceneX - startX;
            if (input.Kind == ElementPointerEventKind.Moved)
            {
                dragging |= Math.Abs(distance) > Math.Max(8, Math.Abs(input.SceneY - startY));
                if (dragging)
                {
                    float limit = input.Position.Width * .45f;
                    _journalDragOffset = Math.Clamp(distance, -limit, limit);
                    InvalidateSceneLayout();
                }
                return;
            }

            if (input.Kind is not (ElementPointerEventKind.Released or ElementPointerEventKind.Canceled))
                return;

            pressed = false;
            if (!dragging)
                return;

            dragging = false;
            _journalDragOffset = 0;
            if (input.Kind == ElementPointerEventKind.Released)
            {
                suppressClick = input.IsOver;
                if (Math.Abs(distance) >= Math.Clamp(input.Position.Width * .2f, 16, 56))
                {
                    int direction = distance < 0 ? 1 : -1;
                    _journalSelection = AdjacentJournal(direction);
                }
            }
            InvalidateSceneLayout();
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
        JournalScenes[((int)_journalSelection + direction + JournalScenes.Length) % JournalScenes.Length];

    private void SelectJournalByKey(LauncherScene scene)
    {
        _journalSelection = scene;
        _journalDragOffset = 0;
        InvalidateSceneLayout();
        FocusElement(EntryTitle(scene));
    }

    private Task ActivateEntryAsync(string title, LauncherScene scene, string description)
    {
        if (_journalSelection == scene)
            return ShowAsync(title, description);

        _journalSelection = scene;
        InvalidateSceneLayout();
        return Task.CompletedTask;
    }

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
