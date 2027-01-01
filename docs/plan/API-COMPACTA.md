# FluentWinUI — guía canónica de API compacta (Goals 11A–13A)

Para una nueva interfaz, importa **una** fábrica: Fluent. No combines su import estático con UI y FluentElement. Las factories anteriores siguen disponibles y conservan sus contratos.

## Ventana normal Visual Studio

Visual Studio crea la clase Window e InitializeComponent. Instala el contenido Fluent en el área vacía de la ventana:

~~~csharp
using FluentWinUI.Core;
using FluentWinUI.Hosting;
using Microsoft.UI.Xaml;
using static FluentWinUI.Core.Fluent;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        VStack(gap: 12,
            Text("Ventas", size: 24),
            Chart(30, 50, 43, 70).Bars(),
            Button("Guardar", Save))
            .Pad(16).Apply(this);
    }

    void Save() { /* lógica de aplicación */ }
}
~~~

Apply agrega a Window, Page, UserControl, FluentHost o Grid vacío (slot). Un solo host por destino. Para XAML existente, elige slot vacío explícito: Apply no elimina controles nativos. SetFluentContent(root) es reemplazo deliberado; Mount(root) recompone host existente. AppliedElement es opcional, se puede ignorar; no representa control XAML. Permite acceder al host y TryFocus() en hilo UI, y una composición de reemplazo invalida el handle. Legacy Apply(IFluentParent) permanece void. Host.Compose(Build) es opt-in para recomposición Debug; Apply de snapshot no recompone un constructor ejecutado una vez.

Para navegar con Frame.Navigate(typeof(Page)), usa una Page nativa creada con plantilla XAML y su x:Class/InitializeComponent. Una Page instanciada directamente desde C# admite Apply, pero Frame.Navigate de WinUI exige metadata XAML/WinRT de la clase; el control nativo sin Fluent confirmó AV en una Page C#-only. Ver [Microsoft WinUI #6605](https://github.com/microsoft/microsoft-ui-xaml/issues/6605).

## Layout, texto y estilo

~~~csharp
HStack(gap: 9,
    Circle(32, "#78E4C7"),
    VStack(gap: 0,
        Text("FLUENT", size: 17, weight: TextWeight.Bold),
        Text("GALLERY", size: 10, color: ThemeColor.Muted)))
    .Pad(12).Apply(scene);
~~~

- Text de Fluent mide su altura según tipografía, padding y wrap, sin mínimo fijo de 32 DIP de UI.Text legacy. Font/color/size explícitos siguen disponibles. Height fijo preserva disposición legacy; botones/controles conservan mínimos de interacción. Text(State<string>,...) y Text(Func<string>,...) mantienen binding.
- Usa Color(ThemeColor.Muted) o color literal #RRGGBB / #AARRGGBB; ColorRef acepta string, UiColor o ThemeColor sin boxing en factories Text/Circle.
- Center, Start, End, Stretch son constantes tipadas Align. Center() ya centra ambos ejes; VAlign(Center) sólo vertical; Align(Center,Start) configura dos. Pad es alias tipado de Padding; Bg de Background y Color de TextColor. BorderRadius canónico, preserva nombres originales y tipo del control.
- HStack(gap:9,...), VStack(gap:0,...), HStack("id",gap:9,...) tienen overload gap requerido. HStack(...).Gap(9) sigue funcionando.
- Distribute(Justify.Between/Start/Center/End/Around/Evenly) mide tamaños preferidos y reparte sobrante después de Grow y gap mínimo. No crea Spacer implícito. Spacer permanece para separación asimétrica/fija. En scroll ilimitado no distribuye sobrante.
- Circle(diameter,color) forma 1:1 con geometría/hit circular, encoge bajo constraints. Hoja, no contenedor; superponer con Overlay. No confundir Shape.Circle (descriptor de dibujo).
- En Overlay, Place(left:42,top:31) ubica por bordes físicos; Place(right:42,bottom:25) ancla esquina inferior derecha. Dos bordes opuestos estiran eje no fijado; fixed Width/Height/Size incompatible produce error. Evitar Margin/Align contradictorios. Center() = layout; Translate(...) = transformación visual.

