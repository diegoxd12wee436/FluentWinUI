# Estado de FluentWinUI

## Consolidación del motor antes de M9

Consulta la [guía de migración](CONSOLIDACION.md) y el [mapa de rendimiento](RENDIMIENTO.md) para la API de montaje, acciones cancelables, capas visuales, caché adaptable y diagnósticos. La validación de ventanas mantiene separados el uso normal, la recolección diagnóstica y la observación del compositor. M9 sigue pendiente.

## Base de integración · 13 de diciembre de 2026

- `FluentWinUI.Core` define la API fluida, el árbol, layout adaptable, puntero, animación y tipografía.
- `FluentWinUI.Skia` dibuja texto, imágenes y materiales, con caché de píxeles de 32 MiB.
- `FluentWinUI` aloja la escena en WinUI y selecciona raster o GPU. Incluye el laboratorio de materiales.
- `tests/FluentWinUI.Smoke` verifica sin ventana el dibujo, la interacción y el layout.
- La galería local tiene tres botones, blur, acrylic y una lista virtualizada de 100 000 filas.
- El Grid admite columnas fijas, `Auto` y proporcionales. El `FluentTextBox` usa un editor nativo de WinUI.
- Cantera calcula sus puntos de quiebre a partir del ancho interior de sus paneles en el motor de layout.
- El host recorre el foco con Tab y Shift+Tab, activa con Enter y Espacio, y ajusta el slider con flechas, Inicio y Fin.

## Temas y tokens

`FluentWindow.Theme` y `FluentPage.Theme` aceptan `FluentTheme.Light`, `FluentTheme.Dark` y `FluentTheme.System`. Sistema sigue el modo de aplicaciones de Windows. El tema se puede cambiar desde el hilo de interfaz con la escena montada.

```csharp
var window = new FluentWindow { Theme = FluentTheme.System };

FluentElement.Panel("panel").Background(ThemeColor.SurfaceRaised).Border(ThemeColor.Border)
    .Child(
        FluentElement.Button("save").Text("Guardar").UseButtonTheme(FluentButtonVariant.Accent),
        FluentElement.Button("details").Text("Detalles").UseButtonTheme().TextColor(ThemeColor.AccentText),
        FluentElement.Button("fixed").Text("Marca").Background("#233D3A")
            .TextColor("#9AE9CB").Hover(bg: "#29413F"))
    .Apply(window);
```

`Button(...)` y `.AsButton()` usan la variante estándar por defecto. `UseButtonTheme(...)` permite compartir `Standard`, `Accent`, `Subtle`, `Outline` y `Danger` entre botones, casillas, opciones de radio y desplegables. `Subtle` tiene fondo transparente en reposo, `Outline` añade el borde del tema y `Danger` usa colores semánticos de acción destructiva.

El tema suministra los colores de la variante. Las propiedades locales tienen prioridad sobre la variante y el renderizador aplica el estado al final. Un fondo local conserva su color base al hacer hover salvo que se configure `Hover`. La presión oscurece ese fondo por defecto y `PressedColor` permite elegir un token. El foco usa el borde del tema y el estado deshabilitado atenúa el texto y el fondo interactivo.

En Cantera Release x64 abierto con identidad de paquete, se probaron Claro, Oscuro y Sistema con el backend Raster. En Sistema se cambió Windows de Oscuro a Claro y de vuelta a Oscuro sin cerrar Cantera. El fondo, la barra de título, Ajustes y los botones temáticos se actualizaron en vivo. «Jugar» conservó sus colores explícitos. «Partida preparada» y la tarjeta seleccionada «Refugio al anochecer» se mantuvieron durante todos los cambios.

El smoke raster comprobó también los colores de reposo, hover y presión, la resolución de tokens locales, los colores explícitos y la conservación del foco y la pulsación durante un cambio de paleta. Pasó la suite completa de `FluentWinUI.Smoke`.
El smoke nativo de TextBox pasó en Debug x64, con cambio de Raster a GPU y conservación del texto y la selección.

### Colores semánticos por defecto

Las tarjetas usan `SurfaceRaised` con las dos rutas de renderizado, incluida la alternativa de Raster para una tarjeta que requiere GPU. Los interruptores y sliders usan tokens en el fondo, la pista y el indicador. `.ToggleColors(...)` conserva los colores explícitos. La galería adopta tokens para sus superficies, textos, botones y filas virtualizadas. Las muestras de degradado, materiales y dibujo siguen mostrando sus colores de ejemplo.

El smoke de Release verificó los colores en Claro y Oscuro, los estados del botón, el relleno de la tarjeta con y sin GPU disponible, la pista del interruptor y las dos secciones del slider. También verificó que el interruptor y el slider conservan sus valores al cambiar de paleta. En Release x64 empaquetado con Raster y tema Oscuro, la galería mostró los colores semánticos y permitió activar el interruptor y cambiar **Intensidad** de 35 a 40 con el teclado.

### Tokens de diseño reutilizables

`Space` y `Radius` se usan directamente en las operaciones de layout y borde y se expresan en DIPs. `Typography.Title`, `Typography.Body` y `Typography.Caption` aplican tamaño y peso mediante `.Style(...)`. Las llamadas posteriores como `.FontSize(...)` pueden ajustar cada propiedad. `Motion.Fast`, `Motion.Normal` y `Motion.Slow` se expresan en milisegundos para `.Animate(...)`.

```csharp
FluentElement.Panel("summary").VStack(Space.S).Padding(Space.M).BorderRadius(Radius.Panel)
    .Child(
        FluentElement.Design("title").Text("Expedición").Style(Typography.Title)
            .TextColor(ThemeColor.Text),
        FluentElement.Button("start").Text("Comenzar").Style(Typography.Body)
            .Animate(AnimationCurve.EaseOut, Motion.Fast));
```

`Success`, `Warning`, `Danger` y `Muted` son colores de primer plano. `Scrim` es un relleno traslúcido para superposiciones. Los colores siguen la paleta y respetan alto contraste. La galería y Cantera usan los nuevos tokens en el layout y los controles. Cantera usa `Success` en el indicador de partida preparada y `Muted` en el estado de espera y el pie.

