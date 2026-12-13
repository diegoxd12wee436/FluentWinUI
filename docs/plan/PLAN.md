# Plan de FluentWinUI

**Estado al 13 de diciembre de 2026.** La base de integración incluye Cantera, layout adaptable con columnas explícitas, edición de texto nativa y temas en vivo. [ESTADO.md](ESTADO.md) registra las comprobaciones y la fase en curso.

## Metas

- **Escritura fluida en C#.** Crear cada página o ventana en un único archivo `.cs`, con composición, estilos, estados y eventos en la misma Fluent API. Los conceptos de diseño, como alineación, relleno, cuadrícula y estados interactivos, deben resultar familiares a quien viene de la web. La API debe ser fácil de usar con poco contexto, tanto para una persona como para una IA.
- **Edición en vivo.** Ver en la ventana abierta las ediciones compatibles de la composición y sus estilos durante el desarrollo. Conservar la ruta y el estado de la pantalla al aplicar el cambio.
- **Calidad visual.** Dibujar texto y geometría con nitidez a la escala real del monitor. Componer imágenes, recortes, degradados, sombras y movimiento con control sobre su costo.
- **Memoria y respuesta.** Medir RAM privada, memoria gráfica, tiempo por cuadro y costo de arranque. Mantener el consumo estable tras navegar, redimensionar y abrir y cerrar pantallas repetidamente.
- **Windows como primera plataforma.** Integrar FluentWinUI con WinUI 3 y Windows App SDK. Mantener la API y el árbol portables para poder conservar las pantallas si aparece otro host viable.

### 1. Launcher de juegos

![Referencia de launcher oscuro con portada, navegación lateral, perfil y tarjetas de novedades](referencias/launcher.jpg)

Capacidades a demostrar en una escena original: portada con recorte redondeado y degradado de legibilidad, navegación lateral, perfil superpuesto, tarjetas con imágenes y foco visible. Sirve para medir el costo de imágenes, capas y efectos al cambiar de sección.

### 2. Panel de música

![Referencia de panel musical con biblioteca, carátulas, actividad y reproductor inferior](referencias/musica.jpg)

Capacidades a demostrar: columnas adaptables, galería de carátulas, filas de canciones, actividad lateral y reproductor fijo. La galería y la lista deben desplazarse de manera independiente y permiten comparar el costo de la caché de imágenes y la virtualización.

### 3. Panel de productividad

![Referencia de panel de productividad con calendario, tareas, tarjetas y gráficos](referencias/productividad.jpg)

Capacidades a demostrar: cuadrícula adaptable, tarjetas con jerarquía tipográfica, calendario, listas, indicadores de progreso y cambio de tema. Sirve para probar teclado, escalado, densidad de información y actualización localizada de una tarjeta.

Las capturas documentan la complejidad y la composición objetivo. Las demos usarán identidad, contenido y recursos propios de FluentWinUI.

## Qué significa nativo

El primer host es una aplicación de escritorio WinUI 3. Usa la ventana de Windows y sus servicios de DPI, entrada, foco, métodos de entrada de texto (IME) y UI Automation. El adaptador WinUI crea en C# la superficie Skia y la monta como contenido de una página o ventana. El arranque de la plantilla existente queda encapsulado en el host. Los nodos dibujados necesitan un puente semántico propio para que Narrador y las herramientas de automatización puedan interactuar con ellos. [Ventanas en WinUI y Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/develop/ui-input/windowing-overview) · [Automation peers personalizados](https://learn.microsoft.com/en-us/windows/apps/design/accessibility/custom-automation-peers)

Si WinUI ofrece en el futuro un destino compatible fuera de Windows, primero se evalúa si puede compartir el adaptador actual. Las diferencias de superficie, entrada, texto y accesibilidad quedan en el host. Un adaptador Win32 también puede servir como comparación en Windows. La primera prueba de portabilidad será ejecutar la misma composición en WinUI y en un ejecutor raster sin ventana.

## Arquitectura y dependencias

La solución conserva la aplicación WinUI y dos bibliotecas .NET 10. Core contiene el modelo y la interacción. Skia depende de Core para pintar la escena. El adaptador WinUI vive en la aplicación durante el prototipo.

Mantener cada clase por debajo de 1000 líneas en total. Usar archivos `partial` cuando layout, entrada, animación u otra responsabilidad necesiten una sección propia. Mantener juntas las implementaciones pequeñas.

