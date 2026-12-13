using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

public static class FluentDialog
{
    [ThreadStatic]
    private static SemaphoreSlim? _dialogs;

    /// <summary>Starts a dialog. Show it from an async method on the UI thread once the owner is loaded.</summary>
    /// <example>
    /// <code>
    /// using FluentWinUI.Hosting;
    /// using Microsoft.UI.Xaml.Controls;
    ///
    /// var result = await FluentDialog.Design("Guardar cambios")
    ///     .Content("¿Quieres guardar los cambios?").Size(420, 200).BorderRadius(16)
    ///     .PrimaryButton("Guardar").CloseButton("Cancelar").ShowAsync(this);
    /// if (result == ContentDialogResult.Primary)
    ///     Save();
    /// </code>
    /// </example>
    public static FluentDialogBuilder Design(string title) => new(title);

    public static Task<ContentDialogResult> ShowAsync(FrameworkElement owner, string title, object content,
        string closeText = "Cerrar", string? primaryText = null) =>
        Design(title).Content(content).CloseButton(closeText).PrimaryButton(primaryText).ShowAsync(owner);

    internal static async Task<ContentDialogResult> ShowAsync(FrameworkElement owner, Func<ContentDialog> createDialog)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!owner.DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Open the dialog on the owning UI thread.");

        var dialog = createDialog();
        var gate = _dialogs ??= new SemaphoreSlim(1, 1);
        await gate.WaitAsync();
        try
        {
            if (owner.XamlRoot is not { } root)
                return ContentDialogResult.None;
            dialog.XamlRoot = root;
            dialog.RequestedTheme = owner.ActualTheme;
            owner.ActualThemeChanged += SyncTheme;
            try
            {
                return await dialog.ShowAsync();
            }
            finally
            {
                owner.ActualThemeChanged -= SyncTheme;
            }
        }
        finally
        {
            gate.Release();
        }

        void SyncTheme(FrameworkElement sender, object args) => dialog.RequestedTheme = sender.ActualTheme;
    }
}
