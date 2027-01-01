using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluentWinUI.Tests;

internal static class TextBoxProbe
{
    internal static FluentWindow Open(FluentRenderBackend backend, bool inspect, bool liveReload)
    {
        var window = new FluentWindow { Title = "FluentWinUI · TextBox smoke", RenderBackend = backend };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(660, 495));
        double formOpacity = 1;
        var notesColor = UiColor.Parse("#ECF4F4");
        var notes = FluentElement.TextBox("notes", "Notas de expedición")
            .Multiline().Placeholder("Escribe aquí…").Height(142).Padding(6)
            .Background("#1D282E").Border("#48636B").BorderRadius(12, 3, 15, 6).TextColor(() => notesColor);
        var name = FluentElement.TextBox("name", "Nombre").Placeholder("Una línea");
        bool nameEnabled = true;
        name.Enabled(() => nameEnabled);
        int edits = 0;
        string saved = "";
        notes.OnTextChanged(_ => edits++);
        notes.Text = "Antes de montar";
        var save = FluentElement.Button("save").Text("Guardar").OnClick(() => saved = notes.Text);
        int previews = 0;
        var previewLabel = new State<string>("Ver");
        var preview = FluentElement.Panel("preview").Text(previewLabel).AutomationName("Vista previa")
            .Width(70).OnClick(() => previews++);

        var actions = FluentElement.Panel("actions").HStack().Child(save, preview);
        int selection = 0;
        var carouselVisible = new State<bool>(true);
        var carousel = FluentElement.Panel("carousel").Carousel(() => selection).Visible(carouselVisible).Height(28)
            .Child(UI.Text("Primero", "slide-a"), UI.Text("Segundo", "slide-b"));
        var status = new State<string>("");
        FluentElement.Panel("form").Rotate(x: 12, y: 24).Opacity(() => formOpacity).Child(name, notes, actions, carousel,
            UI.Text(status, "status").AutomationName("Estado").Height(20)).Apply(window);
        window.Activate();
        _ = VerifyAsync();
        return window;

