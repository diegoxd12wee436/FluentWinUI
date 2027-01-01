# Texto en movimiento para FluentWinUI

Módulo aditivo **FluentWinUI.TextPresets**. No reemplaza el renderer ni cambia los contratos de Core. Son interpretaciones originales de 20 patrones a partir de una lista y un fotograma, no copias temporales de un vídeo.

## Lo mínimo en una ventana normal

Añade una **referencia de proyecto** a `FluentWinUI.TextPresets/WinUI/FluentWinUI.TextPresets.WinUI.csproj` (sin publicar ni instalar un NuGet público). Si la ventana tiene contenido, usa su `FluentHost` existente, no reemplaces su raíz por otro host.

```csharp
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using FluentWinUI.TextPresets;
using static FluentWinUI.Core.Fluent;

// En el constructor de Window, tras InitializeComponent(); Ventana con un FluentHost llamado host.
var text = host.TextPresets();                             // UNA vez por vista
host.Mount(VStack(12,
    text.Text("SPLIT", TextMotion.SplitHalves),
    text.Text("Hola, Diego", TextMotion.Typewriter),
    text.Count(0, 2400),
    text.Replace("Borrador", "Listo", TextMotion.StrikeReplace)));
Closed += (_, _) => text.Dispose();
```

Texto animado = una llamada. No necesitas dividir letras, calcular máscaras ni escribir lambdas por efecto. La instancia puede pasarse a cualquier clase que construya parte de la pantalla; no necesita heredar de una ventana. El único callback del ejemplo libera la vista. `host.TextPresets()` observa la preferencia de animación y alto contraste, comparte el reloj del compositor del host sólo si hay animaciones y deja de pedir cuadros al descargar el host; al recargar reanuda sin sumar el tiempo oculto. Sigue Performance (predeterminado) o BatterySaver (objetivo 30 FPS) de ese host; la duración sigue en milisegundos reales activos.

```csharp
var headline = new TextLook(48, TextWeight.Bold, ThemeColor.AccentText, Align: TextAlignment.Center);
var title = text.Text("ÓRBITA", TextMotion.Wave, durationMs: 900, id: "hero", look: headline).Size(320, 82);
text.Replay("hero");   // reiniciar explícitamente
text.Finish("hero");   // cancelar la interpolación y mostrar el texto final
```

**`TextLook`** controla familia, tamaño, peso, color, alineación y ajuste. Reúsalo entre etiquetas. Encadena `.Size()`, `.Width()`, `.Place()`, `.Margin()` y layout de padres normalmente. No encadenes `.Font()`, `.TextColor()`, `.Text()`, `.Padding()`, `.Draw()` ni `UpdateText` al nodo animado: en esta variante aditiva el texto visual es una composición y el nodo reserva la geometría/accesibilidad del texto final. Pon el padding/decoración en el contenedor. Para actualizar contenido usa `text.Replace(...,id: "hero")` o `text.Text(...,id:"hero")` y monta el nuevo árbol. Usa un id distinto para dos etiquetas **vivas**; no es un nombre de plantilla.

## Catálogo y argumentos

| Patrón | Qué verás |
|---|---|
| Typewriter | Revela grupos de texto de uno en uno; acentos latinos combinados se mantienen juntos. |
| MaskRise | El texto asciende detrás de una máscara. |
| ScrambleDecode | Una secuencia determinista de glifos provisionales revela grupos definitivos. |
| GradientFlow | Un degradado móvil tiñe la tinta de las letras, no el fondo. |
| WordStagger | Las palabras aparecen sucesivamente con elevación. |
| BlurIn | Desenfoque gaussiano que se disipa. |
| LetterBounce | Las letras rebotan y se asientan. |
| MarkerHighlight | Una banda de marcador cruza la línea y desaparece. |
| NumberCountUp | `text.Count(2400, 0)` también cuenta hacia abajo. Enteros Int64; máximo 61 estados, cultura invariante. |
| RotatingWord | `text.Replace("DÍA", "NOCHE", TextMotion.RotatingWord)`: un término sale mientras el otro entra. |
| TrackingExpand | Las letras se separan hasta su espaciado normal. |
| OutlineToFill | Se forma una silueta de la tinta de la letra y aparece el relleno. |
| RgbGlitch | Dos canales coloreados y dos bandas se alinean, sin un bucle estroboscópico. |
| Wave | Una onda vertical viaja a lo largo de la palabra. |
| LetterFlip | Cada grupo bascula sobre un eje horizontal; proyección 2.5D, no malla física. |
| SquiggleUnderline | Se escribe una línea ondulada bajo el texto. |
| Extrude3D | Copias desplazadas de los contornos producen relieve 2.5D. |
| ZoomPunch | Acercamiento con sobrepaso y ajuste final. |
| StrikeReplace | `text.Replace("Borrador", "Listo")`: tacha el término anterior y entra el nuevo. |
| SplitHalves | Dos mitades horizontales desplazadas convergen en el texto íntegro. |

