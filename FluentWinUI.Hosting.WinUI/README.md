# FluentWinUI.Hosting.WinUI

Host WinUI 3 para FluentWinUI, .NET 10 y Windows SDK 10.0.26100.0. El consumidor mantiene una ventana WinUI normal; el host integra Skia, entrada y accesibilidad.

Estado: candidato de desarrollo; no publicado. Todavía se requiere validar en Windows la instalación limpia del paquete, MSIX/unpackaged, GPU/Raster, trimming y Hot Reload. No se ha elegido licencia de publicación.

En un proyecto WinUI 3 creado con Visual Studio (con Windows App SDK 2.7.2), instala el paquete candidato desde un feed local. Core y Skia vienen como dependencias.

```csharp
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using static FluentWinUI.Core.Fluent;
using Microsoft.UI.Xaml;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        VStack(gap: 12, Text("Hola"), Button("Guardar")).Apply(this);
    }
}
```

Los destinos `Page`, `Grid` vacío, `UserControl` y `FluentHost` se admiten con la misma API. Un destino ocupado se rechaza: para reemplazar usa `SetFluentContent`. Configura packaged/unpackaged en el ejecutable WinUI, no en la biblioteca. El paquete Release no registra el mecanismo de Hot Reload de las composiciones del host compilado en Debug (usa el proyecto fuente Debug para esa modalidad). Los paquetes nativos WinUI de Skia se resuelven por RID.

No copies DLLs manualmente. Consulta el repositorio para los requisitos, comprobaciones y limitaciones.