| Pieza | Responsabilidad | Dependencias permitidas |
| --- | --- | --- |
| `FluentWinUI.Core` | API fluida, tokens, árbol retenido, layout, foco lógico, entrada normalizada, animación y semántica | .NET. Tipos propios para geometría, color, grosor y cursor. |
| `FluentWinUI.Skia` | Dibujo, medición y composición de texto, imágenes, cachés y recursos gráficos | Core, SkiaSharp y paquetes gráficos necesarios. |
| Adaptador WinUI | Superficie, ventana, DPI, ciclo de vida, reloj, puntero, teclado, IME y UI Automation | Core, renderer Skia, WinUI y Windows App SDK. Se prueba primero en la aplicación existente y se extrae cuando pueda ser consumido como biblioteca. |
| Aplicación `FluentWinUI` | Ventana actual y punto de entrada para las primeras pruebas manuales | Adaptador WinUI. |
| `samples/FluentWinUI.Lab` | Carpeta proyectada para escenas repetibles, edición en vivo y comparación CPU/GPU | API pública y host correspondiente. |
| `tests/` | Pruebas del árbol y del layout sin ventana, raster y semántica | Core y Skia según la prueba. |

El host entrega tamaño lógico, escala y eventos normalizados. Core solicita un cuadro y usa un contrato pequeño de medición de texto para que layout y dibujo compartan línea base y avances. Core produce el estado de escena que consume el renderer. El renderer recibe la superficie del host durante el cuadro, y separa recursos por contexto GPU. Un cambio de host debe requerir adaptar estos puntos y conservar los componentes de aplicación.

### API que se pretende validar

La composición comienza con fila, columna, cuadrícula, superposición, texto, imagen, botón y desplazamiento. Los nombres públicos se ensayan en C# con IntelliSense. El vocabulario común cubre tamaño, alineación, margen, relleno, separación, recorte y apariencia. Los tokens controlan color, espaciado, radios, tipografía y duración. Una regla sencilla y documentada resuelve estilos: tema → variante del componente → propiedades locales → estado interactivo. La visibilidad del foco y el modo de alto contraste forman parte de las pruebas de estilos.

Una tarjeta de novedades debe poder expresar imagen, título, acción y variante de estilo en una sola composición. El launcher y los paneles deben reutilizar componentes y tokens sin repetir sus estilos en cada llamada. Antes de fijar la API, se escribe la misma tarjeta con WinUI C# directo y con FluentWinUI, con los mismos comportamientos. Se registran líneas, tokens con modelo y tokenizador identificados, nombres que hay que aprender y si la escena compila y responde al primer intento con el mismo contexto disponible.

### Páginas y ventanas en un archivo C#