## Composición, accesibilidad y límites

* Un nodo lógico contiene el texto final (incluido el número final o reemplazo), sin un peer por letra ni notificaciones de texto por fotograma. La semántica del árbol se prueba en la nube; **Narrator/UIA físico requiere Windows**.
* Celda visual por grafema para latín de una línea que cabe en el ancho, hasta 96 grafemas/192 UTF-16. En RTL, escrituras contextuales, emoji, texto mixto/largo o wrapping, nunca se fragmenta un run: los efectos por letra usan el run completo, o aparición suave cuando fragmentarlo rompería el efecto. No es animación letra a letra para esos idiomas. El texto final usa exactamente las mismas capacidades/límites de shaping, bidi, fuentes, fallback y corte que `Fluent.Text`.
* Por encima de 4.096 unidades UTF-16 en uno de los dos textos se devuelve texto nativo estático, sin construir cachés de animación. La duración aceptada es 0 a 60.000 ms; 0 y movimiento reducido van al final inmediatamente. `ReducedMotion = false` no reinicia animaciones acabadas.
* La etiqueta reserva su geometría final desde el principio. Para una cuenta regresiva con un origen más ancho o un reemplazo largo en un espacio estrecho, da al control el ancho de diseño requerido (`.Width(…)`). Los cortes intencionales de Split/Mask y los desplazamientos se recortan al recuadro del elemento, no al de otro control.
* Un reloj por vista, no por etiqueta. Con un reloj central de la app usa `new TextPresetStage(host.InvalidateDrawing)`, comparte el delta de presentación con `stage.Advance(delta)` y con el stage de menús, y combina ambos `FrameDemand` por OR (si uno termina, el otro puede seguir). Configura `ReducedMotion` y actualízalo al cambiar preferencias. No apliques dos relojes al mismo stage. Todas las operaciones de UI y el `Dispose` se realizan en el hilo UI.
* Reutilizar un id jubila y libera la instancia anterior: monta el árbol nuevo en la misma operación de navegación. Usa `Remove(id)` al desmontar o `Clear()` después de desmontar todo. Las inscripciones anónimas son débiles; una etiqueta montada conserva su dibujo, no al revés. `Dispose` libera recursos nativos/cache. El estado de cada etapa pertenece a esa vista, no es global.
* Las visualizaciones se conservan como SKPicture vectoriales de texto ya moldeado, no imágenes a una DPI fija. El caché de cada etiqueta se invalida al cambiar tamaño/paleta. Scramble y conteo sólo regeneran la variante si cambia su paso (máximo 24/60 intermedios).
* No es un paquete publicado. No se proclama paridad de hardware, 5× XAML, reproducción exacta del reel ni cero asignaciones en todos los efectos.

## Pruebas reproducibles

Con el SDK .NET 10, desde la raíz del candidato global:

```text
dotnet run -c Release --project tests/FluentWinUI.TextPresets.Tests
dotnet run -c Release --project samples/TextPresetGallery -- TextMotion-Galeria.png TextMotion-SplitHalves.png
```

En Linux con Mesa EGL/GLES: añade `-- --gl` al primer comando. En Windows x64 compila `FluentWinUI.TextPresets/WinUI/FluentWinUI.TextPresets.WinUI.csproj`, monta la galería en un FluentHost de una ventana normal y prueba Debug/Release × empaquetado/no empaquetado × GPU/Raster, carga/descarga, cambio real de movimiento de Windows, foco, Narrator y cierre durante un efecto. Las dos PNG proceden del árbol Fluent real; no son diseños generados.

