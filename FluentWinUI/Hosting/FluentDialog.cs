using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI.Hosting;

public static class FluentDialog
{
    [ThreadStatic]
    private static SemaphoreSlim? _dialogs;

    public static async Task<ContentDialogResult> ShowAsync(FrameworkElement owner, string title, object content,
        string closeText = "Cerrar", string? primaryText = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!owner.DispatcherQueue.HasThreadAccess)
            throw new InvalidOperationException("Open the dialog on the owning UI thread.");

        var gate = _dialogs ??= new SemaphoreSlim(1, 1);
        await gate.WaitAsync();
        try
        {
            if (owner.XamlRoot is not { } root)
                return ContentDialogResult.None;
            return await new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                Content = content,
                CloseButtonText = closeText,
                PrimaryButtonText = primaryText ?? "",
                DefaultButton = primaryText is null ? ContentDialogButton.Close : ContentDialogButton.Primary
            }.ShowAsync();
        }
        finally
        {
            gate.Release();
        }
    }
}