Para alguien que viene de WinForms, una `Window` es lo más cercano a un formulario que se abre como ventana independiente. Una `Page` es el contenido al que navegas dentro de una ventana. El flujo principal usa una `MainWindow` con un `Frame` para vistas como Inicio, Biblioteca y Ajustes. Cuando una vista necesita ventana propia, el mismo adaptador puede montarla en una segunda `Window`. WinUI admite asignar contenido en código. [Navegación entre páginas](https://learn.microsoft.com/en-us/windows/apps/develop/ui/navigation/navigate-between-two-pages) · [Ventanas secundarias creadas desde C#](https://learn.microsoft.com/en-us/windows/apps/develop/ui-input/multiple-windows)

El flujo para quien usa la librería es agregar la referencia, conectar el host una vez y crear `HomePage.cs` como destino de navegación. Para una ventana independiente puede crear, por ejemplo, `InspectorWindow.cs`. Cada pantalla se define en un único archivo C# con una sola clase de pantalla escrita por el autor. El adaptador proporciona el montaje de la superficie, la conexión con WinUI y el ciclo de vida. La primera prueba debe cubrir una página alojada en el `Frame` nativo y una ventana secundaria, compuestas con la misma API. El estado de la pantalla vive fuera del método que construye el árbol para que se pueda volver a llamar al método durante el desarrollo.

El primer prototipo monta una instancia de `HomePage` como contenido del `Frame`. La activación por tipo mediante `Frame.Navigate` falló al arrancar la página solo C# en este prototipo. La navegación con historial requiere validar el mecanismo de creación de páginas del adaptador.

```csharp
// HomePage.cs
FluentElement.Design("save").AsButton()
    .Text("Guardar")
    .OnClick(Save)
    .Apply(this);
```

- **Identidad y montaje.** El argumento de `FluentElement.Design("panel-tarjeta")` es el ID estable y debe ser único entre hermanos. `.Text("Tarjeta")` define la etiqueta visible. El tipo se configura por separado, por ejemplo con `.AsButton()`. `FluentElement.Button(id)` y `FluentElement.Panel(id)` son atajos y se montan con `.Apply(this)` o `.Apply(padre)`.
- **Layout.** `.VStack()`, `.HStack()`, `.Grid(minColumnWidth: ..., gap: ...)` y `.Overlay()` distribuyen hijos. `Size`, `Width`, `Height`, `Padding` y `Gap` ajustan la medida. La cuadrícula recalcula columnas al cambiar de ancho y los elementos con tamaño fijo recortan el dibujo y la interacción de sus descendientes.
- **Estilos.** Usar métodos encadenados y tipos C# para tokens, variantes reutilizables y ajustes locales. El motor resuelve los estados de hover, presión, foco visible y deshabilitado sobre la apariencia base. Un cambio de color invalida pintura. Un cambio de tamaño también puede invalidar layout.
- **Animación.** Una sola llamada `.Animate(curve, durationMs)` elige `AnimationCurve.Linear`, `Ease`, `EaseIn`, `EaseOut`, `EaseInOut`, `Spring` o `AnimationCurve.CubicBezier(x1, y1, x2, y2)`. Las transiciones de hover y presión continúan desde el valor en curso cuando cambia el estado. Se puede animar color y escala de hover con `.Hover(bg: ..., scale: ...)`. Skia escala el dibujo del elemento y conserva su área de interacción y layout. El host se suscribe a cuadros mientras se ejecuta una transición.
- **Glow y efectos.** Conservar de FluentWinForms la idea de activar el glow al declararlo. `.Glow(...)` programa un efecto en el renderer Skia de la escena y calcula su extensión visual para pintarlo correctamente. El árbol controla su orden y recorte. Se mantiene la ventana hija layered de FluentWinForms como antecedente del diseño.

### Edición en vivo y alcance funcional

La experiencia de referencia es ver el cambio en la ventana abierta como al editar una vista con XAML Hot Reload. El mecanismo previsto es .NET Hot Reload en el perfil Debug real de WinUI. Cuando .NET aplica una edición compatible, se puede usar `MetadataUpdateHandlerAttribute` para avisar al host. El host vuelve a ejecutar la composición activa en el hilo de UI, reconcilia los nodos por tipo e identidad y pide un cuadro. Debe mantener ruta y estado de aplicación, así como foco y desplazamiento cuando sus nodos sobrevivan. Algunas ediciones en C# requieren reinicio. La prueba debe documentar cuáles funcionan en el perfil elegido. [Cambios admitidos por .NET Hot Reload](https://learn.microsoft.com/en-us/visualstudio/debugger/supported-code-changes-csharp?view=visualstudio) · [Notificación de actualizaciones de metadatos](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.metadata.metadataupdatehandlerattribute?view=net-10.0)

La primera prueba edita el título de Guardar, su color al pasar el puntero y el espaciado de su contenedor, todo en `HomePage.cs` con la ventana abierta. La vista debe reflejar los tres cambios, mantener el estado y ejecutar Guardar una vez por activación. Se documenta la diferencia entre ver los cambios en la app en ejecución y contar con una vista previa dentro del IDE. La primera meta es la app en ejecución.

La equivalencia funcional se verifica en las escenas objetivo, con layout, navegación, eventos, estados, teclado, accesibilidad y edición en vivo. La cobertura de controles y herramientas de WinUI se valida por capacidad. La librería ofrece un camino en C# para cada comportamiento que se comprometa a soportar.

### Tipografía

La API sigue la distinción de Figma entre familia, tamaño, peso, estilo, altura de línea, espaciado y alineación. `.Font("Segoe UI", 18)` elige una familia instalada. `.FontSize(...)`, `.FontWeight(...)`, `.Bold()` e `.Italic()` ajustan el estilo. Los tamaños y espacios se expresan en unidades lógicas. `.LineHeight(...)` aplica a saltos de línea explícitos y `.LetterSpacing(...)` ajusta la separación entre caracteres percibidos. La medición y el dibujo comparten el mismo layout de texto en Skia. [Propiedades de texto en Figma](https://help.figma.com/hc/en-us/articles/360039956634-Explore-text-properties)

Para usar una familia sin instalarla, incluye el archivo en la salida y en la publicación de la app con su ruta relativa, por ejemplo `Assets/Fonts/Marca-Regular.ttf`. Luego usa `.FontFile("Assets/Fonts/Marca-Regular.ttf", 18)`. Si el archivo falta o Skia no puede leerlo, el renderer avisa y usa la familia instalada elegida con `.Font(...)` o la familia predeterminada. Para una cara estática se puede indicar el archivo exacto de Bold o Italic. La librería puede simular esos estilos cuando el archivo carece de ellos. En fuentes variables con eje `wght`, `.FontWeight(...)` ajusta ese eje. [Carga de archivos en SkiaSharp](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.sktypeface.fromfile) · [Variaciones de fuente](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.sktypeface.clone)

Quedan para una fase posterior el ajuste automático de línea, bidi, ligaduras, fallback por glifo, ejes OpenType adicionales y estilos tipográficos compartidos.

### Árbol de renderizado

El árbol retenido conserva la identidad de cada nodo entre cuadros. Un nodo tiene padre, hijos ordenados, propiedades locales, estilo resuelto, geometría de layout y marcas de invalidación. Las claves identifican elementos repetidos al reordenar una lista. Foco, captura y suscripciones se limpian al retirar un nodo. La API pública oculta los tipos internos del árbol y los objetos nativos de Skia.

```text
Raíz de ventana
└── Cuadrícula principal
    ├── Barra lateral
    │   └── Botones de navegación
    ├── Área central desplazable
    │   ├── Portada con imagen, degradado y acción
    │   └── Colección de tarjetas
    └── Capa superior
        └── Menús o avisos temporales
```

1. **Entrada y estado.** Normalizar coordenadas a unidades lógicas y aplicar cambios en el hilo propietario del árbol. Los resultados de tareas asíncronas se publican en ese hilo. Una animación visual pide cuadros mientras esté activa.
2. **Invalidación.** Marcar estilo, medida, posición, pintura o semántica según la propiedad. Un cambio de texto puede afectar tamaño y propagar medida hacia arriba. Cambiar una opacidad conserva el layout. Agrupar cambios pendientes en un cuadro y conservar el escenario para una exposición o recreación de superficie.
3. **Medida y posición.** Cada nodo recibe restricciones y devuelve tamaño deseado. El padre asigna rectángulos finales. Las filas, columnas y cuadrículas resuelven distribución y espaciado con reglas explícitas de mínimo, máximo, tamaño disponible y desbordamiento.
4. **Pintura.** Recorrer en orden de fondo a frente. Acumular transformaciones y recortes, descartar elementos fuera de vista y dibujar a la resolución física de la superficie. Resolver estado de lienzo al salir de cada subárbol. El primer prototipo puede repintar el marco completo cuando hay cambios. Las regiones dañadas requieren demostrar que la superficie preserva contenido y que sombras, filtros y transparencias se recomponen correctamente.
5. **Interacción y semántica.** La búsqueda bajo el puntero recorre de frente a fondo y usa transformaciones inversas y recortes de pintura. La captura de puntero conserva su destinatario hasta liberar o cancelar. La proyección semántica expone rol, nombre, valor, acciones, foco y límites al host. Los elementos decorativos pueden quedar fuera de esa proyección.

Al inicio el árbol se recorre directamente con el renderer. Si un host pinta en otro hilo, se valida su contrato y se entrega una vista estable de lo que va a dibujar, sin acceder al árbol mutable desde ese hilo. La paralelización se reserva para tareas que beneficien de ella, como la decodificación de imágenes y ciertas mediciones.

## SkiaSharp y decisiones de renderizado

| Capacidad revisada | Decisión para FluentWinUI |
| --- | --- |
| **SkiaSharp 4.158.1** | Candidata estable para arrancar. Las notas documentan correcciones de decodificación en Windows x64, aislamiento de snapshots y muestreo. En el prototipo se verifican restauración, dependencias y binarios para x64 y ARM64, además de x86 si se mantiene como destino. Fijar una versión compatible de Windows App SDK y los paquetes Skia después de esa prueba. [Notas de 4.158.1](https://mono.github.io/SkiaSharp/docs/releases/4.158.1.html) · [Paquetes](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/packages.md) |
| **CPU y GPU en WinUI** | `SKXamlCanvas` rasteriza sobre `WriteableBitmap` y sirve de referencia. `SKSwapChainPanel` usa Ganesh mediante OpenGL ES y los activos ANGLE de WinUI. Se mide el mismo contenido en ambas rutas y se comprueba si los controles permiten el ritmo de cuadros deseado en reposo. [Código de SKXamlCanvas](https://github.com/mono/SkiaSharp/blob/main/source/SkiaSharp.Views/SkiaSharp.Views.WinUI/SKXamlCanvas.cs) · [Código de SKSwapChainPanel](https://github.com/mono/SkiaSharp/blob/main/source/SkiaSharp.Views/SkiaSharp.Views.WinUI/SKSwapChainPanel.cs) |
| **Texto y fuentes variables** | Usar `SKFont` y evaluar `SKShaper` con HarfBuzz para texto complejo. Mantener la medición alineada con el dibujo. El motor de texto cubre saltos de línea, fallback, bidi y agrupaciones de caracteres según se habiliten dichas funciones. Evaluar fuentes variables con las mismas pruebas de métricas. [SkiaSharp 4.0](https://devblogs.microsoft.com/dotnet/skiasharp-4-0-stable/) · [Paquete de integración HarfBuzz](https://github.com/mono/SkiaSharp/blob/main/documentation/dev/packages.md) |
| **Imágenes y efectos** | Evaluar decodificación al tamaño de destino con `SKCodec` donde el formato lo permita, y usar `SKSamplingOptions` según la escala y el tipo de contenido. Empezar con recortes, degradados y sombras. Probar `SKRuntimeEffect` cuando haya un efecto concreto y comparar su costo con una variante simple. [Referencia de tipos de SkiaSharp](https://learn.microsoft.com/en-us/dotnet/api/skiasharp) |
| **Graphite y Direct3D** | Investigar como opciones de backend posteriores. Graphite tiene sus propios contextos y backends. La disponibilidad de Direct3D en Skia para Windows y de Graphite en la API se evalúa junto con la integración de ventana, interoperabilidad y recreación del dispositivo. Cada opción se valida con el mismo laboratorio. [API de SkiaSharp](https://learn.microsoft.com/en-us/dotnet/api/skiasharp) · [Soporte de Direct3D en Windows](https://github.com/mono/SkiaSharp/blob/main/documentation/docfx/releases/3.119.0.md) |

Los archivos gráficos conservarán identificadores independientes del dispositivo. Skia controlará objetos nativos y su liberación, incluyendo al cerrar el host y al recrear el contexto. El caché de imágenes, fuentes, sombras y capas tendrá límites medidos en bytes. Se registrará cuánto se reserva, cuánto se reutiliza y cuánto queda después de cerrar la escena. Una sola superficie RGBA de 3840 × 2160 ocupa aproximadamente 31,6 MiB antes de contar buffers adicionales o texturas. Esto hace que los efectos de pantalla completa y las superficies extra requieran medición temprana.

### Reglas de rendimiento

1. **Dormir en reposo.** Solicitar `Invalidate()` cuando cambie la escena o su estado visual. Activar el reloj de cuadros durante una animación y detenerlo al terminar.
2. **Reutilizar capas.** Si medir demuestra que conviene, generar texturas para capas costosas y reusar su contenido al cambiar transformación u opacidad. Invalidar el contenido si cambia su apariencia o resolución.
3. **Evitar asignaciones por cuadro.** Medir el renderer con la escena caliente por separado del control anfitrión. El objetivo es cero asignaciones administradas en la ruta estable del renderer. Medir también asignaciones nativas y costo total del host por separado.
4. **Compartir recursos GPU.** Buscar un contexto por dispositivo y un caché de fuentes e imágenes por dispositivo compatible. Cuando dos superficies necesiten contextos distintos, registrar el costo y respetar la propiedad de cada recurso.
5. **Blur GPU a escala reducida.** Probar `CaptureScale = 0.5` como punto de partida y comparar calidad, latencia y memoria frente a resolución completa.
6. **Windows Composition.** Investigar si una capa con superficie propia puede animar opacidad y transformación sin redibujar sus nodos en la CPU. Medir el costo de mantener esa superficie y sus texturas.

### Perfiles de renderizado

`RenderProfile` se puede configurar en una `FluentPage` o `FluentWindow`.

- `Auto` usa GPU al ver desenfoque o una card y sigue el estado de Ahorro de energía de Windows.
- `Performance` enumera las GPU físicas con DXGI, identifica la integrada con DXCore e intenta la dedicada antes que la integrada. ANGLE abre cada candidato por LUID y FluentWinUI confirma el LUID del dispositivo D3D11 activo. El mismo renderer Skia dibuja el blur y el glassmorphism en ambos adaptadores.
- `BatterySaver` conserva el blur y el glassmorphism de Skia, reduce el límite de caché de 48 a 24 MiB y limita los repintados de animación a unos 30 Hz. La entrada sigue solicitando cuadros al instante.

**Rendimiento** cambia el adaptador desde la galería. **Estado** muestra el controlador, el LUID confirmado y cualquier intento previo rechazado. Si ANGLE no acepta selección directa, se conserva el backend GPU habitual y su respaldo raster. **GPU de Windows** abre la preferencia por aplicación para el backend habitual. [Selección por LUID de ANGLE](https://chromium.googlesource.com/angle/angle/%2B/2ecfc5a1c29357c6e16555298771cc4d68f20d90/extensions/EGL_ANGLE_platform_angle_d3d_luid.txt)

En el laboratorio, Rendimiento abrió la GTX 1650. Una compilación con un LUID dedicado inválido rechazó ese intento y siguió con la Intel UHD. Se retiró el cambio temporal de prueba.

### Validación de DPI

- La app declara `PerMonitorV2`. El layout y el puntero trabajan en DIPs. El host pide otro cuadro cuando cambia `XamlRoot.RasterizationScale`, incluso si las dimensiones lógicas permanecen iguales. El panel GPU de Rendimiento recrea su superficie al cambiar la escala de composición.
- El smoke de Skia en raster pasó a 125 %, 150 % y 200 %. Comprueba píxeles interiores de glifos, activación del mismo botón y desplazamiento de la lista tras convertir píxeles a coordenadas lógicas. Se ejecuta con `dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release`.
- En WinUI Release x64, **Guardar** abrió su diálogo y la rueda desplazó la lista virtualizada tanto en Raster como en GPU (perfil Auto, Intel UHD) a 125 % y 150 %. `GetDpiForWindow` confirmó 120 y 144 DPI en la misma ventana. En la revisión visual, las etiquetas de los controles examinados se mantuvieron legibles y completas. El árbol de UI Automation expuso **Guardar**, **Activar** e **Intensidad** en ambas escalas. Se restauró el 125 % original de Windows al terminar.
- Pendiente repetir la revisión visual, **Guardar** y la rueda a 200 % en Raster y GPU. El selector estándar del monitor de esta prueba llegó a 175 %. También queda comprobar con Narrador los anuncios y la activación del botón, el toggle y el slider, y repetir al mover la ventana entre pantallas de escalas distintas. Windows detectó un solo monitor activo.

### Materiales e imágenes

`Blur(blurAmount)` filtra lo dibujado detrás del elemento en la escena. `Acrylic(blurAmount, tint)` añade un tinte. El importe es sigma gaussiana en unidades lógicas. Un fondo completamente opaco sobre el efecto lo cubre. El laboratorio muestra sigma 0, 6 y 18 sobre la misma escena. `Gradient`, `Border`, `Shadow` y `Glow` completan el primer grupo de acabados. El renderer limita el área del blur al elemento y reutiliza los filtros.

El modo `Auto` usa raster para escenas sencillas y elige un único `SKSwapChainPanel` cuando hay desenfoque visible. También se puede forzar Raster o GPU. La GPU dibuja la escena en Ganesh sobre ANGLE. Los 48 MiB de límite de caché de Skia excluyen la swap chain, memoria temporal y uso global del controlador. Si se detecta WARP u otro renderer de software conocido, Auto regresa a raster. `UseDesktopAcrylic()` solicita el fondo nativo de Windows para la ventana. Windows controla la intensidad de ese material y el fondo opaco de la superficie GPU lo cubre en el área cliente. El acrylic configurable de Skia pinta el contenido de la aplicación. [Backdrop de Skia](https://api.skia.org/structSkCanvas_1_1SaveLayerRec.html) · [Fondos del sistema de Windows](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops)

`ImageFile("Assets/Portada.jpg", ImageFit.Cover)` admite `Cover`, `Contain` y `Stretch`. Aplica orientación EXIF, recorta las esquinas y carga archivos relativos a la salida de la aplicación. El renderer omite imágenes fuera de vista, decodifica al tamaño cercano que permite el formato y reduce las miniaturas antes de retenerlas. La caché LRU limita los píxeles retenidos a 32 MiB y comparte entradas cuyo tamaño final coincide. Un PNG que exige decodificación completa puede usar otros 32 MiB temporalmente. Un archivo ilegible o que exceda el presupuesto deja visible el fondo del elemento.

Para repetir las pruebas raster y su benchmark, ejecutar `dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark`. El laboratorio acepta `--report-render` y escribe `FluentWinUI-render-<PID>.txt` en la carpeta temporal. Usar procesos separados con `--raster` y `--gpu` para comparar la misma escena. El informe incluye backend activo, controlador, memoria privada, caché de Skia y cuadros dibujados en 500 ms.

| Arranque de prueba WinUI x64 Debug | RAM privada | Caché GPU de Skia | Cuadros nuevos en 500 ms |
| --- | ---: | ---: | ---: |
| Auto, Intel UHD Graphics por ANGLE/D3D11 | 74.8 MiB | 9.09 MiB | 0 |
| Raster | 48.7 MiB | 0 MiB | 0 |

Son dos arranques independientes de la misma escena. La RAM es el total privado del proceso. La caché reportada por Skia es una medida parcial de GPU. El smoke raster registró 0 bytes administrados por cuadro caliente para gradiente/borde, blur y acrylic a 480 × 300. Falta medir el costo por cuadro del backend GPU, comparar DPI en varios monitores y validar la recuperación ante pérdida del dispositivo.

En tres arranques alternados por backend en Release x64, Auto en Intel UHD tuvo una mediana de RAM privada de 71.1 MiB (69.9–71.9) y Raster de 44.6 MiB (44.5–61.8). Los seis procesos registraron cero cuadros en la ventana de reposo. La caché GPU de Skia se mantuvo en 9.09 MiB en Auto. Release compiló y ejecutó el laboratorio con trimming y emitió el aviso `IL2104` en `SkiaSharp.Views.WinUI.Native.Projection`. Debug compiló sin avisos.

## Paso a paso

La fase 5 ya cuenta con listas virtualizadas, columnas fijas, automáticas y proporcionales, y temas en vivo verificados en Cantera. El siguiente bloque del motor empieza con transformaciones de pintura que preservan el layout, continúa con valores evaluados al pintar y termina con un reloj para animaciones en bucle. Cada tarea se verifica con una prueba sin ventana antes de pasar a la siguiente.

| Fase | Trabajo | Criterio de salida |
| --- | --- | --- |
| **0. Preparación** | Conservar este plan, las capturas y fuentes. Registrar decisiones abiertas y el orden de implementación. | Plan listo para revisar. |
| **1. Referencia y líneas base** | Revisar el repositorio de FluentWinForms. Revisar API de encadenamiento, layout, invalidación, temporización, DPI, texto, propiedad de recursos y pruebas. Para cada patrón anotar ruta, idea que merece conservarse, adaptación y cómo verificarla. Registrar el costo de una ventana WinUI vacía en Release y, si hay una escena equivalente en FluentWinForms, medirla. | Inventario de patrones reutilizables y primera hoja de mediciones reproducible. |
| **2. Primer corte de extremo a extremo** | Añadir tipos básicos y layout de fila y columna. Pintar texto, geometría, una imagen y un botón en raster y con `SKXamlCanvas`. Montar la escena desde una página C# dentro del `Frame` y desde una ventana secundaria C#. Conectar DPI, cambios de tamaño y un evento de botón. Validar .NET Hot Reload con el cambio de texto, estilo y espaciado. | La misma composición llega a ambos ejecutores y a ambas formas de alojamiento. El botón funciona tras cambiar tamaño y escala. Las ediciones compatibles se ven en la ventana abierta. El layout produce resultados comprobables sin ventana. |
| **3. Interacción, texto y semántica** | Añadir foco, teclado, captura de puntero, recorte, scroll y navegación. Dejar operativa una proyección UI Automation temprana. Para el primer campo editable, usar un puente de WinUI y verificar IME, caret, selección y portapapeles. | Se puede recorrer y activar la escena con teclado y Narrador. Las pruebas incluyen texto acentuado, emoji y un idioma de escritura de derecha a izquierda. |
| **4. GPU y ciclo de vida** | Integrar `SKSwapChainPanel` detrás del mismo contrato. Probar arranque, bloqueo de sesión, minimización, cambios de monitor, recreación de superficie y cierre. Comparar RAM, memoria GPU y cuadros. Conservar CPU como referencia y ensayar el cambio de superficie ante fallo de inicialización. | Queda documentado qué backend conviene por defecto con datos del equipo de referencia. Se conserva el estado de la escena cuando se recrea la superficie. |
| **5. Composición visual y listas grandes** | Añadir cuadrícula adaptable, tokens, estados, transiciones, degradados, sombras acotadas y virtualización. Verificar edición en vivo con estilos compartidos y escenas con scroll. Asegurar que imágenes y capas tengan presupuestos y que el estado de los elementos sobreviva al reciclaje. | Un cambio de tema alcanza toda la escena. Una lista larga materializa los elementos visibles y un margen de anticipación medido. El launcher original demuestra la primera meta visual. |
| **6. Tres escenas de aceptación** | Terminar las demos originales de launcher, música y productividad en el laboratorio. Ejecutar los guiones de navegación, buscar, redimensionar, reproducir y abrir paneles según corresponda. Revisar las composiciones en C# antes de estabilizar la API. | Cada demo cumple su lista visual, funciona con teclado y tiene mediciones reproducibles, capturas por DPI y una comparación del tamaño de su código con la referencia acordada. |
| **7. Empaquetado y prueba del límite del host** | Empaquetar Core, Skia y el adaptador WinUI según lo necesite un consumidor externo. Construir un ejemplo limpio con los paquetes. Probar un segundo host de escritorio si existe una pregunta de portabilidad o memoria que el raster sin ventana no pueda resolver. | Una aplicación nueva consume la librería sin el código del laboratorio. Quedan documentadas las capacidades y dependencias por host. |

FluentWinForms se usa como fuente de ideas y de casos de prueba. El diseño público de FluentWinUI empieza en esta solución. Su revisión formal está prevista para la fase 1. [Repositorio de FluentWinForms](https://github.com/diegoxd12wee436/FluentWinForms)

## Protocolo de aceptación

| Objetivo | Procedimiento y señal de avance |
| --- | --- |
| RAM y GPU | Con la misma máquina, controlador, versión de paquetes, resolución y DPI, medir ventana vacía, escena estable y pico de interacción. Tomar memoria privada del proceso, memoria administrada y memoria GPU dedicada/compartida por separado. Ejecutar al menos cinco veces en Release y guardar mediana y rango. |
| Estabilidad | Repetir cambios de escena y de tamaño, y volver a medir tras una espera fija. La curva debe estabilizarse en lugar de crecer con cada ciclo. Usar los contadores de recursos del renderer para diagnosticar los casos que no se estabilicen. |
| Fluidez | Registrar tiempo de cuadro P50, P95 y P99 durante scroll, hover y resize. Para una referencia a 60 Hz, usar 16,7 ms como objetivo inicial de intervalo P95 durante una animación sostenida. En reposo, verificar ausencia de repintado periódico provocado por el motor. |
| Nitidez y accesibilidad | Revisar a 100 %, 125 %, 150 % y 200 % de escala, y al trasladar la ventana entre monitores. Probar líneas finas, texto pequeño, imágenes, clipping, foco visible, Narrador, alto contraste y movimiento reducido. Comparar imágenes raster en un entorno de referencia con tolerancia documentada para variaciones entre GPU y fuentes. |
| Facilidad y tokens | Comparar la tarjeta de novedades y una pantalla completa con funcionalidad equivalente. Registrar entorno, tokenizador, tamaño de la muestra y resultado de compilación e interacción. La API debe reducir repetición y mantener la configuración de casos avanzados accesible desde el mismo modelo. |
| Edición en vivo | En una pantalla definida en un solo archivo `.cs`, cambiar texto, estilo y layout con la app abierta. Registrar cuáles cambios se aplican con el perfil Debug y verificar que se preservan la navegación, el estado y los eventos de la pantalla. |

Los límites de RAM e imágenes se fijan tras medir la ventana vacía y el primer corte en el equipo de referencia. También se fijarán allí el backend por defecto y el tamaño mínimo de ventana para cada escena. Las fases se cierran con datos y capturas del laboratorio. El progreso se registra aquí con la versión probada, el resultado y las decisiones que cambien.

### Verificación del primer corte

- WinUI x64 Debug con SkiaSharp 4.158.1 compiló sin errores ni avisos. En una ventana real, al pulsar Guardar se abrió el diálogo de confirmación del prototipo.
- La prueba sin ventana comprobó el montaje en un padre, la activación una vez por clic, la cancelación al soltar fuera o perder captura, y el recorte tras redimensionar. La salida raster contiene el botón y su texto.
- Con la escena fija y la caché caliente, 512 llamadas al renderer registraron 0 bytes de asignaciones administradas en el hilo de la prueba. Quedan pendientes las mediciones del host completo, las asignaciones nativas y la ruta GPU.
- Este corte deja pendientes teclado y UI Automation, navegación con historial, cuadrícula y recarga en vivo.

### Verificación de animaciones

- Un reloj de prueba confirmó las curvas, la continuidad al invertir el hover, el retorno al estado normal, la duración cero y el fin de la animación al llegar al destino.
- La prueba raster comprobó el cambio de escala y la estabilidad del área de interacción. WinUI x64 compiló sin avisos y Guardar siguió abriendo su confirmación en la aplicación.
- Las curvas Bézier calculan la salida a partir del tiempo en el eje X. Los presets usan los puntos de control de la especificación de easing. WinUI solicita cuadros mediante `CompositionTarget.Rendering` mientras hay una transición activa. [Curvas Bézier de W3C](https://www.w3.org/TR/css-easing-1/#cubic-bezier-easing-functions) · [Evento Rendering de WinUI](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.media.compositiontarget.rendering)