        async Task VerifyAsync()
        {
            string report;
            try
            {
                var surface = (FluentSurface)window.Content;
                await WaitForAsync(() => FindTextBox(surface, "notes") is not null && window.RenderedFrameCount > 0);
                var editor = FindTextBox(surface, "notes")!;
                var nameEditor = FindTextBox(surface, "name")!;
                LayoutBox Box(string id) => surface.ProbeScene.Boxes.ToArray().Single(b => b.Node.Id == id);
                Require(surface.ProbeScene.FlattenedEditorGroups == 1 && !Box("notes").Node.HasProjection,
                    "A native editor must keep its entire plane flat.");
                float center = Box("slide-a").Bounds.X;
                previewLabel.Value = "Abrir";
                await WaitForAsync(() => Box("preview").Node.Text == "Abrir");
                selection = 1;
                await WaitForAsync(() => Box("slide-b").Bounds.X == center);
                carouselVisible.Value = false;
                await WaitForAsync(() => !surface.ProbeScene.Boxes.ToArray().Any(b => b.Node.Id == "carousel"));
                carouselVisible.Value = true;
                await WaitForAsync(() => surface.ProbeScene.Boxes.ToArray().Any(b => b.Node.Id == "slide-b" &&
                    b.Bounds.X == center));
                Require(editor.CornerRadius is { TopLeft: 12, TopRight: 3, BottomRight: 15, BottomLeft: 6 },
                    "The native editor preserves the four corners in clockwise order.");
                Require(!nameEditor.AcceptsReturn && editor.AcceptsReturn, "Single and multiline defaults diverged");
                Require(editor.Text == notes.Text && edits == 1, "Initial text or its notification was lost");
                editor.Text = "Expedición 🧭\rملاحظات";
                await WaitForAsync(() => notes.Text == editor.Text && edits == 2);
                var peers = FrameworkElementAutomationPeer.CreatePeerForElement(surface)!.GetChildren();
                var statusPeer = peers.Single(peer => peer.GetAutomationId() == "status");
                Require(statusPeer.GetName() == "Estado" && statusPeer.GetAutomationControlType() == AutomationControlType.Text,
                    "An explicitly named semantic text retains its Text automation role when empty.");
                status.Value = "Listo";
                await WaitForAsync(() => Box("status").Node.Text == "Listo");
                Require(statusPeer.GetAutomationControlType() == AutomationControlType.Text,
                    "Updating the text must not change its automation role.");
                var editorPeer = peers.Single(peer => peer.GetAutomationId() == "notes");
                string editorName = editorPeer.GetName();
                var editorRole = editorPeer.GetAutomationControlType();
                Require(editorName == "Notas de expedición" && editorRole == AutomationControlType.Edit,
                    $"Expected the accessible editor label and Edit role; received '{editorName}' ({editorRole})");
                ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peers.Single(peer => peer.GetAutomationId() == "save")
                    .GetPattern(PatternInterface.Invoke)).Invoke();
                Require(saved == editor.Text, "The action must read the current editor value");
                var previewPeer = peers.Single(peer => peer.GetAutomationId() == "preview");
                Require(previewPeer.GetName() == "Vista previa" && previewPeer.IsKeyboardFocusable() &&
                    previewPeer.GetAutomationControlType() == AutomationControlType.Button,
                    "A named clickable panel must expose a focusable button, not static content.");
                ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)previewPeer.GetPattern(PatternInterface.Invoke)).Invoke();
                Require(previews == 1, "Invoke must activate the clickable panel once.");
                previewPeer.SetFocus();
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "preview" &&
                    surface.ProbeScene.VisibleFocus?.Id == "preview");
                editor.Focus(FocusState.Pointer);
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "notes" &&
                    surface.ProbeScene.VisibleFocus is null);

                notes.Text = "Después de montar";
                notes.Text = "Después de montar";
                Require(editor.Text == notes.Text && edits == 3, "Programmatic assignment duplicated the event");
                notes.Text = "";
                Require(editor.Text.Length == 0 && edits == 4, "Clearing must update the native editor once");
                notes.Text = "Selección";
                editor.Focus(FocusState.Programmatic);
                editor.Select(1, 3);

                formOpacity = .5;
                notesColor = UiColor.Parse("#A0E1CB");
                window.InvalidateDrawing();
                await WaitForAsync(() => editor.Opacity == .5 && nameEditor.Opacity == .5);
                if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
                {
                    var expected = Windows.UI.Color.FromArgb(255, 160, 225, 203);
                    Require(editor.Foreground is SolidColorBrush brush && brush.Color.Equals(expected),
                        "The native editor must use the sampled foreground.");
                }
                Require(editor.SelectionStart == 1 && editor.SelectionLength == 3,
                    "Paint callbacks must preserve the native selection.");

                var initialBackend = window.ActualRenderBackend;
                Require(initialBackend is not null && (backend == FluentRenderBackend.Auto || initialBackend == backend),
                    $"Requested {backend}, actually initialized {initialBackend}.");
                var previousFrames = window.RenderedFrameCount;
                window.AppWindow.Resize(new Windows.Graphics.SizeInt32(690, 520));
                var switched = initialBackend == FluentRenderBackend.Gpu ? FluentRenderBackend.Raster : FluentRenderBackend.Gpu;
                window.RenderBackend = switched;
                await WaitForAsync(() => window.ActualRenderBackend == switched && window.RenderedFrameCount > previousFrames);
                Require(ReferenceEquals(FindTextBox(surface, "notes"), editor) && editor.SelectionStart == 1 && editor.SelectionLength == 3,
                    "Resize and renderer replacement must preserve editor identity and selection");
                Require(editor.Text == "Selección", "Resize and renderer replacement must preserve text");
                var clip = editor.Clip;
                nameEnabled = false;
                window.InvalidateDrawing();
                await WaitForAsync(() => !nameEditor.IsEnabled);
                nameEnabled = true;
                window.InvalidateSceneLayout();
                await WaitForAsync(() => nameEditor.IsEnabled);
                Require(ReferenceEquals(clip, editor.Clip) && editor.SelectionStart == 1 && editor.SelectionLength == 3,
                    "A repeated layout must preserve the editor clip and selection.");
                Require(surface.NavigateTab(false), "Tab from notes failed");
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "save" && surface.ProbeScene.VisibleFocus?.Id == "save" &&
                    ReferenceEquals(FocusManager.GetFocusedElement(surface.XamlRoot), surface));
                Require(surface.NavigateTab(false), "Tab from save failed");
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "preview");
                Require(surface.NavigateTab(true), "Shift+Tab from preview failed");
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "save");
                Require(surface.NavigateTab(true), "Shift+Tab from save failed");
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "notes" &&
                    ReferenceEquals(FocusManager.GetFocusedElement(surface.XamlRoot), editor));
                var again = FrameworkElementAutomationPeer.CreatePeerForElement(surface)!.GetChildren();
                Require(ReferenceEquals(again.Single(p => p.GetAutomationId() == "notes"), editorPeer) &&
                    ReferenceEquals(again.Single(p => p.GetAutomationId() == "save"), peers.Single(p => p.GetAutomationId() == "save")),
                    "Native and scene peers must survive layout and focus changes");
#if DEBUG
                if (!inspect)
                {
                    await CheckReloadAsync(surface, liveReload);
                }
#endif
                report = $"PASS. Reactive text, carousel, native plane fallback, corners, selection, enabled state, focus and peers. Initial backend: {initialBackend}. Backend after switching: {window.ActualRenderBackend}. Scale: {surface.XamlRoot.RasterizationScale}. Live Hot Reload requested: {liveReload}; inspect-only: {inspect}.";
            }
            catch (Exception error)
            {
                report = $"FAIL. {error}";
                Environment.ExitCode = 1;
            }

            await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), $"FluentWinUI-textbox-{Environment.ProcessId}.txt"), report);
            if (!inspect)
                window.Close();
        }
    }

