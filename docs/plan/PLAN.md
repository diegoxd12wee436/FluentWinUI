# Plan de FluentWinUI


## Objetivos 11A–13A · Fluent API compacta (candidato aislado)
API compacta de autoría en [la skill Fluent](../../skills/fluent-ui/SKILL.md), referencia ampliada en [API-COMPACTA.md](API-COMPACTA.md), manifiesto de metadata en [compact-api.json](../api/compact-api.json). Host normal Apply, gap en apertura, texto intrínseco, paleta, Glass semántico, Distribute, Place, Circle, Overlay y Chart de cantidades/números naturales. Se mantiene la API legacy. Suites Core/Skia/Smoke y Analyzer integradas aprobadas en nube, 8/8 pruebas físicas WinUI x64 Debug/Release × Raster/GPU × unpackaged/packaged desarrollo loose, exit 0 y siete grupos; Hot Reload físico Debug. Control WinUI sin Fluent confirmó AV de Frame.Navigate a Page C#-only; fixture usa Page XAML-backed. Self-contained/MSIX distribución firmado no probado (precaución de almacenamiento). No incluye SizeMode genérico, 13B (series diferentes/tooltip por dato), 3D real, recipes o Figma.

## Objetivos 9–10 · Rotación, profundidad y dibujo sencillo

**Implementación en copia aislada de 96fb164 con las seis correcciones previas.** Se conserva el inicio de la aplicación. Las mediciones siguientes pertenecen a 9–10 y se mantienen separadas de las históricas de M9.

- **9A–9E.** Smoke prueba cámara compartida, pivote, inversa, rechazo de singularidades, firmas antiguas y tipadas, subárboles, caras, oclusión por paneles opacos estáticos, captura, gestos, foco y scroll. Se separaron los relojes de seguimiento, profundidad y cambio de cara. Con movimientos continuos, Delay(400) y Depth(50) alcanzan 0, 25 y 50 DIP a los 400, 560 y 720 ms.
- **9F.** Pasaron 160 comparaciones Raster de render parcial y completo a escalas 1, 1,25, 1,5 y 2, más 135 cerca de la cámara sin redibujo completo de respaldo. Se verificaron el recorte de filas virtuales y la reutilización de cuatro capturas compatibles al recomponer. Se reserva el repintado parcial para escenas compatibles. Reordenación, opacidad de grupo, scroll, controles, badges y desenfoque pueden exigir redibujo completo.
- **9G.** TestHost en Windows al 125 % con TextBox nativo en grupo plano, selección, foco, límites UIA y cambio de backend. En la versión previa al último ajuste portable también se verificaron Launcher, pausa al minimizar, ocultar o desactivar y Hot Reload en Visual Studio Community (PID 13980) y dotnet watch (PID 14760). El host conserva el foco lógico de popup o plano si WinUI comunica destino nulo al volver al IDE. En un intento anterior desapareció un popup sin causa identificada.
- **Recuperación en el candidato combinado.** Al fallar Mount y Apply se mantienen escena, foco y popup. El primer intento con dotnet watch (PID 6440) falló en una aserción compuesta tras la tercera edición. En cinco repeticiones se verificó recuperación, cuatro con salida 0 confirmada. La prueba reforzada (PID 4232) recibió tres deltas en el mismo proceso y comprobó una única activación del manejador de la revisión 3. Sigue abierta la intermitencia inicial. Falta repetir en IDE con el último ajuste portable, además de IME manual, Narrador y cambio físico de monitor.
- **9H.** Pasaron Run-FluentChecks.ps1 -BuildWinUI, AnalyzerTests, consumidor NuGet, ocho bloques de guía y compilaciones x64. Persiste IL2104 de SkiaSharp.Views.WinUI.Native.Projection. En Windows, 16/16 pruebas de TestHost combinaron Debug y Release, identidad MSIX de desarrollo y sin empaquetar, Raster y GTX 1650. Hubo 160 comparaciones exactas del host y 1.440 frames incrementales con repintado parcial efectivo. Ninguna de 7.200 muestras superó 16,67 ms. Los MSIX se probaron con registro temporal de desarrollo, sin firma de distribución.
- **10A–10D.** Shapes y Draw usan reloj explícito. Se probaron medidas relativas, curvas, arco, degradado, SVG a tres tamaños y su invalidación, Path reutilizable, parallax y cubo en diez orientaciones con interacción. El dibujo caliente de SVG y trazados registró 0 B gestionados en 256 llamadas. Dos variantes temporales de Cantera se comprobaron a 480 y 1100 DIP.

#### Medición de 9H en Release x64 sin empaquetar

20 tarjetas proyectadas, 180 muestras por serie tras calentamiento. Tiempos en ms. GPU incluye Present. Raster mide hasta Invalidate del bitmap y excluye la latencia posterior del compositor.

| Backend | p50 total | p95 total | p99 total | p95 dibujo | B gestionados en 180 frames |
| --- | ---: | ---: | ---: | ---: | ---: |
| GTX 1650 | 8,317 | 8,450 | 8,576 | 1,234 | 0 |
| Raster | 3,449 | 4,948 | 5,811 | 4,922 | 96 |

Siete de ocho series proyectadas midieron 0 B gestionados. Con cuatro tarjetas de cristal, la memoria privada de Raster creció inicialmente entre 53,40 y 61,70 MiB. En una prueba prolongada previa, seis lotes de 180 frames sumaron 127.045.632 B de incremento privado y 22.032 B gestionados. El crecimiento se concentró en los dos primeros lotes. Falta comprobar la estabilización prolongada del candidato combinado. Para repetir en Debug sin empaquetar usa `pwsh -File benchmarks/Measure-Planes.ps1 -OutputDirectory <carpeta-nueva> -Soak`.

### Experiencia de uso

El desarrollador indica qué se mueve. FluentWinUI resuelve cámara, pivote, recorte, perspectiva, puntero y reloj. Ejemplos de la API en revisión:

```csharp
Card("rueda").Rotate(45);                        // Giro plano existente
Card("tapa").Rotate(x: 20);                      // Como la tapa de un portátil
Card("puerta").Pivot(0, .5).Rotate(y: 30);       // Bisagra izquierda
Card("perfil").Rotate(12, -18).Child(
    Text("Nora"), Button("Ver perfil", OpenProfile));
Card("perfil").RotateOnHover();                  // Sigue al puntero y vuelve al centro
Card("estado").Back(Text("Listo")).FlipOnClick();
Panel("logo").Float();
```