El smoke de Release verificó el padding, la separación y los radios, una variante local de tamaño de fuente, el punto medio de una transición rápida y la resolución de los colores nuevos en Claro, Oscuro y alto contraste.

```powershell
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -p:WinAppRunDevTools=off --no-launch-profile
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release
```

## Transformaciones de pintura

`Rotate`, `Translate`, `Scale` y `Pivot` se aplican al dibujo del elemento. El pivote se expresa como una fracción de sus límites y el centro es el valor por defecto. El motor escala, gira y finalmente traslada. El recorte del padre, la posición de los hijos y el área de clic se calculan con la geometría de layout.

```csharp
FluentElement.Design("indicator").Size(40, 40).Background(ThemeColor.AccentButton)
    .Pivot(.5, .5).Scale(1.2).Rotate(45).Translate(12, 0)
    .Apply(parent);
```

La prueba raster de Release verifica el giro de 45°, la combinación de escala, giro y traslación con un pivote en la esquina, el recorte por el padre y los límites de interacción. El dibujo transformado registró 0 bytes administrados en 256 repintados en caliente, en la mejor de tres muestras.

### Valores calculados al pintar

`Rotate`, `Translate`, `Scale`, `Opacity`, `Background` y `TextColor` aceptan funciones de C#. Cambia el estado y llama a `InvalidateDrawing()` desde el hilo de interfaz. El siguiente cuadro usa los valores nuevos con el layout existente.

```csharp
FluentElement.Design("indicator").Size(40, 40)
    .Rotate(() => angle).Opacity(() => isVisible ? 1 : 0)
    .Background(() => indicatorColor).Apply(window);
```

El smoke de Release comprueba las funciones y que se omite el dibujo de los grupos totalmente transparentes. El dibujo dinámico registró 0 bytes administrados en 256 repintados en caliente, en la mejor de tres muestras. El smoke de WinUI en Debug x64 comprobó que el editor nativo recibe la opacidad y el color nuevos al repintar y conserva su selección al pasar de Raster a GPU.

### Animaciones en bucle

La galería abre un anillo de doce puntos desde **Animación**. `Rotate`, `Scale` y `Opacity` aceptan `Motion`. `Motion.Loop(0, 360, seconds: 1.2)` repite un giro cada 1,2 s. En `PingPong` los segundos corresponden a cada tramo y `Delay` espera antes de iniciar el primer ciclo.

El reloj vuelve a la pose inicial cuando el elemento reaparece tras quedar oculto o fuera de su recorte. La prueba sin ventana confirmó el muestreo con un reloj simulado y registró 0 bytes administrados en 256 repintados en caliente, en la mejor de tres muestras.

En WinUI Debug x64 con Raster se registraron cero cuadros nuevos en una ventana de observación de 300 ms al ocultar el anillo, minimizar la ventana o iniciar con los efectos de animación de Windows desactivados. Ahorro registró 15 cuadros en 510 ms. En la galería Release x64 con identidad de paquete también se verificó que el anillo se detiene y vuelve a girar al cambiar en vivo la preferencia de Windows.

### Degradados

La galería muestra un botón lineal de tres colores y muestras radial y cónica. Los centros son fracciones del elemento, el radio se mide respecto al lado más corto y los ángulos avanzan en sentido horario desde la derecha. Dos paradas consecutivas en la misma posición crean un corte de color. El atajo `Gradient("#714337", "#513346", 28)` sigue disponible.

```csharp
FluentElement.Button("save").Text("Guardar")
    .Gradient(28, ("#714337", 0), ("#8A4F50", .58), ("#513346", 1));
FluentElement.Panel("light")
    .RadialGradient((.42, .44), .64, ("#F1CD82", 0), ("#132539", 1));
FluentElement.Panel("ring")
    .ConicGradient((.5, .5), -90, ("#75E5BC", 0), ("#75E5BC", .72), ("#2D4558", .72), ("#2D4558", 1));
```

Los ángulos lineal y cónico también aceptan `Motion`. Los smoke tests de Release verificaron el muestreo raster al 100 % y 200 %, el recorte redondeado y el desplazamiento de una lista bajo rellenos opacos y traslúcidos. Un botón cuyo degradado cambió de ángulo registró 0 bytes administrados en 256 repintados en caliente. Las tres muestras se comprobaron visualmente en la galería Release x64 con identidad de paquete, en Raster y en GPU mediante ANGLE sobre Intel UHD.

### Sombras en capas

`Shadow(color, offsetX, offsetY, blur)` establece la sombra exterior principal. La sobrecarga con `inset` añade capas. Las exteriores se dibujan antes del fondo y las interiores después del relleno y la imagen, dentro del contorno redondeado.

```csharp
FluentElement.Panel("card").BorderRadius(14).Background(ThemeColor.SurfaceRaised)
    .Shadow("#68000000", offsetY: 6, blur: 7)
    .Shadow("#323B9C98", inset: false, offsetY: 1, blur: 3)
    .Shadow("#26DBFAF4", inset: true, offsetY: 2, blur: 1);
```

El renderer reutiliza imágenes de sombras estáticas en una caché de hasta 16 MiB. Si la sombra supera el presupuesto, se dibuja directamente. El smoke Release verificó las capas, los recortes y la caché. A 100 % y 200 % se registraron 0 bytes administrados en 256 repintados en caliente, en la mejor de tres muestras de cada escala. La tarjeta de la galería se comprobó en Release x64 con identidad de paquete, en Raster y GPU.

### Radios por esquina y bordes

`BorderRadius` acepta cuatro radios en DIPs, en sentido horario desde la esquina superior izquierda. `Border` admite color hexadecimal o token semántico, y los patrones `Solid`, `Dashed` y `Dotted`. `GradientBorder` añade un degradado lineal al contorno con cualquiera de estos patrones.

