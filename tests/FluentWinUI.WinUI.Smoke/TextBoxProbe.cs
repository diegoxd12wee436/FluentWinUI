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
    internal static FluentWindow Open(FluentRenderBackend backend, bool inspect)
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

        FluentElement.Panel("form").Opacity(() => formOpacity).Child(name, notes, save).Apply(window);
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
                Require(editor.CornerRadius is { TopLeft: 12, TopRight: 3, BottomRight: 15, BottomLeft: 6 },
                    "The native editor preserves the four corners in clockwise order.");
                Require(!nameEditor.AcceptsReturn && editor.AcceptsReturn, "Single and multiline defaults diverged");
                Require(editor.Text == notes.Text && edits == 1, "Initial text or its notification was lost");
                editor.Text = "Expedición 🧭\rملاحظات";
                await WaitForAsync(() => notes.Text == editor.Text && edits == 2);
                var peers = FrameworkElementAutomationPeer.CreatePeerForElement(surface)!.GetChildren();
                var editorPeer = peers.Single(peer => peer.GetAutomationId() == "notes");
                string editorName = editorPeer.GetName();
                var editorRole = editorPeer.GetAutomationControlType();
                Require(editorName == "Notas de expedición" && editorRole == AutomationControlType.Edit,
                    $"Expected the accessible editor label and Edit role; received '{editorName}' ({editorRole})");
                ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peers.Single(peer => peer.GetAutomationId() == "save")
                    .GetPattern(PatternInterface.Invoke)).Invoke();
                Require(saved == editor.Text, "The action must read the current editor value");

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
                var previousFrames = window.RenderedFrameCount;
                window.AppWindow.Resize(new Windows.Graphics.SizeInt32(690, 520));
                window.RenderBackend = initialBackend == FluentRenderBackend.Gpu ? FluentRenderBackend.Raster : FluentRenderBackend.Gpu;
                await WaitForAsync(() => window.RenderedFrameCount > previousFrames);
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
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "save" &&
                    ReferenceEquals(FocusManager.GetFocusedElement(surface.XamlRoot), surface));
                Require(surface.NavigateTab(true), "Shift+Tab from save failed");
                await WaitForAsync(() => surface.ProbeScene.Focused?.Id == "notes" &&
                    ReferenceEquals(FocusManager.GetFocusedElement(surface.XamlRoot), editor));
                var again = FrameworkElementAutomationPeer.CreatePeerForElement(surface)!.GetChildren();
                Require(ReferenceEquals(again.Single(p => p.GetAutomationId() == "notes"), editorPeer) &&
                    ReferenceEquals(again.Single(p => p.GetAutomationId() == "save"), peers.Single(p => p.GetAutomationId() == "save")),
                    "Native and scene peers must survive layout and focus changes");
                report = $"PASS. Native paint, corners, selection, enabled state, focus and peers. Initial backend: {initialBackend}. Backend after switching: {window.ActualRenderBackend}.";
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