- Usar un solo verbo, `Rotate`. Conservar las firmas de un argumento `degrees`, `Func<double>` y `Motion`, incluida su semántica 2D de pintura local. Dos números significan X e Y en grados. La cámara automática depende del tamaño del panel. `.Perspective(600)` fija opcionalmente la distancia en DIP.
- Se implementó `Rotate(double? x = null, double? y = null)` y el equivalente con `Motion?`. Un eje omitido conserva el valor anterior y cero lo restablece. Permitir encadenar X fijo e Y animado. Evitar llamadas vacías y ambigüedades con el API anterior. Probar control tipado, argumentos nombrados, enteros, decimales, delegados y conversión a grupo de métodos antes de congelar las firmas.
- El opt-in X/Y afecta al subárbol. El giro Z existente sigue siendo local. Para rotar Z con todo el plano, definir un parámetro explícito en la sobrecarga de plano solo si un caso real lo requiere. Sin alias Tilt, RotateX ni RotateY.
- Las recetas funcionan sin fórmulas, lambdas ni temporizadores propios. Ofrecer control manual del giro y del estado de la cara para teclado, táctil y lógica externa. Sin obligar a crear un panel por cada detalle de un icono.

### Objetivos 9 · Paneles completos y profundidad

| Goal | Objetivo 1 | Objetivo 2 | Prueba de cierre |
| --- | --- | --- | --- |
| 9A | Implementar en Core la proyección de un plano en DIP, pivote y cámara automática | Calcular inversa, orientación y dominio visible | Identidad, pivote excéntrico, tamaños extremos, ambas direcciones de giro, 89°/90°/91° y 180°. Error de ida y vuelta ≤ 0,01 DIP en el conjunto bien condicionado. Ningún NaN ni infinito llega al renderer |
| 9B | Integrar Rotate y Perspective en FluentElement y controles tipados | Conservar valores en Child, Apply, Mount y recomposición | Compilar los ejemplos y cadenas antiguas, probar órdenes y ejes omitidos. Las vistas 2D mantienen layout, píxeles y clics |
| 9C | Dibujar panel, hijos y adornos con un ámbito hasta LastDescendantIndex | Resolver clips anidados, BorderRadius, sombras, opacidad, cristal y caras | Probar dos tarjetas superpuestas y una anidada con texto, botón, badge y scrollbar. Ningún efecto escapa al hermano siguiente |
| 9D | Compartir geometría visible con HitIndex, bloques de búsqueda y foco | Mapear captura, arrastre, scroll, gestos, cursor y anclaje de menús | Aceptar un punto visible fuera del rectángulo original y rechazar sus esquinas vacías. Solo la cara superior visible recibe eventos. Probar listas largas y teclado |
| 9E | Muestrear Motion para X/Y y Translate con el mismo reloj | Añadir seguimiento del puntero, retorno suave, Flip y movimiento reducido | Sin relayout por giro. Interrumpir, invertir y reanudar sin saltos. Evitar que el propio hover oscile en un borde. El reverso cambia foco y acciones una sola vez |
| 9F | Invalidar unión de extensiones previas y nuevas del subárbol | Actualizar culling, cachés, índices y repintado parcial | Comparar cada frame incremental con redibujo completo del mismo backend. Incluir oclusión, desaparición de canto, sombra móvil y cambios de DPI. Registrar fallbacks |
| 9G | Asegurar editor nativo, foco, bounds UIA y popups | Validar Hot Reload real y recuperación ante error | En Debug, editar Compose con Apply y Mount, solicitar popup y lanzar excepción. Persisten escena, foco y popup previos. La siguiente edición válida se aplica sin reiniciar y sin duplicar handlers |
| 9H | Verificar Raster y GPU efectivos con las mismas escenas | Medir coste de CPU, presentación, memoria administrada y nativa | Registrar p50/p95/p99, frames fuera de presupuesto, bytes por frame y backend efectivo tras calentamiento. Objetivo de 0 B gestionados por frame estable. Comparar con la base plana y guardar datos crudos |

### Contrato técnico de 9A–9H

1. **Espacio y cámara.** Mantener medida, scroll y virtualización en DIP. Definir X hacia la derecha, Y hacia abajo y Z hacia el observador. Trasladar al pivote, aplicar X y luego Y, reponer pivote y proyectar. Documentar signo y orden mediante esquinas de referencia. Separar transformación espacial y proyección. Para profundidad compartida componer matrices 4×4 padre/hijo antes de reducir cada plano a una homografía 3×3. Multiplicar homografías ya proyectadas solo para grupos deliberadamente aplanados.
2. **Seguridad geométrica.** Recortar en coordenadas homogéneas antes de dividir cerca de la cámara, con almacenamiento acotado reutilizable. Descartar planos singulares, invisibles o sin área para dibujo e input. Ocultar por defecto la cara posterior. El reverso explícito se orienta para que su texto sea legible. Resolver empates por orden de pintura estable e invertir ese orden para los clics. Acotar el primer soporte a planos sin intersecciones arbitrarias.
3. **Pintura.** Usar Save/Concat/Restore de Skia y pilas reutilizables. Clipping exterior en espacio del ancestro y clipping interior en el plano dueño. Conservar cada clip con su transformación. Un rectángulo acumulado previo a proyectar pierde información. No crear texturas ni SaveLayer por tarjeta de forma predeterminada. Validar por separado el coste de opacidad de grupo y filtros de fondo. Si un material no admite proyección, documentar una alternativa sólida segura.
4. **Una geometría por frame.** Guardar proyección, inversa y envolvente de contenido y efectos para el frame presentado. Usar la envolvente solo para descartar candidatos y comprobar luego contorno, clips y puntos locales. Recalcular bloques de hit-test y visibilidad de hijos que se proyectan dentro del viewport. Convertir ambos extremos de un gesto al mismo espacio. Popups en capa superior plana con ancla proyectada.
5. **Editor nativo.** Inicialmente mantener plano el grupo que contiene un TextBox nativo montado, con diagnóstico explícito. No superponer un editor plano a texto inclinado. Probar selección, caret, IME, foco y recuperación. Conservar pruebas de peers. Narrador manual es secundario. Ejecutar 125 % físico y otras escalas simuladas. Cambio real entre monitores cuando haya dos pantallas.
6. **Pruebas y coste.** Usar escenas mínimas y Cantera existente. Separar dibujo de presentación y comparar las mismas dimensiones, escalas y duración. Evitar asignaciones por frame, arrays temporales y muestreo duplicado. Limitar trabajo a grupos activos, detener reloj con vista oculta o inactiva y dejar intacta la ruta plana. No declarar cifras sin medirlas.