#if DEBUG
    // For a real Hot Reload session, run --test-text-box --live-reload and
    // change this return value to 1, 2 and 3 in sequence without restarting.
    private static int ReloadRevision() => 0;

    private static async Task CheckReloadAsync(FluentSurface surface, bool live)
    {
        // App combines command-line and packaged activation arguments. Do not
        // silently run the simulated loop when a packaged F5 asks for live VS edits.
        int attempts = 0, clicks = 0, revision = 0, observed = -1, clickedRevision = -1;
        LayoutBox Box(string id) => surface.ProbeScene.Boxes.ToArray().Single(b => b.Node.Id == id);
        bool Ready(string id) => surface.ProbeScene.Boxes.ToArray().Any(b => b.Node.Id == id);
        void Compose()
        {
            attempts++;
            observed = live ? ReloadRevision() : revision;
            int handlerRevision = observed;
            var root = FluentElement.Button("reload").Text(observed == 0 ? "Old" : "New")
                .Width(200).Height(50).Rotate(y: 38).OnClick(() => { clicks++; clickedRevision = handlerRevision; });
            if (observed == 2) root.Apply(surface);
            else surface.Mount(root);
            if (observed != 0) surface.ShowPopup(UI.Text("Popup", "replacement"), false);
            // Revision 1 now fails via the real invalid-popup contract, not an
            // artificial throw. Both pending roots and popups must roll back.
            if (observed == 1) surface.ShowPopup(UI.Text("Invalid", "invalid-place").Place(left: 8), false);
            if (observed == 2) throw new InvalidOperationException("Intentional Hot Reload failure.");
        }

        surface.SetComposition(Compose);
        await WaitForAsync(() => Ready("reload"));
        Require(surface.FocusElement("reload"), "Projected button must be focusable.");
        var original = Box("reload");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(surface)!.GetChildren()
            .Single(p => p.GetAutomationId() == "reload");
        Require(original.Node.HasProjection && Math.Abs(peer.GetBoundingRectangle().Width -
            original.ProjectedBounds.Width * surface.XamlRoot.RasterizationScale) < 1, "Projected UIA bounds.");
        surface.ShowPopup(FluentElement.Button("prior").Text("Prior").Width(100).Height(30), true);
        await WaitForAsync(() => Ready("prior"));
        Require(surface.FocusElement("prior"), "Original popup must be focusable.");
        var previous = surface.ProbeScene.Focused;
        for (revision = 1; revision <= 3; revision++)
        {
            int before = attempts;
            if (live)
            {
                await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), $"FluentWinUI-live-{Environment.ProcessId}.txt"),
                    revision.ToString(System.Globalization.CultureInfo.InvariantCulture));
                for (int i = 0; observed != revision && i < 1200; i++) await Task.Delay(100);
            }
            else
            {
                FluentHotReload.UpdateApplication(null);
                await WaitForAsync(() => observed == revision);
            }
            Require(observed == revision && attempts == before + 1, $"Reload {revision} did not run exactly once.");
            if (revision < 3)
                Require(Box("reload").Node == original.Node && Box("reload").Node.Text == "Old" &&
                    surface.ProbeScene.Focused == previous && Ready("prior") && Box("prior").Node == previous &&
                    surface.ProbeScene.IsPopupOpen && !Ready("replacement"),
                    $"Failed composition {revision}: focus={surface.ProbeScene.Focused?.Id}, popup={surface.ProbeScene.IsPopupOpen}, " +
                    $"prior={Ready("prior")}, replacement={Ready("replacement")}, same root={Box("reload").Node == original.Node}");
        }
        await WaitForAsync(() => Ready("replacement") && Box("reload").Node.Text == "New");
        Require(!Ready("prior") && Box("reload").Node != original.Node,
            "Successful revision must replace the old root and popup.");
        Require(surface.DismissPopup(), "The replacement popup must close.");
        Require(surface.FocusElement("reload") && surface.ProbeScene.Focused?.Id == "reload",
            $"The recovered root must take focus; actual={surface.ProbeScene.Focused?.Id}, popup={surface.ProbeScene.IsPopupOpen}");
        Require(clicks == 0, $"Unexpected activation before explicit recovery click: {clicks}.");
        bool activated = surface.ProbeScene.ActivateFocused(FluentKey.Enter);
        Require(activated && clicks == 1 && clickedRevision == 3,
            $"Recovered handler: activated={activated}, clicks={clicks}, handlerRevision={clickedRevision}, focus={surface.ProbeScene.Focused?.Id}");
    }
#endif

    private static TextBox? FindTextBox(DependencyObject parent, string id)
    {
        if (parent is TextBox editor && AutomationProperties.GetAutomationId(editor) == id)
            return editor;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (FindTextBox(VisualTreeHelper.GetChild(parent, i), id) is { } match)
                return match;
        }
        return null;
    }

    private static async Task WaitForAsync(Func<bool> check)
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            if (check())
                return;
            await Task.Delay(30);
        }
        throw new TimeoutException("The native editor did not reach its expected state.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