```csharp
FluentElement.Panel("card").BorderRadius(18, 7, 18, 7)
    .GradientBorder(2, 30, BorderLineStyle.Dashed, ("#58747F", 0), ("#5FAC99", 1));
```

Los smoke tests verificaron los contornos asimétricos, los patrones y el muestreo del degradado a 100 % y 200 %. En ambas escalas se registraron 0 bytes administrados en 256 repintados en caliente, en la mejor de tres muestras. El smoke WinUI verificó también los cuatro valores de esquina del TextBox nativo. El botón «Vista previa» y la tarjeta «Radial y cónico» se revisaron en la galería Release x64 empaquetada, con Raster y GPU.

## Límites y alineación de layout

`MinWidth`, `MaxWidth`, `MinHeight` y `MaxHeight` se expresan en DIPs y se aplican al tamaño del elemento antes de sumar sus márgenes. Si la celda ofrece menos espacio que el mínimo, el elemento se ajusta al espacio disponible. `HAlign` y `VAlign` aceptan `Start`, `Center`, `End` y `Stretch`.

```csharp
FluentElement.Panel("content").MinWidth(200).MaxWidth(640).HAlign(Align.Center)
    .Child(FluentElement.Button("continue").Size(120, 36).HAlign(Align.End));
```

Los smoke tests comprobaron que el panel de ejemplo mide 640 DIPs en una ventana de 1200 y ocupa los 352 DIPs disponibles en una ventana de 400. También cubren la alineación dentro de filas y superposiciones, el recorte bajo una altura máxima, la redistribución entre elementos flexibles y la estabilidad de las filas virtuales. En Cantera Release x64 empaquetado se verificó que el contenido se mantiene centrado con su ancho máximo de 1100 DIPs al maximizar y vuelve a ocupar el espacio disponible al restaurar la ventana.

### Puntos de quiebre por contenedor

`VisibleWhen` recibe el ancho interior del padre antes de que el motor reparta el espacio entre hermanos. `When` recibe el ancho interior del propio panel y puede elegir la disposición y separación de sus hijos. Las reglas que coinciden se aplican en orden de declaración durante el layout y conservan los nodos montados.

```csharp
FluentElement.Panel("summary").Grid("*, Auto").Padding(12)
    .When(width => width < 480, layout => layout.VStack(8))
    .Child(details, profile.VisibleWhen(width => width >= 480));
```

El área principal de Cantera muestra el estado de expedición desde 414 DIPs y el perfil desde 694 DIPs. Los smoke tests usan la misma composición que el launcher y verifican ambos umbrales, el reflujo, la identidad de los nodos y un Cantera compacto alojado dentro de una ventana más ancha. Al redimensionar Cantera Release x64 empaquetado se comprobó que el perfil se oculta primero, luego el estado y ambos reaparecen al recuperar el ancho inicial.

### Desplazamiento general

`Scroll(ScrollAxis.Vertical)` crea un viewport para contenido normal. Con alto explícito usa ese espacio. Con alto automático se ajusta al contenido hasta la altura disponible. La lista virtual anidada conserva su propio desplazamiento. Cuando llega a un extremo, la rueda y el gesto táctil pueden desplazarse al contenedor exterior. PageUp y PageDown actúan sobre el viewport que contiene el foco.

```csharp
var position = new ScrollPosition();
FluentElement.Panel("content").VStack(12).Scroll(ScrollAxis.Vertical, position)
    .Child(header, body, footer).Apply(scene);
```

Reutiliza la misma instancia de `ScrollPosition` al reconstruir el contenedor para conservar el desplazamiento. El smoke test comprobó el recorte, la barra, la rueda, la paginación, el límite tras redimensionar y la conservación de la posición al montar un árbol nuevo. En la galería Release x64 empaquetada se verificaron PageUp, PageDown, el arrastre de la barra con el ratón y la rueda dentro y fuera de la lista virtual. La ruta del gesto táctil se comprobó en el motor.

### Filas y celdas de Grid

```csharp
FluentElement.Panel("tablero")
    .Grid(columns: "240, *", rows: "Auto, *, 60", gap: 8)
    .Child(FluentElement.Panel("resumen").Cell(row: 1, column: 0, columnSpan: 2));
```

Las filas y columnas admiten tamaños fijos, `Auto` y pesos proporcionales. Las filas proporcionales se ajustan al contenido si el Grid no tiene una altura asignada. Las celdas explícitas usan índices desde cero y pueden superponerse. Los hijos sin `.Cell` ocupan los huecos libres de izquierda a derecha y generan filas `Auto` cuando hacen falta.

El smoke de Release comprobó las proporciones, el crecimiento de las pistas `Auto` con contenido que abarca varias celdas, el clic dentro de un span, las filas vacías declaradas, la medición de Grid anidado y el cambio de plantilla por ancho del contenedor.

### Capa superior de la escena

`FluentPage.ShowPopup(contenido)` muestra un menú o panel modal, junto al elemento enfocado cuando hay un ancla visible. `anchorToFocus: false` lo centra. `RenderScene.ShowPopup(contenido, ancla)` ofrece la misma capacidad a otros hosts. `DismissPopup()` cierra el panel superior y devuelve el foco al elemento anterior si sigue disponible.

Los paneles flotantes se dibujan sobre la escena y su recorte exterior es el de la ventana. El panel superior recibe Tab y Shift+Tab, y puede cerrarse con Esc en WinUI o con un clic fuera. Ese clic se consume antes de llegar al fondo. El smoke de Release verificó el orden de pintura, el recorte, el foco y su restauración con dos paneles apilados, y el bloqueo de la rueda sobre el contenido de fondo.

En la galería Release x64 empaquetada se abrió **Menú** con ratón y Enter. Tab y Shift+Tab ciclaron entre sus dos acciones, Esc devolvió el foco a **Menú** y un clic sobre **Guardar** cerró el panel sin activar ese botón.

### Casilla de verificación

`FluentElement.Checkbox(id, isChecked: false)` alterna entre desmarcada y marcada. `isChecked: null` representa el estado indeterminado. Con `isThreeState: true`, la activación recorre los tres estados. `OnCheckedChanged` entrega un `bool?` tras cada cambio. El host WinUI expone la casilla con el patrón Toggle de UI Automation y comunica sus cambios de estado.

