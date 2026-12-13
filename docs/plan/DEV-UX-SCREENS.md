# FluentWinUI desde la perspectiva de un desarrollador nuevo

Revisión independiente de la API pública con tres bocetos para Cantera. Cada pantalla pone a prueba un flujo distinto. Los fragmentos usan métodos presentes en el código y presuponen datos, recursos y manejadores de la aplicación. La revisión se hizo sobre el código. Los bocetos todavía no se ejecutaron como pantallas y no se midieron tiempos ni líneas ahorradas.

`.Child(...)`, los controles de fábrica y los tamaños `double` hacen fácil leer el árbol y probar una idea. El salto de dificultad aparece al querer que la misma pantalla reaccione a cambios de ancho, datos y estado. En esos casos el desarrollador empieza a gestionar coordenadas, nodos o repintados.

## 1. Biblioteca de expediciones

```text
Ventana amplia
┌─────────────────────────────────────────────────────────────────────┐
│ CANTERA    Biblioteca de expediciones            [Guardadas] [Ajustes]│
├────────────────┬────────────────────────────────────────────────────┤
│ Región         │ Valle de ceniza              [Preparar partida]    │
│ [Todas     ▾]  ├────────────────┬─────────────────┬─────────────────┤
│                │ [Portada]      │ [Portada]       │ [Portada]       │
│ Dificultad     │ Ruinas del sur │ Paso del cobre  │ Cuenca seca     │
│ [Cualquiera ▾] │ 12 min · Fácil │ 20 min · Media  │ 35 min · Alta   │
└────────────────┴────────────────┴─────────────────┴─────────────────┘

Ventana estrecha
┌─────────────────────────────┐
│ Biblioteca         [Filtros]│
│ Valle de ceniza             │
│ [Preparar partida]          │
│ [Portada] Ruinas del sur     │
│ [Portada] Paso del cobre     │
└─────────────────────────────┘
```

La acción de la partida destacada usa el acento menta de Cantera. Las tarjetas muestran portada, nombre y dificultad. Al estrechar la ventana, los filtros pasan a un botón y la biblioteca baja a una columna. Una selección sin coincidencias muestra «No hay expediciones» y ofrece «Limpiar filtros». Al volver de una expedición se conserva el desplazamiento.

Con la API actual, las tarjetas y la cuadrícula adaptan el número de columnas de forma directa.

```csharp
using static FluentWinUI.Core.FluentElement;

Panel("biblioteca").Grid(minColumnWidth: 220, gap: 12).Child(
    Card("ruinas").VStack(8).Padding(12).Child(
        Panel("ruinas-portada").Height(110).ImageFile(portadaRuinas),
        Design("ruinas-titulo").Text("Ruinas del sur"),
        Button("ruinas-abrir").Text("Abrir ficha").OnClickAsync(AbrirRuinasAsync)));
```

`Grid` resuelve las columnas, pero el cambio de filtros laterales a un botón requiere composición por ancho. `VirtualList` realiza filas verticales uniformes por índice. El caso de biblioteca pide desplazamiento para una composición normal y una forma de actualizar resultados conservando foco y posición por ID. Probaría primero ancho mínimo y crecimiento por hijo, una regla por ancho del contenedor y un desplazamiento vertical reutilizable. [Layout público](../../FluentWinUI.Core/FluentElement.Layout.cs) · [VirtualList](../../FluentWinUI.Core/FluentElement.VirtualList.cs)

## 2. Ajustes de partida

```text
┌───────────────────────────────────────────────────────────────┐
│ Ajustes de partida                             [Volver]       │
├───────────────────────────────┬───────────────────────────────┤
│ Perfil                        │ Audio                         │
│ Nombre de partida             │ Volumen del entorno       60% │
│ [Valle de ceniza          ]   │ ━━━━━━━━━━━●───────────────    │
│ Dificultad [Exploración  ▾]   │ Música                 [Sí  ] │
├───────────────────────────────┴───────────────────────────────┤
│ Cambios sin guardar                         [Descartar] [Guardar]│
└───────────────────────────────────────────────────────────────┘
```

El formulario pasa a una columna en ventanas estrechas. El pie de acciones permanece accesible al desplazar el contenido. Si se borra el nombre, aparece «Escribe un nombre» bajo el campo y se deshabilita Guardar. Un fallo al guardar conserva los valores editados y permite reintentar. El recorrido con Tab sigue el orden visible.

Con la API actual, los controles de audio y el botón se declaran sin código de dibujo.

```csharp
Panel("audio").VStack(8).Child(
    Design("audio-titulo").Text("Audio"),
    Slider("volumen", 0, 100, 5, 60).OnValueChanged(ActualizarVolumen),
    Toggle("musica", isOn: true).OnToggled(ActualizarMusica),
    Button("guardar").Text("Guardar").OnClickAsync(GuardarAsync));
```

