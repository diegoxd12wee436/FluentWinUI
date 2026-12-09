using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml.Controls;

namespace FluentWinUI;

public sealed partial class HomePage : FluentPage
{
    private bool _showingConfirmation;

    protected override void Compose() =>
        FluentElement.Design("save").AsButton()
            .Text("Guardar")
            .Font("Segoe UI", 18).Bold()
            .Hover(scale: 1.04f)
            .Animate(AnimationCurve.EaseInOut, 180)
            .OnClick(Save)
            .Apply(this);

    private async void Save()
    {
        if (_showingConfirmation || XamlRoot is null)
            return;

        _showingConfirmation = true;
        try
        {
            await new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Guardar",
                Content = "El botón recibió la acción.",
                CloseButtonText = "Cerrar"
            }.ShowAsync();
        }
        finally
        {
            _showingConfirmation = false;
        }
    }
}