El smoke de Release verificó el foco, el clic sobre la etiqueta, la ruta de activación usada por el teclado, las notificaciones de cambio y el dibujo con los colores de ambos temas.

En la galería Release x64 empaquetada, **Seleccionar todo** apareció como casilla en el árbol de accesibilidad. Se comprobó en pantalla el paso de indeterminada a desmarcada con un clic en la etiqueta, a marcada con Espacio y de vuelta a indeterminada con Enter.

### Botones de radio

`FluentElement.RadioGroup(id, ["Normal", "Difícil"], selectedIndex: 0, selectionChanged: OnDifficultyChanged)` mantiene una sola opción seleccionada y entrega su índice al cambiar. Tab entra por la opción seleccionada. Las flechas mueven el foco y la selección dentro del grupo y vuelven al otro extremo al llegar al final. `FluentElement.Radio(id)` crea un botón independiente.

El smoke de Release comprobó la selección por clic y teclado, la vuelta en ambos sentidos, una sola parada de Tab, el dibujo de la opción seleccionada y el aislamiento de estado entre grupos montados. WinUI expone el grupo y sus opciones con los patrones Selection y SelectionItem.

En la galería Release x64 empaquetada, **Dificultad** apareció como grupo con dos botones de radio seleccionables. Las flechas cambiaron la selección en ambos sentidos, Tab salió del grupo y Shift+Tab regresó a la opción seleccionada.

### Ayuda contextual

`FluentElement.Tooltip(texto)` muestra un aviso temático después de 500 ms sobre el elemento o al llegar a él con el teclado. El aviso usa la capa superior de la escena para salir del recorte del contenedor. Conserva el foco y deja pasar los clics y la rueda. Esc, un clic o el desplazamiento cierran el aviso. `Tooltip(null)` lo elimina y WinUI expone el texto como ayuda en los controles accesibles.

El smoke de Release verificó el plazo con un reloj controlado, la cancelación al salir, la ayuda sobre un elemento sin clic, la colocación junto al borde, la activación por foco y la entrada que sigue llegando al contenido de fondo.

En la galería Release x64 empaquetada, el aviso de **Guardar** apareció al dejar el puntero sobre el botón y al llegar con Tab. Se cerró al apartar el puntero y con Esc sin quitar el foco del botón. El árbol de accesibilidad expuso el mismo texto de ayuda.

### Lista desplegable

`FluentElement.Dropdown(id, ["Español", "English"], selectedIndex: 0, selectionChanged: OnLanguageChanged)` selecciona una opción y muestra su texto en el botón. `Text` asigna el nombre accesible. La lista se ancla al botón, se ajusta al espacio libre arriba o abajo y permite desplazarse cuando las opciones no caben.

Enter, Espacio o un clic abren la lista. Las flechas, Inicio y Fin mueven el foco. Enter, Espacio o un clic en una opción confirman el cambio. Esc o un clic fuera cierran la lista conservando la selección previa. WinUI expone el estado expandido y el valor seleccionado con UI Automation.

El smoke de Release comprobó la colocación encima y debajo del botón, el desplazamiento al enfocar una opción fuera del área visible, la selección por puntero y teclado, el regreso del foco y el cierre sin activar el fondo. En la galería Release x64 empaquetada, el árbol de accesibilidad mostró **Idioma** como cuadro combinado con valor **Español**. Flecha abajo enfocó **English**, y Enter confirmó ese valor y devolvió el foco al desplegable.

### Pestañas

`FluentElement.Tabs(id, items, selectedIndex, selectionChanged)` recibe pares `FluentTab` de etiqueta y contenido. La selección conserva montados los controles de cada panel. Solo el panel activo participa en el layout y en la navegación. Tab entra por el encabezado seleccionado y continúa al panel. Las flechas izquierda y derecha cambian de pestaña, e Inicio y Fin van a los extremos. WinUI expone el grupo, sus encabezados y el panel activo en el árbol de accesibilidad.

El smoke de Release comprobó el indicador de selección, la navegación, el aislamiento entre montajes y la conservación del estado de ambos paneles. En la galería Release x64 empaquetada, el árbol de accesibilidad mostró el panel activo bajo su pestaña. Tras abrir **Opciones** con el ratón y volver a **Vista** con Flecha izquierda, **Mostrar detalles** seguía activado. Tab llevó el foco a ese control.

### Indicadores de progreso

`FluentElement.ProgressBar(id, value)` y `FluentElement.ProgressRing(id, value)` aceptan una fracción entre 0 y 1. `.Progress(() => value)` lee la fracción al pintar. Pasar o devolver `null` indica actividad sin porcentaje. Si el valor llega de una tarea externa, el host puede solicitar un cuadro con `InvalidateDrawing()`. `Text` asigna el nombre accesible, y UI Automation expone el rango como solo lectura cuando hay un valor determinado.

El smoke de Release verificó los píxeles de la barra y el anillo, una lectura por cuadro visible, la transición a modo indeterminado y el regreso a un valor determinado. También comprobó que la animación se detiene con movimiento reducido y que el indicador fuera del área visible no mantiene el motor activo.

En la galería Release x64 empaquetada, mover **Intensidad** cambió el valor accesible de los dos indicadores de `0.35` a `0.75`. Al activar **Cargando**, el anillo giró y dejó de exponer un porcentaje. Al desactivarlo recuperó `0.75`.

### Insignias

`.Badge("3")` dibuja una insignia temática en la esquina superior derecha de un elemento. Se superpone al contenido, sigue las transformaciones y la opacidad del elemento, y respeta el recorte de sus contenedores. `Badge(null)` la quita. En los controles accesibles, WinUI publica el texto como estado del mismo control.

El smoke de Release comprobó que la insignia se pinta por encima de un hijo opaco y sigue una traslación, una opacidad de grupo y el recorte. El tamaño, la posición de los vecinos, el área de clic y el recorrido del foco se conservaron.

