# Atlas · Presets para FluentWinUI

Dos capas opcionales: **FluentWinUI.Presets** (Core/Skia portable) y **FluentWinUI.Presets.WinUI** (adaptador). Es código fuente de integración, no un paquete publicado.

## En una ventana WinUI normal

Referencia FluentWinUI.Presets.WinUI. No se necesitan matemáticas, interpolación, temporizadores ni lambdas.

~~~csharp
using FluentWinUI.Core;
using FluentWinUI.Presets;
using FluentWinUI.Presets.WinUI;
using static FluentWinUI.Core.Fluent;

public sealed class Ventana : Microsoft.UI.Xaml.Window
{
    readonly PresetWindowView vista;
    readonly PresetMenu categorias;

    public Ventana()
    {
        vista = new(this); // Auto-Dispose cuando se cierra esta ventana.
        categorias = vista.Stage.Menu("categorias", MenuMotion.ChipScroller,
            "Diseño", "Motion", "3D", "Tipografía");
        vista.Stage.Show(Inicio);
    }

    FluentElement Inicio() => VStack(8, categorias.Build(), Button("Ver mapa", AbrirMapa));
    void AbrirMapa() => vista.Stage.Transition(Mapa, PageMotion.CurvedWipe);
    FluentElement Mapa() => Text("Mapa de Nicaragua");
}
~~~

Puedes definir las páginas en cualquier clase. Si la ventana tiene XAML, pasa el FluentHost de esa región: `new PresetWindowView(this, miHost)`. El adaptador no borra contenido nativo en silencio. **No uses `using var` en el constructor**: lo dispondría al salir. Si retiras el host antes del cierre, llama a Dispose.

- `vista.Stage.Transition(Mapa, PageMotion.LabelCurtain, durationMs: 600, label: "MAPA");`
- `categorias.OnSelect(Seleccionar);` recibe `void Seleccionar(int indice, string etiqueta)`.
- `vista.AttachContextMenu(miControlWinUI, acciones)`: petición de contexto real (ratón/teclado). `vista.AttachCommandPalette(miControlWinUI, comandos)`: Ctrl+K. `vista.ShowBottomSheet(hoja)`: hoja junto al borde inferior con cierre nativo.
- `vista.Stage.Remove(acciones)` también suelta el atajo, el menú contextual o el scroll asociado. Si al cerrar A tu código abre C, la nueva petición gana: el cierre de A no manda el foco a C ni oculta ese menú.
- `vista.AttachScrollBar(scrollViewer, barra)`: seguimiento del scroll de WinUI. Con scroll propio, pasa el offset real en DIPs con `barra.ScrollTo(offset)`. El constructor no adivina qué scroll quieres vigilar.
- `MenuItems("explorar", MenuMotion.DrillDownMenu, new PresetItem("Diseño", new PresetItem("Color"), new PresetItem("Tipografía")))`. Las ramas abren un nivel; solo las hojas lanzan OnSelect. Hasta 128 entradas / 12 niveles; radial hasta ocho.
- Si la app ya tiene reloj: `new PresetStage(montar, invalidar, obtenerViewport)`. Avanza con `Advance(delta)` solo mientras FrameDemand sea true. Todos los menús del mismo Stage y los flyouts comparten ese reloj.
- Galería: abre `samples/PresetGallery/Windows/PresetGallery.csproj` en Visual Studio y pulsa F5. “Ver los 20 menús” abre el catálogo; “Opciones” al fondo del cuaderno permite elegir la transición. Este consumidor es unpackaged; la matriz packaged/unpackaged del motor es otra validación.

## Qué hay implementado

Interpretaciones propias de los nombres de dos referencias **estáticas**, no reproducciones de los reels.

|Transiciones|Resultado|
|---|---|
|CurvedWipe / TornPaper|Borde Bézier / papel dentado determinista.|
|BlockWipe / GradientMelt|Mosaico intercalado / frente ondulado con transparencia.|
|LabelCurtain / PanelSlide|Seis cortinas alternas con rótulo opcional / dos páginas se empujan.|
|ImageSlide / StretchType|Revelado con desplazamiento vertical / expansión horizontal de la página.|
|SoftWipe / LiquidType|Borde suavizado / distorsión lateral por franjas con mezcla.|

StretchType y LiquidType trabajan sobre la página. Usa una página de título para dar ese efecto al texto; no son deformación vectorial de glifos.

|Menús|Comportamiento|
|---|---|
|HamburgerToX / KebabPop|Indicadores de tres líneas que cruzan o tres puntos animados; abrir, seleccionar y cerrar.|
|BubbleTabBar / WormPagination|Burbuja o indicador elástico viaja a la nueva selección.|
|SidebarCollapse / SideRailMarker|Contraer/expandir las opciones; marcador vertical de la selección.|
|RadialMenu / CascadeDropdown|Opciones en anillo discreto ajustable al tamaño; entrada de filas en cascada.|
|BreadcrumbExpand / BottomSheetMenu|Ruta con separadores; hoja con entrada desde abajo y anclaje nativo opcional.|
|FlipMenu3D / ContextMenu|Proyección de cada fila sobre una bisagra; acciones contextuales con flyout WinUI opcional.|
|CommandPalette / LabelTabExpand|Buscador en editor nativo; texto completo en el tab activo e inicial/glifo en los demás.|
|HideOnScrollBar / DockMagnify|Ocultar/restaurar según dirección del scroll; proximidad del puntero magnifica marcadores.|
|DrillDownMenu / BouncyTabIcons|Navegación por niveles con vuelta; salto del indicador seleccionado.|
|SwipeTabs / ChipScroller|Una página por deslizamiento; ventana de tres chips con flechas/swipe.|

Son controles reutilizables: OnSelect es donde conectas contenido real. Se exponen como botones etiquetados; **no se afirma** un rol UIA especial TabItem/MenuItem donde no existe. Los indicadores de dock/bounce son gráficos simples. El modo inline no es un modal: usa el adaptador WinUI si quieres cierre al pulsar fuera, foco modal o petición de contexto.

## Accesibilidad, memoria y límites

- Mientras cambian las páginas se muestran imágenes sin hit targets; ningún botón invisible recibe clics/Tab. Se restaura la página viva al terminar. Una petición nueva reemplaza la anterior. Cambio de tamaño/DPI/paleta o reducción de movimiento: se termina la transición y vuelve el layout vivo.
- Los menús usan botones reales, nombres accesibles, flechas, Inicio/Fin, Escape y activación normal por teclado. Algunos bloquean controles que se mueven hasta terminar la entrada. El adaptador comunica el foco y respeta movimiento reducido/alto contraste.
- Máximo **4 194 304 píxeles por imagen**, hasta 8192 por dimensión. Si se excede o una página contiene un editor nativo visible, se navega directamente. La captura es síncrona; el coste del primer frame debe medirse en la PC objetivo. No equivale a 60 FPS garantizados.
- Cada petición llama una sola vez a la fábrica del destino: se captura el builder saliente ya construido antes de crear el entrante. Guarda el estado persistente de selección/scroll en la app. El fallback declarativo no conserva foco, cursor, tooltip o hover transitorios ni overlays externos. Un host con píxeles actuales puede proporcionar Stage.CaptureOutgoing; la imagen devuelta debe tener dimensiones físicas exactas y transfiere su propiedad al Stage.
- Linux verificó escenas Raster. Narrador/UIA, IME, GPU real y equivalencia packaged/unpackaged requieren Windows. El frontend de galería incluye el editor real de WinUI; un PNG Raster no simula ese editor.