~~~csharp
Overlay(
    Circle(190,"#A98DFF").Glow("#706FEE",65).Place(left:42,top:31),
    Circle(170,"#62E2C9").Glow("#56D4BE",60).Place(right:42,bottom:25),
    Card().Size(220,150).Glass().Center().Child(Text("Aurora",size:24)))
    .Height(280).Apply(scene);
~~~

Fluent.Card es tarjeta semántica disponible en Raster y GPU. FluentElement.Card conserva la tarjeta GPU explícita anterior. Glass() en fachada nueva usa material del tema; Glass(20) fija blur; Glass(20,tint) conserva control literal. High contrast del material nuevo es sólido sin blur. Card compacta retira sólo relleno opaco implícito al usar Glass; Bg explícito se respeta. Glass de fábrica legacy conserva material anterior. El efecto mezcla contenido previo del mismo host, no XAML externo.

Paleta independiente por escena/host: FluentPalette.Dark.With(ThemeColor.Muted,"#A3B0C8"). Host.PaletteOverride opcional y alto contraste del sistema gana. No se muta la paleta global.

## Chart: datos, no coordenadas

~~~csharp
Chart(30,50,43,70).Bars().Height(138).Apply(scene);
Chart([30,50,43,70]).Percent().Bars().Line()
    .Axes("LUN","MAR","MIÉ","JUE").Apply(scene);
~~~

Chart(params ReadOnlySpan<double> values) acepta valores sueltos, colección y array double[]. Copia datos al componer. Cantidades normales con dominio automático; Percent() exige 0..100 y rótulos %. Bars y Line agregan marcas explícitas de la misma serie. GridLines(...) controla líneas del gráfico (Grid(...) es layout). Domain, PlotInsets, Axes(false), Bars (ancho/gradiente/radio), Line, Points y Order(PlotOrder.ByPoint) permiten control equivalente a dibujo manual. Empty, constante, negativos y finitos extremos tienen reglas verificadas; NaN/infinito invalidan datos.

**Límites actuales:** series con datos distintos, tooltip/picking por dato, actualización dinámica y navegación avanzada quedan para 13B; Chart conserva hit/2.5D del elemento. SizeMode.Hug/Fill genérico se difiere para estudio de constraints; Place/Grow/Align cubren usos probados. 3D real, recipes y Figma no pertenecen a estos Goals.

## Compatibilidad y pruebas

El manifiesto API compacto generado de metadata enumera firmas/overloads reales; preferir escritura canónica para IA y conservar alias compatibles. [Guía legacy](../../CHEATSHEET.md) para métodos avanzados y ejemplos previos. No mezclar imports estáticos. Modos --compact-text, --compact-layout, --compact-chart, --compact-extra prueban las funciones nuevas. La ejecución sin flag conserva toda la batería anterior.

### Estabilización: composición y caras

- `Back(content)` reemplaza el reverso. Su ID explícito debe ser distinto del de los hijos del frente; el ID automático del reverso permanece estable cuando cambia el frente. `FlipOnClick()`, `FlipOnHover()` y `Flipped(true)` requieren `Back(...)` antes de montar. El orden de encadenar estos métodos no importa. El dueño del giro no puede compartir un único Scroll con las dos caras; pon un Scroll dentro de cada cara para que sus viewports sean independientes.
- `Place(...)` exige que el padre sea Overlay en las variantes responsive donde se muestra. Una variante incompatible con hijo anclado incondicional se rechaza al capturar, no al redimensionar. El texto de un elemento anclado puede actualizarse; el motor solicita una disposición completa cuando el fast path no conserva el contexto.
- La oclusión completa certificada de un plano opaco impide activar mediante el teclado un control que no se ve. Las superposiciones parciales o transparentes siguen accesibles. Los popups con 2.5D registran sus propios planos, responden al puntero y restauran el foco al cerrar.
- Si un gestor de fuentes devuelve una cara sin métricas válidas se prueba una fuente de sistema alternativa; si ninguna sirve, se reporta un error útil en vez de medir texto a cero. Las fuentes válidas y su caché caliente no cambian.