En la galería Release x64 empaquetada, el contador **3** quedó visible en la esquina de **Notificación**, separado de la barra de desplazamiento. El árbol de accesibilidad mantuvo la entrada del botón.

### Estado deshabilitado

`Enabled(false)` y `Enabled(() => condición)` mantienen el elemento en el layout y deshabilitan la entrada de su subárbol. Un control deshabilitado no recibe hover, activación ni foco. WinUI conserva su entrada en el árbol de accesibilidad e informa su estado. El renderer usa `ThemeColor.TextDisabled` para el texto.

El host reevalúa la condición al procesar entrada o preparar un cuadro. Tras un cambio externo, `InvalidateDrawing()` solicita esa actualización. Un host directo puede llamar a `RenderScene.RefreshEnabled()` para actualizar el estado sin recomponer ni recalcular el layout.

El smoke de Release comprobó la herencia, el estilo atenuado, la cancelación de una captura, el recorrido del foco, la reactivación y el cierre del desplegable al deshabilitar su botón.

En la galería Release x64 empaquetada, desmarcar **Permitir guardar** atenuó **Guardar** y UI Automation lo mostró deshabilitado. El clic dejó de abrir el diálogo y Tab pasó de **Menú** a **Vista previa**. Volver a marcar la casilla restauró la activación del botón.

### Navegación por teclado

`.TabIndex(2)` ordena una parada por índice y luego por orden de layout. Un índice negativo la retira del recorrido secuencial. `.OnKey(FluentKey.Enter, acción)` permite manejar una tecla en el elemento enfocado. Las flechas desplazan el foco entre controles visibles y el indicador usa el color de foco del tema si el control carece de uno propio.

La bitácora de Cantera expone la tarjeta centrada como una sola parada de Tab. Izquierda y derecha cambian de tarjeta, e Inicio y Fin van a los extremos. Tras cerrar un diálogo, Cantera intenta restaurar el foco al control que lo abrió.

El smoke de Release verificó el orden de Tab y Shift+Tab, los índices dinámicos, la navegación por posición, las exclusiones por recorte o por estado deshabilitado, el manejo de teclas repetidas y el foco en la bitácora al cruzar sus extremos.

En Cantera Release x64 empaquetado, se recorrieron las acciones de la barra lateral, **Preparar partida**, **Ver perfil** y la bitácora solo con el teclado. Enter confirmó la expedición y Espacio abrió Bitácora y Ver perfil. En Ajustes, Flecha abajo cambió al tema Claro sin perder la partida preparada. Tab y Shift+Tab recorrieron el foco, las flechas centraron la tarjeta seleccionada e Inicio y Fin alcanzaron los extremos. Esc cerró los diálogos y devolvió el foco a sus controles de apertura. El contorno de foco se comprobó en Oscuro y Claro.

La barra de título de la galería quedó fuera del orden de Tab. En un arranque en frío, Tab enfocó **Abrir launcher**, Enter abrió Cantera y otro Enter activó **Jugar**, todo sin usar el puntero.

### Gestos de puntero

`.OnDrag(mover, onEnd, onCancel, axis, threshold)` reconoce un arrastre al alcanzar el umbral en DIPs. Entrega el desplazamiento respecto al inicio en coordenadas de escena y la velocidad reciente en DIPs por segundo. `.OnSwipe(SwipeDirection.Left, acción, minimumDistance)` ejecuta la acción al soltar si la dirección dominante y la distancia coinciden. Un gesto reconocido consume el clic del puntero. Perder la captura o dejar de tener un destino visible y habilitado cancela el arrastre.

La bitácora de Cantera usa el arrastre horizontal compartido para mover las tarjetas. La selección cambia al soltar si el desplazamiento alcanza una distancia que depende del ancho de la tarjeta.

El smoke de Release comprobó los umbrales, los ejes, la velocidad final y su caducidad, la captura fuera del elemento, la cancelación al perder captura o deshabilitar el destino y la supresión del clic. También comprobó que un clic posterior vuelve a funcionar.

En Cantera Release x64 empaquetado, arrastrar con el ratón a la izquierda centró **Refugio al anochecer** y arrastrar a la derecha volvió a **Señales del abismo**. Un arrastre corto dejó la tarjeta centrada. Ninguno abrió un diálogo y el clic siguiente abrió el hallazgo. También se comprobó que Enter abre la tarjeta recién seleccionada tras arrastrar.

### Cursores

`.Cursor(CursorKind.Hand)` asigna un cursor a un elemento dibujado. Las opciones incluyen flecha, mano, cursor de texto, cruz y cursores de redimensionado. `.Cursor(null)` retira la asignación. Una zona que solo define un cursor deja pasar los clics. Si el elemento pulsado tiene cursor, lo conserva hasta soltar o cancelar.

El smoke de Release verificó la forma interactiva personalizada, el orden de superposición, los cambios con el puntero quieto al deshabilitar o recortar elementos y la restauración al salir o soltar. La galería usa `CursorKind.ResizeEW` en el rombo arrastrable.

En la galería Release x64 empaquetada, Windows devolvió el cursor de redimensionado horizontal sobre el rombo y la flecha al salir de su forma. El host aplica `ProtectedCursor` mediante la cola de WinUI después de procesar el evento de puntero.

### Accesibilidad de Cantera y la galería

`.AutomationName("Ajustes")` asigna un nombre accesible independiente del texto visible. Se puede usar en botones con icono y campos nativos. El contenido ilustrado sin texto se expone como imagen y queda fuera del recorrido de Tab. Un cliente externo de UI Automation comprobó que **Un arco de cobre entre islas flotantes** se publica como imagen y carece de las acciones de foco e invocación.

En Release x64 empaquetado, el cliente externo recibió eventos de foco para **Abrir launcher**, **Seleccionar todo**, **Activar** e **Intensidad**. La consulta global de foco identificó esos mismos controles. Tab desde **Abrir launcher** emitió el evento de foco de **Animación** y la consulta global confirmó el destino. La casilla y el interruptor publicaron sus cambios mediante Toggle, y el slider emitió el cambio de 35 a 40 mediante RangeValue.