### Objetivos 10 · Dibujo y recetas

| Goal | Objetivo 1 | Objetivo 2 | Prueba de cierre |
| --- | --- | --- | --- |
| 10A | Exponer tiempo transcurrido y progreso en Shapes y Draw con animación explícita | Añadir Translate animado por eje reutilizando Motion de 9E | Un dibujo animado sin reloj propio. Una figura estática no solicita frames. Probar pausa, reanudación y movimiento reducido |
| 10B | Incorporar coordenadas relativas opcionales, texto, arco, curvas y degradados en Shapes | Reutilizar SVG e incorporar trazados reutilizables para ilustraciones completas | Centrar al 50 % en tres tamaños sin multiplicar por Width. Mantener DIP por defecto, geometría de círculos y caché de trazados. Probar SVG ausente y escalado |
| 10C | Ofrecer RotateOnHover, Float y Back con FlipOnClick o FlipOnHover | Documentar en CHEATSHEET.md recetas, dibujo relativo y acceso a Draw | Compilar ejemplos cortos y tipados sin Math ni callbacks obligatorios. Probar teclado, toque, cancelación y composición con Motion |
| 10D | Añadir profundidad por capa con cámara compartida para parallax | Encapsular caras y orden de un volumen sencillo en una receta reutilizable | Reproducir separación de icono, fondo y botón, y un cubo rotatorio sin que el consumidor calcule vértices. Probar tamaños distintos, reversos, oclusión e interacción |

10A reutiliza el reloj de 9E para Translate. Las recetas de 10C se apoyan en 9C–9E y 10D comparte la cámara y el orden de 9A–9F. Para un dibujo complejo ofrecer primero SVG, después Shapes y finalmente Draw. Las mallas libres, iluminación física y cruces de geometría con búfer de profundidad requieren una decisión posterior independiente.

### Recetas y tiempos para los casos de UIverse

Propuesta para 9E, 10C y 10D. Un único disparador en la tarjeta coordina las transiciones de sus hijos. Las capas también pueden participar en otro efecto sin depender del puntero.

```csharp
Card("producto").Child(Text("Frente")).Back(Text("Reverso")).FlipOnHover();

Card("perfil").RotateOnHover().Child(
    Text("Perfil").Depth(20),
    Panel("acciones").HStack().Delay(400).Stagger(200).Child(
        Button("Abrir", OpenProfile).Depth(50),
        Button("Guardar", Save).Depth(50),
        Button("Compartir", Share).Depth(50)));
```

| API propuesta | Comportamiento | Comprobación |
| --- | --- | --- |
| `RotateOnHover()` · 10C | Sigue al puntero. Con `RotateOnHover(x: 12, y: -18)` gira a una orientación fija al entrar | El modo fijo mantiene el ángulo al mover el puntero dentro. Ambos vuelven suavemente al salir |
| `FlipOnHover()` · 10C | Muestra Back al entrar y el frente al salir. Usa una zona estable durante el giro y permite activación por teclado o toque | Cruzar 90° sin oscilación, texto especular ni clics en la cara oculta. No interceptar acciones de botones hijos |
| `Depth(50)` · 10D | Desplaza la capa 50 DIP hacia el observador en la cámara compartida. En una receta de entrada anima desde cero hasta esa profundidad | Las sombras, el recorte y el área pulsable siguen a cada botón. El layout se conserva |
| `Delay(400)` · 9E | Retrasa el inicio del efecto del elemento y su grupo 400 ms | Al salir antes del comienzo se cancela el inicio pendiente. Al invertir en curso se parte de la pose visible |
| `Stagger(200)` · 9E | Separa 200 ms los inicios de los hijos directos animados en orden de declaración | Con el retraso del ejemplo, los botones empiezan a los 400, 600 y 800 ms. Validar con reloj controlado, sin temporizadores por hijo |

En 9E validar tiempos finitos y no negativos, reinicio al recomponer y cancelación al desmontar. Con movimiento reducido aplicar directamente el estado funcional final. En 10D comprobar que las capas pueden seguir avanzando aunque el giro del panel ya haya terminado. Para el caso de cristal, comparar también transparencia y desenfoque en ambas rutas de render.

### Referencias y verificación

Caso de aceptación visual en Cantera. En la tarjeta de «Umbral de cobre», inclinar fondo, ilustración, título y botón como una sola superficie. A 480 DIP de ancho conservar el recorte de la ilustración y el scroll exterior. A 1100 DIP comprobar que el perfil vecino permanece plano y que la bitácora sigue recortando las tarjetas laterales. Al dar profundidad solo a la ilustración, mantener el botón legible y pulsable. Ejecutar estas variantes en pruebas sin modificar la experiencia de inicio.

