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

## Perfiles de render

Hay dos perfiles efectivos. `Performance` es el predeterminado: anima con cada
oportunidad del compositor mientras haya trabajo activo, sin un límite artificial
de 60 FPS. `BatterySaver` limita las animaciones a un objetivo de 30 FPS y
reduce el caché GPU. Ambos conservan la resolución física, el escalado DPI y el
renderizado bajo demanda cuando la escena está quieta. Los cambios de entrada y
los repintados solicitados no quedan esperando al limitador de animaciones.

```csharp
var host = VStack(Text("Hola"), Button("Guardar")).Apply(this).Host!;
host.RenderProfile = FluentRenderProfile.BatterySaver;
// Volver al modo predeterminado:
host.RenderProfile = FluentRenderProfile.Performance;
```

El backend sigue siendo independiente: `FluentRenderBackend.Auto` prefiere Raster
salvo blur de fondo o tarjetas que requieran GPU; `Raster` y `Gpu` permiten pedir
el backend explícito (GPU conserva los fallbacks existentes). Cuando usa GPU,
Performance puede seleccionar ANGLE sobre un adaptador fisico diferente al
perfil BatterySaver. No confundir los efectos del adaptador con la cadencia
de render. El compositor y la complejidad de la escena determinan los FPS
reales: 120/144/240 Hz no garantizan esa cantidad de cuadros por segundo.

El miembro anterior `FluentRenderProfile.Auto` queda oculto de IntelliSense
y se interpreta como Performance, conservando sus valores binarios existentes.
Para elegir ahorro, solicitar BatterySaver. La preferencia de animaciones
reducidas del sistema sigue respetándose en ambos perfiles.