El historial de voz de Narrador confirmó **Restaurar** como botón, **Activar** como botón encendido, **Seleccionar todo** como casilla indeterminada y después desmarcada con Espacio, e **Intensidad** como deslizador al 35 % que anunció 40 % al pulsar Flecha derecha. Narrador se desactivó al terminar.

En Cantera Release x64 empaquetado, reducir la altura recortaba **Ajustes** y las tarjetas. Con el área desplazable, Av Pág mostró ambas zonas. Tab y Enter abrieron **Ajustes**. Tras cerrarlo, Tab llegó a la tarjeta centrada, Flecha derecha seleccionó **Refugio al anochecer** y Enter abrió el hallazgo. El árbol de accesibilidad mostró el área **Contenido de Cantera**.

El smoke de Release comprobó Cantera en un área de contenido de 960 × 485 DIPs, con desplazamiento y acceso a Ajustes y la tarjeta mediante teclado. También verificó la restitución del desplazamiento al recuperar la altura y la conservación del foco de la tarjeta. La prueba raster general pasó al 200 %.

En Cantera Release x64 empaquetado con Raster se cambió Windows del 125 % al 175 % y de vuelta al 125 % con la misma ventana abierta. Se conservaron **Partida preparada** y **Refugio al anochecer**. Al 175 %, Av Pág mostró la parte inferior de la escena. Con Tab y Enter se abrieron **Ajustes** y el hallazgo de **Refugio al anochecer**. Al restaurar el 125 %, la escena volvió a caber sin desplazamiento. En esta pantalla de 1920 × 1080, el selector estándar ofreció hasta el 175 %. Windows detectó un monitor activo.

La paleta de alto contraste lee los colores del tema de contraste de Windows y los aplica a los tokens de la escena. El editor nativo recupera sus pinceles de WinUI. El smoke verificó los colores de una paleta de prueba en raster, el retorno a Claro y la conservación del foco. En Release x64 empaquetado se aplicó **Night sky** con la galería abierta. Cantera se abrió con fondo negro, bordes y texto blancos y el botón **Preparar partida** en color de selección. Al restaurar el ajuste original de Windows, Cantera recuperó su paleta con la ventana abierta.

Con los efectos de animación de Windows desactivados, el probe de movimiento en Debug x64 empaquetado con Raster registró cero cuadros nuevos durante 300 ms. Se restauró el ajuste original al terminar.

## Actualizaciones locales de texto

En una página o ventana montada, usa un ID único entre los elementos dispuestos. Conserva en el modelo el valor que debe sobrevivir a Hot Reload y al reciclaje de filas. Llama desde el hilo de UI.

```csharp
// Durante la composición
FluentElement.Design("contador").Size(120, 36).Text("0").Apply(this);

// Después del montaje, por ejemplo desde un temporizador de UI
UpdateText("contador", "42");
```

La llamada admite etiquetas y botones simples. Conserva los nodos y manejadores. Si se repite el texto, no solicita trabajo. Si hay dos ID iguales en el layout actual, lanza una excepción antes de mutarlos. En Core, `RenderScene.UpdateText` recibe el medidor usado en Arrange. Cuando `Changed` es verdadero y `Damage` es nulo, el consumidor debe repetir Arrange. El host lo gestiona automáticamente.

El layout local usa la caja de tamaño fijo sin margen más cercana que pueda aislar el cambio. Reutiliza el algoritmo de layout y conserva los índices externos. Ante dependencias de tamaño, interacción o reglas dinámicas que no pueda aislar, vuelve al layout completo. Los cambios estructurales siguen usando ReplaceComposition. Los hermanos que conservan orden e ID se emparejan sin crear un diccionario.

El host agrupa daños hasta el cuadro siguiente. En Raster, para escenas estáticas compatibles, el primer cambio prepara una superficie persistente. Los siguientes repintan el área dañada y copian el cuadro al destino. La superficie adicional usa cuatro bytes por píxel y admite hasta 4096 × 2160 píxeles en total. Una invalidación general prevalece sobre el daño local. GPU, materiales con blur, editores nativos, animaciones, scroll y otros casos sin límites seguros usan dibujo completo. La mejora de texto y el layout local son independientes de esta ruta Raster.

### Prueba reproducible del cambio de un indicador

`dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark`

Tres procesos Release, Raster sin ventana a 1048 × 848, 2 000 etiquetas en 40 filas. Se alternaron dos cadenas en una celda fija. Cada ruta calentó 8 cuadros y midió 60, primero la completa y después la incremental. El temporizador completo empieza con el texto instalado e incluye Arrange, limpieza y dibujo. El incremental incluye UpdateText, layout local, pintura y copia al destino. Se verificó la igualdad de los píxeles finales. Son resultados de FluentWinUI sin presentación WinUI ni comparación XAML.

| Ruta | Media por cuadro en cada proceso, ms | Mediana de las medias, ms | Cajas pintadas |
| --- | --- | ---: | ---: |
| Completa | 6,968 · 7,614 · 6,355 | 6,968 | 2 041 |
| Incremental | 1,781 · 2,301 · 1,786 | 1,786 | 13 |

Ambas rutas registraron 0 bytes administrados en el hilo de prueba durante los 60 cuadros medidos en cada pasada. La ruta incremental redistribuyó una caja. En otra escena con texto que cambia de altura se redistribuyeron 3 de 7 cajas y se pintaron 4. Los píxeles coincidieron con la referencia completa al 100 %, 125 % y 150 %.

En la prueba de ajuste de texto, las asignaciones administradas de 256 cuadros con anchos nuevos pasaron de 325 712 a 31 912 bytes. Redibujo estable y anchos repetidos registraron 0 bytes. La caché reutiliza las líneas mientras se mantengan las mismas decisiones de ajuste, incluidos los puntos suspensivos. Las cifras administradas excluyen memoria nativa.

## Mediciones registradas