- [UIverse · tarjeta de Smit-Prajapati](https://uiverse.io/Smit-Prajapati/smart-liger-5) inspira el caso de capas con perspectiva, esquinas y efectos de cristal.
- [UIverse · tarjeta de dos caras](https://uiverse.io/vamsidevendrakumar/soft-shrimp-94) sirve para comprobar anverso, reverso y transición.
- [UIverse · indicador cúbico](https://uiverse.io/codingzemigle/modern-sloth-65) y [composición de un cubo con planos](https://3dtransforms.desandro.com/cube) orientan la receta de volumen.
- [SKMatrix](https://learn.microsoft.com/dotnet/api/skiasharp.skmatrix) y [SKCanvas.Concat](https://learn.microsoft.com/dotnet/api/skiasharp.skcanvas.concat) para el adaptador de Skia.
- Ejecutar `tests/Run-FluentChecks.ps1 -BuildWinUI`, TestHost Debug sin empaquetar con `--test-text-box` y `--test-launcher` en `--raster` y `--gpu`. Anotar backend efectivo. Verificar también una edición en Visual Studio. Invocar el controlador de metadatos desde el TestHost comprueba la cola de recomposición, pero no la aplicación de deltas del IDE.

## Estado previo y línea de rendimiento

**Siguiente sesión de optimización · M9 · Ampliar la comparación.** Consulta el [mapa de rendimiento](RENDIMIENTO.md) y [M8 · arranque y ciclo de vida](../../benchmarks/LIFECYCLE.md). Empieza por una pareja funcional de construcción de escena en Release x64 frente a XAML, con datos crudos y las cesiones de [M6](../../benchmarks/INPUT.md). Se mantienen pendientes el cambio real de DPI entre monitores, IME, Narrador y las trazas físicas de 6A.3. Siguen disponibles [M7](../../benchmarks/HOST.md), [M5](../../benchmarks/TEXT.md), [M4](../../benchmarks/IMAGES.md), [M3](../../benchmarks/UPDATES.md), [M1 y M2](../../benchmarks/RESULTS.md#layout-m1-y-m2) y [scroll frente a XAML](../../benchmarks/RESULTS.md). Una tarea por sesión.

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

## Ruta de implementación desde la fase 6

La prioridad al retomar es **6A.1**. Esta ruta actualiza el orden de ejecución de la tabla original y del traspaso anterior de ESTADO.md. Conserva las escenas pendientes de fase 6 y el alcance original de fase 7. Las letras dividen el trabajo en secciones independientes. Ninguna casilla vacía representa una función ya entregada.

**Para el siguiente agente.** Lee solo el bloque de la fase activa, desde su encabezado hasta el siguiente del mismo nivel. Busca por el código de tarea. Lista archivos antes de editar. Resuelve una casilla por sesión, conserva cambios ajenos y evita refactors laterales. El nombre de un archivo nuevo es una propuesta. Comprueba primero si existe un equivalente. Avisa antes de cambiar el framework objetivo o paquetes. Marca la tarea solo al verificar su criterio de salida. Registra en ESTADO.md el comando, resultado real, limitaciones y siguiente código. Si una prueba depende de hardware ausente, déjala pendiente explícitamente. Una medición anterior sigue asociada a su versión.

### Fase 6A · Comparación reproducible con WinUI XAML

**Estado de scroll.** La primera pareja, el guion y el ejecutor de cinco rondas están en [benchmarks](../../benchmarks/README.md). La invocación conjunta usa `--test-scroll-xaml` y `--compare-scroll` con el backend forzado. La sonda histórica `--test-scroll` sigue disponible y usa otro ritmo. Para repetir la línea base usa el ejecutor. Quedan pendientes la medición independiente de presentación, la sobrecarga de la instrumentación y el aislamiento del arranque en frío.

- [x] **6A.1 · Primera pareja ejecutable.** Lee `tests/FluentWinUI.WinUI.Smoke/ScrollProbe.cs`, `FluentWinUI/App.xaml.cs` y el grupo condicionado por `FluentWinUITestHost` en `FluentWinUI/FluentWinUI.csproj`. Añade `tests/FluentWinUI.WinUI.Smoke/XamlScrollProbe.cs` y la opción de prueba `--test-scroll-xaml`. Usa ListView nativo virtualizado con reciclaje, plantilla de fila equivalente, selección desactivada y origen indexable sin construir 100 000 controles. Replica ventana 720 × 540 según AppWindow, viewport de 400 DIPs de alto, 100 000 filas de 38 DIPs, texto «Elemento 000001», colores alternos y acción de fila. Iguala ancho útil, márgenes, fuente, tema y DPI. Conserva las opciones actuales. **Salida**: abrir ambas versiones, comprobar fila inicial, desplazamiento de 38 DIPs y fila final al ir al límite. Verificar que los contenedores realizados se mantienen acotados al navegar. Confirmar que una compilación ordinaria excluye la sonda. Sin optimizaciones ni ratios en esta tarea.
- [ ] **6A.2 · Guion compartido.** Guion sincronizado verificado. Queda separar rendimiento sin sincronización. Extrae datos, dimensiones, calentamiento, pasos y validación a `tests/FluentWinUI.WinUI.Smoke/ScrollScenario.cs`. Restablece posición tras calentar. Avanza 720 veces una fila sin animación. Espera a que el desplazamiento efectivo y la actualización visual correspondan al paso solicitado en ambos hosts. Detecta pasos perdidos y tiempos agotados. Comprueba posición, primer índice visible y número de pasos al finalizar. Separa el ritmo de entrada real del ensayo de rendimiento máximo.
- [ ] **6A.3 · Instrumentación.** Contadores de proceso y fases internas de Fluent disponibles. Faltan trazas de presentación. Crea `BenchmarkReport.cs` junto a las sondas. Emite JSON por proceso con revisión, configuración, CPU, GPU efectiva, controlador, energía, resolución, DPI, escala, frecuencia, backend pedido/real y fallback. Registra tiempos crudos con reloj monotónico, CPU del proceso, bytes asignados en hilo UI, colecciones GC, RAM privada estable y pico. Distingue solicitud, layout, dibujo y presentación. Usa trazas de presentación para latencia y cuadros perdidos cuando estén disponibles. Un callback de render o Invalidate no demuestra presentación. Marca datos ausentes como N/D y calcula por separado la sobrecarga de instrumentar.
- [ ] **6A.4 · Ejecutor y primera línea base.** Ejecutor y línea base disponibles. Queda aislar el arranque en frío. Crea `benchmarks/Run-Comparison.ps1` y `benchmarks/README.md`. Compila una vez en Release x64 con el host de pruebas. Alterna procesos nuevos XAML, Raster y GPU, al menos cinco rondas válidas por modo como protocolo inicial. Mismo monitor, tamaño, alimentación y datos. Separa arranque frío, calentamiento y régimen estable. Rechaza ejecuciones incompletas, con fallback o sin paridad de contenido. Guarda resultados crudos fuera del árbol versionado y resumen reproducible con dispersión. Documenta también regresiones.

Comandos de partida para 6A.1 en una sesión de PowerShell dedicada. La opción XAML se implementa en esa tarea. Ejecuta cada variante por separado y cierra la anterior antes de la siguiente.

```powershell
$env:EnableWinAppRunSupport = 'false'
$env:WindowsPackageType = 'None'
$env:Platform = 'x64'
$env:FluentWinUITestHost = 'true'
dotnet build FluentWinUI/FluentWinUI.csproj -c Release
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release --no-build --no-launch-profile -- --test-scroll-xaml
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release --no-build --no-launch-profile -- --test-scroll --raster
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release --no-build --no-launch-profile -- --test-scroll --gpu
```

Para las siguientes casillas reutiliza el ejecutor. Cada escenario necesita su pareja XAML idiomática, prueba de paridad, datos deterministas y reporte. Usa virtualización y composición nativas donde correspondan. Si hay diferencias de calidad o semántica, publica dos perfiles separados.

- [x] **6A.5 · Actualización localizada.** [M3 con indicadores fijo y variable entre 2 000 elementos](../../benchmarks/UPDATES.md). Medidos CPU, llamadas al medidor en la fila, cajas distribuidas y repintadas y tiempo hasta el callback. El mejor resultado fue 4,10× en CPU frente a XAML.
- [ ] **6A.5 · Presentación física.** Correlacionar los cambios con las trazas de 6A.3. Ampliar la duración y alternar el caso inicial para separar el coste de arranque.
- [ ] **6A.6 · Construcción.** Compara 1 000 botones con acciones y foco equivalentes. Mide por separado construir, montar, primer layout, primera presentación y memoria. Repite con un dashboard de 50 tarjetas para representar una app normal.
- [ ] **6A.7 · Densidad gráfica.** Dibuja 10 000 primitivas visibles con la misma geometría, recorte y calidad. Distingue primitivas gráficas de controles interactivos. Compara también una implementación XAML agrupada cuando proceda.
- [ ] **6A.8 · Movimiento.** Anima 100 elementos con duración, curvas y distancias idénticas. Incluye composición nativa en XAML. Mide intervalos P50/P95/P99, cuadros perdidos, CPU y GPU con frecuencia de pantalla registrada.
- [ ] **6A.9 · Redimensionado.** Reproduce una secuencia de anchos que cruce breakpoints, con texto largo y Grid/Flow. Separa anchos nuevos y repetidos. Verifica que se conservan foco, recortes y número de líneas.
- [ ] **6A.10 · Materiales.** Ensaya gradiente, blur y acrylic con fondo quieto y móvil, en tarjetas y a pantalla completa. Registra área filtrada, capas y calidad. Si los materiales nativos difieren, informa el coste por implementación sin atribuirles equivalencia.
- [ ] **6A.11 · Reposo y energía.** Compara ventana vacía, escena estable, minimizada y reactivada. Registra cuadros, CPU, memoria y energía solo con contador fiable. Comprueba que se detiene el trabajo al ocultarse y reaparece correctamente.
- [ ] **6A.12 · Informe y presupuestos.** Publica en `benchmarks/RESULTS.md` medianas entre procesos, rango, percentiles por proceso y fórmula por métrica. Para tiempos usa `tiempo XAML / tiempo Fluent` con igual unidad de trabajo. Separa throughput de latencia. No derives velocidad de RAM, asignaciones o FPS limitados por sincronización. Fija umbrales de regresión según ruido observado y repite tras cada cambio relevante.

**Aspiraciones por validar.** Investigar 10× en actualización localizada, 5–10× en creación simple y 3–10× en layout masivo. Buscar cero asignaciones administradas en dibujo estable, cero cuadros en reposo, menor RAM en escenas densas y 120 Hz en hardware apto (8,33 ms por cuadro completo). Son objetivos, no resultados ni requisitos para cerrar la línea base. Informar siempre la escena y el hardware concretos.

### Fase 6B · Estado reactivo e identidad

Puntos de entrada: `FluentWinUI.Core/RenderScene.Recomposition.cs`, `FluentWinUI.Core/FluentElement.cs`, `FluentWinUI/Launcher/LauncherWindow.cs`. Prueba con `tests/FluentWinUI.Smoke/Program.Recomposition.cs`. Conserva la captura actual de Child y Apply para valores normales.

- [ ] **6B.1 · Estado mínimo.** Implementa `State<T>` con lectura, escritura, igualdad y suscripción descartable. Prueba que repetir un valor no notifica, desmontar libera referencias y una modificación fuera del hilo de UI sigue un contrato explícito.
- [ ] **6B.2 · Enlaces tipados.** Empieza por texto y visibilidad con `Text(status)` y `VisibleWhen(isReady)` sobre estados, sin lambdas obligatorias. Registra dependencias al montar y suéltalas al reemplazar. Verifica que cambiar un título deja intactos sus hermanos y que un texto con nueva medida actualiza su contenedor.
- [ ] **6B.3 · Agrupación.** Combina escrituras de un turno en una sola solicitud de cuadro. Define orden, reentrada y detección de ciclos. Prueba cien cambios consecutivos y comprueba el último valor sin cien layouts.
- [ ] **6B.4 · Identidad estable.** Mantén los ID actuales. Permite identidad local automática en árboles estáticos y clave explícita para listas dinámicas. Detecta duplicados entre hermanos con ruta útil. Prueba inserción, borrado y reordenación conservando selección, editor, foco y scroll del elemento correcto.
- [ ] **6B.5 · Migración real.** Migra primero el indicador de partida de Cantera y después la selección del diario. Conserva la recomposición estructural para Hot Reload. Verifica que los cambios ordinarios no reconstruyen la página, cierran menús ni cancelan gestos. Repite 6A.5.

### Fase 6C · Invalidación, layout y pintura incremental

Empieza en `FluentWinUI/Hosting/FluentSurface.Rendering.cs`, `FluentWinUI.Core/RenderScene.Layout.cs` y `FluentWinUI.Skia/SkiaRenderer.cs`. Usa 6A.5 y 6A.9 como controles. Conserva una ruta de dibujo completo para comprobar equivalencia.

- [ ] **6C.1 · Diagnóstico.** Añade contadores opcionales de medición, distribución, cajas visitadas, dibujo, capas y motivo de invalidación. Comprueba que desactivarlos no añade asignaciones en el camino caliente.
- [ ] **6C.2 · Clasificación.** Introduce banderas internas de pintura, medida, distribución, transformación y estructura. Color afecta pintura, traslación visual afecta límites pintados y texto de tamaño variable puede afectar medida. Prueba cada categoría y la unión de cambios en un turno.
- [ ] **6C.3 · Layout parcial.** Propaga cambios hasta el primer contenedor que pueda resolverlos. Conserva medidas cuando coincidan restricciones y contenido. Invalida dependencias de Auto, spans, Flow y breakpoints. Compara todas las cajas con layout completo al variar ancho, texto y visibilidad.
- [ ] **6C.4 · Recorte por subárbol.** Omite ramas fuera del viewport cuando sus límites lo permitan. Respeta sombras, popups, badges, transformaciones, editores nativos y barras de scroll. Comprueba hit testing, foco y orden de pintura.
- [ ] **6C.5 · Daño visual.** Une límites anteriores y nuevos, expande por filtros y repinta solapamientos en orden. Empieza en una superficie Raster persistente. En GPU comprueba conservación del buffer o usa una capa persistente. Fuerza dibujo completo al perder contenido, cambiar DPI o superar el coste de actualizar regiones. Compara píxeles tras mover y borrar elementos.
- [ ] **6C.6 · Capas reutilizables.** Separa fondos estables de contenido animado. Evalúa comandos grabados frente a imágenes en caché por tiempo y memoria. Limita bytes, invalida por tema, DPI y recursos, libera al perder dispositivo. Acepta solo mejoras reproducibles sin residuos visuales.
- [ ] **6C.7 · Scroll.** Reutiliza únicamente filas compatibles que salen de la ventana visible. Limpia estado y manejadores al reciclar. Comprueba saltos grandes, teclado y listas anidadas. Repite 6A.2–4 y compara CPU, asignaciones y RAM por separado.

### Fase 6D · Materiales, texto y memoria

Usa `FluentWinUI.Skia/SkiaRenderer.Effects.cs`, `FluentWinUI.Skia/SkiaRenderer.Text.cs` y `FluentWinUI.Skia/LruCache.cs`. Ejecuta `dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark` antes y después. Complementa con 6A.9 o 6A.10 según el cambio.

- [ ] **6D.1 · Fondos.** Mide área filtrada y coste de SaveLayer. Recorta a límites necesarios con margen de muestreo. Reutiliza el fondo filtrado solo si coinciden contenido inferior, clip, escala, radio y orden. Prueba ventanas superpuestas y fondo animado sin imágenes atrasadas.
- [ ] **6D.2 · Calidad de blur.** Prototipa reducción de resolución, filtrado y ampliación en una variante opcional. Compara bordes y texto sobre fondos a varios DPI. Define niveles de calidad y presupuesto de capas según mediciones. Mantén la ruta de calidad original y respeta alto contraste.
- [ ] **6D.3 · Medición tipográfica.** Separa métricas independientes del ancho y distribución en líneas. Reutiliza buffers temporales sin conservar memoria prestada en caché. Mide asignaciones con anchos inéditos, repetidos y texto cambiante. Verifica puntos suspensivos, límites de grafemas y alineación.
- [ ] **6D.4 · Recursos nativos.** Audita fuentes, filtros, shaders, imágenes y superficies. Expón aciertos, expulsiones y bytes estimados por caché. Somete a rotación de imágenes, cambio de tema y cierre repetido. Comprueba estabilización de RAM y liberación de recursos del dispositivo.
- [ ] **6D.5 · Selección de backend.** Contrasta Auto con Raster y GPU forzados en escenas ligeras, materiales y animaciones. Evita alternancia continua al aparecer y desaparecer una tarjeta. Valida inicio, suspensión, recuperación y fallback en hardware disponible.

### Fase 6E · API C# sencilla para quien viene de WinForms

Consulta `FluentWinUI.Core/FluentElement.cs`, `FluentWinUI.Core/FluentElement.Appearance.cs`, `FluentWinUI.Core/FluentElement.Transform.cs` y `FluentWinUI/Launcher/LauncherLayout.cs`. Los ejemplos siguientes son contratos propuestos salvo donde se indica. Conserva compatibilidad con el código existente.

**Convención.** Usa una fachada calificada `UI.Button(...)`. Un método de fábrica y un tipo pueden coexistir. Importar tipos homónimos de varias bibliotecas puede volver ambiguo el nombre corto. Evita exigir importaciones estáticas o introducir una clase pública global Button. En aplicaciones mixtas permite alias para la fachada y para los controles nativos.

```csharp
// Hoy
FluentElement.Button("save").Text("Guardar").Hover(scale: 1.02).OnClick(Guardar);

// Objetivo de 6E.1 y 6E.2
UI.Button("Guardar", id: "save")
    .Hover(translateY: -4, scale: 1.02)
    .OnClick(Guardar);
```

- [ ] **6E.1 · Hover directo.** Conserva las firmas actuales de Hover con color y escala. Añade una sobrecarga con `double translateY` requerido y `double? scale = null` para evitar ambigüedad con `Hover(scale: ...)`. Permite encadenar color sin borrar valores previos. Propaga el desplazamiento en DIPs desde el builder al estado de pintura. Compón con la transformación base, revierte al salir y respeta movimiento reducido. Prueba valores negativos, no finitos, foco, pulsación, deshabilitado, hitbox estable y ausencia de relayout.
- [ ] **6E.2 · Fachada opcional.** Crea `FluentWinUI.Core/UI.cs` con fábricas Button, Text, Heading, Image, Panel, Card, HStack y VStack delegando a las existentes. En UI.Button el primer argumento es la etiqueta. En FluentElement.Button sigue siendo el ID. Documenta la diferencia y usa la identidad de 6B.4. Compila ejemplos con `using UI = FluentWinUI.Core.UI;`, controles WinUI y, en un consumidor aislado, WinForms. No añadas WinForms al motor.
- [ ] **6E.3 · IntelliSense.** Agrupa propiedades comunes y especializadas con extensiones o builders tipados sin romper cadenas. Genera una prueba de compilación por familia. Verifica que texto, imagen y botón exponen primero sus operaciones relevantes y que los diagnósticos señalan la llamada errónea.
- [ ] **6E.4 · Configuración tipada.** Ofrece alternativas a cadenas Grid para Auto, DIPs y proporciones. Añade condiciones de ancho declarativas para los casos comunes de When y VisibleWhen. Mantén predicados avanzados opcionales. Reescribe el encabezado de Cantera y prueba ambos lados de sus umbrales.
- [ ] **6E.5 · Estados y eventos.** Define valores directos para hover, presión, foco y deshabilitado. Admite métodos con nombre para clic, cambio y acciones async. Evita lambdas obligatorias en estilos, bindings y eventos comunes. Comprueba precedencia tema, variante, configuración local y estado, además de cancelación y doble clic.
- [ ] **6E.6 · Validación de experiencia.** Implementa la misma tarjeta, formulario y lista con la API tradicional y la fachada. Cuenta líneas, errores de compilación, llamadas manuales de invalidación y tiempo solo si se observó. Prueba también con un agente limitado a la guía rápida. Conserva ejemplos compilables y registra dificultades concretas.

### Fase 6F · Diseño visual y componentes desde C#

Referencias de código: `FluentWinUI/Launcher/LauncherArtwork.cs`, `FluentWinUI.Core/FluentTokens.cs` y `FluentWinUI.Skia/SkiaRenderer.cs`. Antes de añadir una propiedad, comprueba si existe en el motor y basta exponerla. Mantén Skia directo como extensión avanzada. Cada casilla incluye ejemplo declarativo, prueba visual y revisión de coste.

- [ ] **6F.1 · Auto Layout.** Mapea tamaño fijo, ajuste al contenido, relleno disponible, límites, separación independiente por eje, alineación, proporción y wrap a primitivas existentes. Cubre huecos con opciones tipadas. Prueba tarjetas de texto largo en ventana compacta y amplia.
- [ ] **6F.2 · Superposición.** Añade anclajes y posición absoluta local para insignias, portadas y overlays. Define participación en medida, recorte, orden visual, puntero y Tab. Verifica que una capa decorativa pueda dejar pasar clics.
- [ ] **6F.3 · Biblioteca de componentes.** Construye Button, IconButton, Card e Input reutilizables con tamaño, variante, icono y regiones de contenido. Aplica tokens de color, espaciado, radio, tipografía y duración. Comprueba claro, oscuro, alto contraste y overrides locales.
- [ ] **6F.4 · Iconografía.** Evalúa recursos vectoriales disponibles antes de añadir dependencias. Expón iconos SVG con tamaño, ajuste, tinte y nombre accesible. Define subconjunto admitido, errores de carga y caché. Prueba escalado e iconos decorativos.
- [ ] **6F.5 · Rellenos y máscaras.** Expón rellenos múltiples ordenados, mezcla y máscaras por forma o alfa. Reutiliza gradientes, sombras y contornos actuales. Comprueba transparencia, esquinas, anidación y coste de capas intermedias.
- [ ] **6F.6 · Texto enriquecido.** Añade tramos tipados con fuente, peso, color y enlaces dentro del mismo párrafo. Prueba saltos, elipsis, lectura accesible, navegación por enlaces y escalado.
- [ ] **6F.7 · Movimiento.** Declara propiedades animables, duración y curva con parámetros directos. Añade spring opcional con integración estable según tiempo transcurrido. Verifica inversión a mitad de transición, cancelación, reposo y movimiento reducido.
- [ ] **6F.8 · Tokens de Figma.** Define un formato de intercambio versionado para tokens exportados. Resuelve alias y modos, detecta ciclos y genera C# determinista. Prueba dos importaciones idénticas y un token inválido sin sobrescribir personalizaciones.
- [ ] **6F.9 · Validación de fidelidad.** Construye una tarjeta de álbum con portada, degradado, tipografía, controles, sombra y Hover directo. Compara medidas, colores y estados con un diseño propio aprobado. Lista las operaciones que aún requieren dibujo manual. No exijas Skia directo al consumidor para la tarjeta estándar.

### Fase 6G · Documentación para desarrolladores y agentes

Usa `docs/plan/DEV-UX-SCREENS.md` como origen de casos. Comprueba las APIs en código antes de copiar un ejemplo. Separa las instrucciones del motor de las de consumo.

- [ ] **6G.1 · Inicio.** Crea `docs/getting-started.md` y `docs/agents/QUICKSTART.md` con requisitos reales, primera ventana, botón, cambio de estado, Hot Reload y comandos probados. Incluye equivalencias con WinForms, diferencias entre etiqueta e ID y errores frecuentes.
- [ ] **6G.2 · Catálogo.** Genera `docs/agents/API.md` desde firmas públicas y comentarios XML. Organiza `docs/api/` por layout, tipografía, controles, estilos, estado y animación. Indica valores predeterminados, unidades, límites, invalidación y compatibilidad. Falla la comprobación si el catálogo queda obsoleto.
- [ ] **6G.3 · Recetas.** Crea ejemplos compilables en `docs/recipes/` para login, sidebar, dashboard y ajustes. Incluye estado, teclado y diseño adaptable. Enlázalos desde `docs/agents/PATTERNS.md` con rutas concretas y una receta por problema.
- [ ] **6G.4 · Verificación.** Compila las recetas en CI con el consumidor real. Comprueba enlaces y evita ejemplos futuros en la referencia estable. Ensaya una tarea nueva con documentación mínima y registra métodos inventados o dudas para corregir la guía.

### Fase 6H · Inspector de desarrollo

Integra en Debug desde `FluentWinUI/Hosting/FluentSurface.cs` y `FluentWinUI.Core/RenderScene.cs`. Reutiliza los contadores de 6C.1. Mantén el inspector fuera de las compilaciones de distribución.

- [ ] **6H.1 · Árbol.** Captura una instantánea bajo demanda con ruta, clave, tipo, rectángulo, clip, visibilidad y estado. Añade selección visual por puntero sin activar el control. Verifica coincidencia tras scroll, DPI y transformaciones.
- [ ] **6H.2 · Propiedades.** Muestra padding, margen, restricciones, origen del estilo y tokens resueltos. Permite editar temporalmente valores seguros, deshacerlos y copiar C# válido. No modifiques fuentes automáticamente.
- [ ] **6H.3 · Rendimiento.** Superpone regiones repintadas y muestra evolución de layout, dibujo, memoria, GC y cachés. Identifica el motivo del cuadro. Distingue tiempo CPU de GPU y marca contadores ausentes. Comprueba que el inspector inactivo no mantiene el bucle vivo.
- [ ] **6H.4 · Exportación para agentes.** Exporta JSON local versionado con filtros por subárbol y diagnósticos de desbordamiento, recorte y solapamiento. Omite contenido sensible y valores de editores por defecto. Prueba una pantalla intencionalmente defectuosa y una superposición legítima.

### Fase 6I · Calidad y cierre de escenas

Usa `tests/FluentWinUI.Smoke/` para pruebas deterministas y `tests/FluentWinUI.WinUI.Smoke/` para integración. Conserva las verificaciones previas de Cantera. D2 táctil permanece pendiente hasta probar en hardware adecuado.

- [ ] **6I.1 · Regresión visual.** Genera capturas deterministas con datos, fuentes y reloj fijos. Cubre claro, oscuro, alto contraste, 100/125/150/200 %, compacto/amplio y estados normal, hover, pulsado, foco y deshabilitado. Empieza por una matriz pequeña en CI y amplía en pruebas programadas. Compara Raster y GPU con tolerancias justificadas y revisión de diferencias antes de reemplazar referencias.
- [ ] **6I.2 · Accesibilidad.** Verifica árbol UI Automation, nombres, roles, acciones, orden de Tab, Narrador, movimiento reducido y escalado de texto. Prueba retorno de foco en diálogos, controles personalizados y listas recicladas. Separa verificaciones manuales de automáticas.
- [ ] **6I.3 · Internacionalización.** Prueba RTL, árabe mezclado con números, chino, japonés, emoji compuestos, fuentes alternativas y traducciones largas. Comprueba shaping, dirección, caret, selección, ajuste y elipsis. Corrige un caso reproducible por sesión.
- [ ] **6I.4 · Música.** Retoma el caso pendiente de búsqueda de una pista y selección con teclado. Luego cubre reproducción, progreso y redimensionado en tareas separadas. Registra capturas, mediciones y código de composición comparable.
- [ ] **6I.5 · Productividad.** Cubre navegación, edición y apertura de paneles con un flujo por sesión. Conserva foco y datos al cambiar ancho. Repite las comprobaciones visuales, de rendimiento y extensión del código de la fase 6.
- [ ] **6I.6 · Cantera y cierre.** Repite navegación, diálogo, cambio de DPI y umbrales tras las migraciones. Consolida las tres escenas y documenta las diferencias pendientes antes de estabilizar la API. No marques verificaciones físicas sin ejecutarlas.

### Fase 7A · Distribución y estabilidad dentro de la fase 7 original

- [ ] **7A.1 · Límites.** Inventaría dependencias de `FluentWinUI/Hosting/` hacia la galería. Extrae el host a FluentWinUI.Hosting.WinUI sin arrastrar demos ni sondas. Verifica que Core se prueba sin ventana y que la galería consume el mismo host público que una aplicación externa.
- [ ] **7A.2 · Modularidad.** Evalúa Controls, Themes, DevTools y Testing como paquetes o espacios de nombres según dependencias reales. Conserva Core y Skia independientes del código de demostración. Prueba consumo mínimo y registra el coste de cada dependencia opcional.
- [ ] **7A.3 · Compatibilidad.** Congela el inventario público, añade comprobación de cambios incompatibles y documenta migración, obsolescencia y versionado. Mantén ejemplos anteriores como pruebas de compilación.
- [ ] **7A.4 · NuGet local.** Empaqueta en un feed local, instala en un proyecto limpio y prueba Release x64 empaquetado y sin empaquetar. Comprueba recursos nativos, licencias, publicación, trimming y el aviso IL2104 si persiste. Registra límites del host y conserva los ensayos de la fase 7 original. La publicación externa queda fuera de esta tarea.

### Futuro sin planificar · Interfaces para videojuegos 2D y 3D en tiempo real

**Exploración sin fecha, sin tareas activas y sin compromiso de backend.** Mantener este apartado fuera de la secuencia de implementación. La meta sería dibujar menús, HUD, inventarios y paneles interactivos sobre una escena viva o dentro del mundo 3D.

**Primer prototipo 2D.** Separaría el reloj, la entrada y el destino de dibujo de la ventana WinUI. El juego entregaría tiempo de cuadro, viewport y eventos al motor de UI. Reutilizaría RenderScene y SkiaRenderer sobre un SKCanvas del anfitrión, con guardado y restauración de estado. Probaría un HUD con barra de vida, minimapa y menú de pausa. Actualizaría datos dinámicos por separado y conservaría capas estáticas. El juego controlaría la presentación para evitar dos bucles y dos sincronizaciones verticales.

**Integración 3D.** Dejaría geometría, cámaras, profundidad, iluminación y materiales al motor 3D. Usaría Skia para pintar la interfaz 2D. Para un HUD en pantalla, compondría tras la escena. Para un panel dentro del mundo, renderizaría a una textura con alfa y la aplicaría a una malla. Convertiría el impacto de un rayo en coordenadas UV y después en DIPs para reutilizar hit testing, scroll y foco.

**Interoperabilidad.** Primero comprobaría compatibilidad de dispositivo, formatos, espacio de color, alfa premultiplicado, origen de textura y sincronización entre productor y consumidor. En Windows estudiaría un recurso compartido compatible con D3D11 y ANGLE si el backend lo permite. Evitaría lecturas GPU→CPU por cuadro. Usaría copia explícita como referencia experimental si compartir recursos fuera inviable. Probaría pérdida de dispositivo, resize, vida útil y propiedad de cada recurso.

**Decisión futura.** Compararía el juego solo, con HUD y con panel 3D. Mediría coste adicional de CPU/GPU, latencia, VRAM, copias y percentiles de cuadro. Evaluaría mando, ratón, teclado, captura de entrada y escalado de resolución. Solo después elegiría una integración concreta y un presupuesto de rendimiento.