Para terminar el flujo con la misma API hacen falta campo de texto y selector, etiquetas asociadas, estado deshabilitado y una forma pública de actualizar valor, texto y error tras la interacción. El host ya tiene lógica de foco y activación por teclado. Usaría esos comportamientos en los nuevos controles y dejaría que el motor solicite el repintado o relayout al cambiar el estado. [Controles públicos](../../FluentWinUI.Core/FluentElement.Controls.cs) · [Captura de configuración al montar un hijo](../../FluentWinUI.Core/FluentElement.cs) · [Entrada por teclado](../../FluentWinUI/Hosting/FluentSurface.Accessibility.cs)

## 3. Mapa de expedición

```text
┌───────────────────────────────────────────────────────────────────┐
│ Valle de ceniza                               [−] [100 %] [+]     │
├───────────────────────────────────────────────────────────────────┤
│             ● Campamento                                         │
│              ╲                                                   │
│               ● Mirador · 08 min          ┌────────────────────┐ │
│                ╲                          │ Mirador             │ │
│                 ○ Cruce de la cantera     │ [Marcar destino]    │ │
│                                           └────────────────────┘ │
├───────────────────────────────────────────────────────────────────┤
│ Arrastra para mover el mapa                    [Centrar mapa]     │
└───────────────────────────────────────────────────────────────────┘
```

El mapa es la capa principal. La navegación del mapa tiene botones con acceso por teclado. En ventana estrecha la ficha se ancla abajo y mantiene visibles los controles de zoom. Un marcador admite hover y selección. Un arrastre mueve el mapa, un clic selecciona el marcador y una cancelación termina el gesto. El zoom y el desplazamiento se aplican a la ruta y sus marcadores; la ficha se queda fija.

Con la API actual, se dibuja la ruta con formas y se delega el gesto al manejador local.

```csharp
using FluentWinUI.Skia;

Panel("ruta").Shapes("#9AE9CB",
    Shape.Line(45, 36, 130, 96, width: 2), Shape.Circle(130, 96, 5))
    .OnPointer(ManejarMapa);
```

`OnPointer` ya entrega movimiento y liberación al elemento capturado, y `HitTest` permite limitar el área interactiva. El trabajo manual empieza al sincronizar un marcador dibujado con su área clicable tras aplicar zoom, traslación o DPI. Probaría anclaje de hijos sobre una capa, transformaciones compartidas entre render e interacción y un gesto de arrastre con umbral y cancelación. [Dibujo declarativo](../../FluentWinUI.Skia/SkiaDrawingExtensions.cs) · [Hit test y eventos de puntero](../../FluentWinUI.Core/FluentElement.Custom.cs)

## Cómo podría escribirse

Estos métodos son propuestas para probar la ergonomía de cada flujo. Las firmas se pueden ajustar al implementarlos.

```csharp
// Biblioteca. La regla usa el ancho del contenedor.
Panel("biblioteca").HStack(16).WhenNarrow(640, p => p.VStack(12));

// Ajustes. El modelo actualiza el valor, la validación y Guardar.
TextBox("nombre").Label("Nombre de partida").Bind(partida.Nombre);
Button("guardar").Text("Guardar").Enabled(partida.PuedeGuardar);

// Mapa. Ruta y marcadores comparten sistema de coordenadas.
Panel("mapa").Overlay().Child(
    Panel("mundo").Translate(mapa.X, mapa.Y).Scale(mapa.Zoom).Child(ruta, marcadores),
    ficha.Anchor(Anchor.BottomRight));
```

## Prioridades para el motor

| Orden | Propuesta | Prueba de aceptación |
| --- | --- | --- |
| 1 | Layout adaptable con medidas mínimas y máximas, reparto de espacio, alineación por hijo, reglas por ancho y desplazamiento general. | La Biblioteca reordena filtros y columnas al estrecharse. El formulario mantiene accesibles las acciones con contenido largo. |
| 2 | Actualizaciones por ID, estilos reutilizables por estado, entrada de texto y selección. | Mostrar el error, bloquear Guardar y reintentar conserva el campo editado y el foco. Actualizar los filtros conserva la selección si el ítem sigue presente. |
| 3 | Anclajes, transformaciones de subárbol y gestos reutilizables. | Ruta y áreas interactivas coinciden al ampliar y desplazar el mapa. Al arrastrar desde un marcador, solo cambia la posición del mapa. |

Para que la API se sienta como CSS, haría que los valores del tema, la variante del control, las propiedades locales y el estado interactivo tengan un orden predecible. Un desarrollador debería poder reutilizar la apariencia de un botón y seguir ajustando radio, icono, color o tamaño en una sola llamada encadenada. Después, probaría con una persona el recorrido completo de crear la tarjeta, ajustar el layout y cambiar su estado desde el código. [Plan de validación de la API](PLAN.md#api-que-se-pretende-validar)