| WinUI x64 en Intel UHD | RAM privada | Caché GPU de Skia |
| --- | ---: | ---: |
| Debug Auto/GPU | 74.8 MiB | 9.09 MiB |
| Debug Raster | 48.7 MiB | 0 MiB |
| Release Auto/GPU, 3 arranques | 71.1 MiB (69.9–71.9) | 9.09 MiB |
| Release Raster, 3 arranques | 44.6 MiB (44.5–61.8) | 0 MiB |

Ambos modos dibujaron cero cuadros en 500 ms de reposo. El renderer raster registró cero bytes administrados por cuadro caliente para gradiente y borde, blur y acrylic a 480 × 300. Release emitió el aviso de trimming `IL2104` en la proyección WinUI de SkiaSharp.

## Línea base · cinco arranques por modo

Release x64 autocontenido, laboratorio publicado en `e97b6e2`, Intel UHD Graphics `0x9BC4`, ANGLE/D3D11 31.0.101.2115. Windows SDK BuildTools 10.0.28000.3231, Windows App SDK 2.7.2, WinApp 0.8.0 y SkiaSharp 4.158.1.

| Escena | Mediana de RAM privada | Rango |
| --- | ---: | ---: |
| Ventana WinUI vacía | 32.1 MiB | 30.6–32.9 MiB |
| Laboratorio Raster | 44.4 MiB | 42.3–46.5 MiB |
| Laboratorio GPU | 71.0 MiB | 70.2–71.2 MiB |

Procesos nuevos y alternados con `--report-render`, en una copia aislada. Para la ventana vacía se conservó la misma ventana y se omitió la creación de `HomePage` y su superficie. La variante Win32 quedó fuera de esta medición.

### Scroll de una lista de 100 000 filas

Se midieron dos procesos nuevos por backend antes y después del cambio, con Release x64. Cada pasada dibujó 720 cuadros tras el calentamiento y avanzó una fila de 38 DIPs por paso. Se eliminó la lista vacía de los constructores de nodos sin hijos, se construyeron los renglones de texto directamente en su arreglo final y se reutilizaron las entradas expulsadas de las cachés LRU.

| Backend y versión | Bytes administrados en el hilo de UI | CPU del proceso, ms | Pico de RAM privada, MiB | Pico de caché GPU de Skia, MiB |
| --- | ---: | ---: | ---: | ---: |
| Raster, base | 3 521 952–3 526 704 | 1718,8–2109,4 | 40,85–40,90 | 0 |
| Raster, optimizado | 3 385 552–3 522 608 | 2187,5–2953,1 | 41,48–41,95 | 0 |
| GPU, base | 2 263 024–2 268 080 | 1359,4–1500,0 | 108,57–112,37 | 5,46 |
| GPU, optimizado | 2 125 536–2 125 616 | 1453,1–1484,4 | 110,61–111,09 | 5,46 |

Los bytes administrados bajaron un 6,2 % en GPU, calculado sobre la media de las dos pasadas. En Raster la diferencia varió entre pasadas y los dos picos de RAM privada optimizados quedaron por encima de la base. Las muestras de ocupación de GPU de Windows fueron parciales y quedaron fuera de la comparación. El smoke de Release pasó, con 0 bytes administrados en 256 cuadros de la lista sin desplazamiento tras el calentamiento.

Para repetir la prueba, abrir una sesión de PowerShell y ejecutar:

```powershell
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
$env:FluentWinUITestHost = 'true'
dotnet build FluentWinUI/FluentWinUI.csproj -c Release
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release --no-build --no-launch-profile -- --test-scroll --raster
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release --no-build --no-launch-profile -- --test-scroll --gpu
```

El informe se guarda en `FluentWinUI-scroll-<PID>.txt` en la carpeta temporal. `FLUENT_SCROLL_REPORT` permite indicar una ruta de salida concreta.

### Flujo con salto de línea y proporción

`Flow(gap)` coloca los hijos en orden de inserción y comienza otra fila cuando el siguiente ancho preferido, incluidos sus márgenes, no cabe. `FlowGrow(peso)` reparte el espacio libre de cada fila entre hijos de ancho automático y redistribuye el sobrante cuando alcanzan `MaxWidth`. El mismo espaciado separa elementos y filas. `When(...)` también puede seleccionar `Flow`.

El Smoke de Release verificó reflujo, foco y orden de tabulación, márgenes, límites de tamaño y extensión de scroll. Tras calentar una escena de 96 hijos, midió **0 bytes administrados** en 256 layouts con ancho fijo y **0 bytes** en 256 layouts con anchos distintos.

## Fase 6 · Aceptación de Cantera

El Smoke de Release ejecutó el layout de Cantera (`LauncherLayout`) con controles de prueba. Al pasar de 850 a 849 DIPs de ancho de escena con foco en **Ver perfil**, la acción salió del recorrido de Tab y dejó de poder activarse. Tab volvió a **Jugar**, pasó por **Bitácora** y llegó a **Perfil** en la barra lateral, que ejecutó su acción. Al volver a 850 DIPs, el botón lateral conservó el foco y **Ver perfil** volvió al recorrido después de **Ajustes** y **Preparar partida**.

Para reproducir el caso junto al resto del Smoke, ejecutar `dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release`.

En Cantera Release x64 empaquetado, **Jugar** abrió el diálogo de preparación de **Umbral de cobre**. Esc cerró el diálogo, el indicador siguió en **Listo para explorar** y el contorno de foco volvió a **Jugar**. Enter desde ese foco reabrió el diálogo. Al pulsar **Preparar**, el diálogo se cerró y el indicador cambió a **Partida preparada**.

Con Raster, la misma ventana pasó del Samsung 4K al 200 % al panel integrado al 125 % y regresó al Samsung. `GetDpiForWindow` devolvió 192, 120 y 192 DPI, respectivamente. Con la ventana dentro del área visible de cada monitor, se vio la composición completa y se conservaron **Partida preparada**, la tarjeta seleccionada **Señales del abismo** y el foco en **Jugar**.

## Pendientes

- D2 · Validación de arrastre y swipe en WinUI bloqueada por falta de pantalla táctil. Windows devolvió `GetSystemMetrics(94) = 0x0` y `GetSystemMetrics(95) = 0`, y `pnputil /enum-devices /connected /class HIDClass /deviceids` no identificó una pantalla táctil conectada.

## Retomar el roadmap

Este es el estado de la fase 5 de `docs/plan/PLAN.md` al preparar el traspaso a la fase 6. Los temas Claro, Oscuro y Sistema entraron en `main` mediante el PR #2. La rama de trabajo posterior es `origin/codex/paint-transforms`.

| Bloque | Avance verificado |
| --- | --- |
| A1–A6 | Transformaciones de pintura, valores dinámicos, animaciones en bucle, degradados, sombras en capas, radios por esquina y bordes. |
| A7 | `b3ee839` añade ajuste al ancho y puntos suspensivos opcionales. Pasaron el Smoke de Release en layout y raster y la compilación WinUI Release x64, con la advertencia IL2104 de SkiaSharp. |
| B1–B5 | Límites y alineación, Grid de filas y columnas con spans, desplazamiento general y reflujo por contenedor. `29e8471` añade el flujo con salto de línea y proporción, verificado en el Smoke de Release y con la compilación WinUI Release x64. |
| C1–C3 | Capa superior, casillas, radios, tooltips, desplegables, pestañas, progreso, insignias y estado deshabilitado. |
| D1–D3 | Navegación por teclado, arrastre y swipe, y cursores. Se verificaron teclado y ratón en la app empaquetada. La prueba táctil de D2 sigue pendiente. |
| D4 | `753b88e` guarda lo verificado de UI Automation, Narrador, alto contraste, movimiento reducido y Cantera en ventanas compactas. Se verificó después el traslado de Cantera entre monitores al 125 % y 200 %. |
| E1–E2 | `52ee558` migró los colores por defecto. `7ad15f1` añadió tokens de espaciado, radios, tipografía, duración y color. Pasaron el Smoke de Release y la compilación Release x64. |
| E3 | `093e22f` añade variantes reutilizables. El Smoke de Release verificó la prioridad de tema, variante, propiedades locales y estado en paletas clara, oscura y de alto contraste. La compilación Release x64 pasó con la advertencia de recorte IL2104 de SkiaSharp. |
| F | `a4e0595` añade .NET Hot Reload. La galería WinUI abierta aplicó texto, color de hover y espaciado. Conservó el foco, el interruptor activado y el desplazamiento de la lista. El Smoke de Release comprobó la reconciliación de escena. |
| Rendimiento de scroll | `5289c02` redujo un 6,2 % las asignaciones administradas durante scroll en GPU. La tabla anterior contiene los resultados de CPU, RAM privada y caché de GPU para ambos backends. |

### Próximo chat en modo Goal

**Fase 6 · Escenas de aceptación.** El Smoke cubre el recorrido de teclado al cruzar el umbral del perfil de Cantera. En Cantera Release x64 empaquetado quedaron verificados la cancelación y el segundo intento de preparación de **Umbral de cobre**, así como el traslado de la misma ventana entre monitores al 125 % y 200 %. Quedan las escenas de música y productividad.

D2 se retoma cuando haya una pantalla táctil. En la ventana WinUI quedan por probar los umbrales del arrastre y del swipe, la cancelación y la supresión del clic al soltar después de un arrastre.

Mensaje para pegar en el próximo chat

> Continúa FluentWinUI en modo Goal en `codex/paint-transforms`. Lee «Próximo chat en modo Goal» en `docs/plan/ESTADO.md` y la fase 6 de `docs/plan/PLAN.md`. Retoma la fase 6 con un solo caso de la escena de música. Documenta las comprobaciones realizadas y crea un commit al completar la tarea. Deja D2 pendiente de una pantalla táctil.

### Ajuste y truncamiento de texto

`WrapText()` ajusta la etiqueta a su ancho disponible. Conserva los saltos explícitos y divide las palabras largas entre grafemas. `TextEllipsis()` muestra `…` si una línea desborda el ancho o quedan líneas fuera de la altura disponible. Las opciones son independientes y se activan por elemento.

El Smoke de Release midió **0 bytes administrados** en 256 repintados con la caché caliente y **0 bytes** en 256 cuadros que alternaron entre dos anchos ya medidos. Medir y dibujar 256 anchos distintos asignó **325 712 bytes administrados**. Al recorrer más anchos, la caché se mantuvo en su límite de 512 entradas.

### Edición en vivo en la galería

Para reproducir la prueba, usar una sesión de PowerShell con arranque directo en Debug x64. El lanzador WinApp abrió la galería durante la prueba, pero `dotnet watch` avisó que los cambios no se aplicarían a ese proceso.

```powershell
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
dotnet watch --project FluentWinUI/FluentWinUI.csproj -- run --no-launch-profile
```

Con la galería abierta, en `HomePage.AddButtonSamples` se cambió `Guardar` por `Guardar cambios`, se añadió el color de hover `#E8A640` y se cambió el espaciado de la fila de 10 a 26 DIPs. La misma ventana mostró los tres cambios. El interruptor «Activar» siguió activado y con foco, y la lista virtualizada siguió mostrando el elemento 000004 como primera fila completa.

`dotnet watch` aplicó también la incorporación de un parámetro opcional a `AddButtonSamples`. Agregar `IDisposable` a `HomePage` con una implementación explícita exigió reiniciar y produjo ENC0014 y ENC0081. Se revirtieron las ediciones de prueba.

Al aplicar metadatos, el host ejecuta la composición registrada en el hilo de UI. Los nodos compatibles se emparejan por ID entre hermanos. El host conserva la instancia de la página o ventana y traslada el estado compatible de los controles, el foco y el desplazamiento. Las ventanas registran su composición con `SetComposition`. La recomposición cierra los menús emergentes y cancela los gestos activos.

## Compilar y probar

```powershell
dotnet build FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -v q --nologo
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark
```
