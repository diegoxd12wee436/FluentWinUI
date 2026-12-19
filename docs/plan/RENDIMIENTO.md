# Optimización de FluentWinUI por pasos

## Cómo retomar

Lee el bloque que vayas a ejecutar y sus archivos de entrada. Elige una sola tarea por sesión. Lista archivos antes de editarlos. Compara Release x64 antes y después con la misma escena, monitor, DPI y perfil. Rechaza cambios que alteren el contenido, el foco, el puntero o la navegación. Una hipótesis pasa a resultado cuando hay una prueba reproducible. Conserva también las regresiones.

La [comparación inicial](../../benchmarks/RESULTS.md) evaluó scroll de 100 000 elementos. El cociente entre medianas de CPU fue 1,81× en GPU y 1,15× en Raster respecto a XAML. El pico privado de GPU fue 120,29 MiB y el de XAML 38,09 MiB. El [ensayo de etiquetas](ESTADO.md#actualizaciones-locales-de-texto) comparó dos rutas de Fluent Raster. No hay base para generalizar estos cocientes al resto del motor.

## S · Tarea urgente de esta sesión · Scroll de filas uniformes

1. **S1 · Aislar el coste.** Repite `benchmarks/Run-Comparison.ps1`. Mide en la misma secuencia creación de filas, distribución, dibujo, envío de GPU y memoria de caché de Skia. Distingue el coste de CPU del reloj y del tiempo hasta pantalla. Los callbacks están sincronizados. No equivalen a Present. Guarda los tiempos de diagnóstico fuera del tramo principal si añaden trabajo.
2. **S2 · Materialización.** `FluentWinUI.Core/FluentElement.VirtualList.cs` y `RenderScene.Scroll.cs`. Ya se conservan nodos por índice y se expulsan los lejanos. Evita reconstruir estilos para cada fila sencilla mediante plantillas reutilizables. Conserva la fábrica general para controles con estado. No recicles una identidad expuesta a UI Automation o a callbacks de una fila anterior. Verifica clic, foco, salto al final y regreso.
3. **S3 · Layout.** Para filas simples retenidas, conserva la medida si coinciden ancho, alto, contenido, restricciones y medidor. Traslada los límites usando la posición absoluta del índice, recalcula el recorte y reindexa. Al variar ancho o contenido, vuelve a medir. Excluye las filas complejas hasta tener pruebas. Cuenta cuántas filas se miden en un paso después de calentar.
4. **S4 · Dibujo.** En `FluentWinUI.Skia/SkiaRenderer.cs` evita el trabajo de filas totalmente recortadas. Investiga la reutilización de la franja estable con una superficie propia en Raster. Protege los píxeles fraccionarios por DPI, el thumb y los bordes. Compara contra dibujo completo, incluidos fondos transparentes, scroll inverso, saltos, foco y cambios de tema. Reserva un presupuesto explícito. La cadena de presentación puede descartar su contenido.
5. **S5 · Memoria y envío de GPU.** Inspecciona `FluentWinUI/Hosting/AngleGpuSurface.cs`, `FluentSurface.GpuSelection.cs` y `FluentSurface.Rendering.cs`. Se crean recursos de ANGLE, Skia, swap chain y controlador. La RAM privada incluye más que la caché de Skia. Contrasta memoria inicial, pico, caché y CPU. Revisa flush y liberación al cambiar de dispositivo. No cambies de GPU para aparentar ahorro.
6. **S6 · Cierre.** Ejecuta el Smoke, una compilación normal y cinco rondas por modo sin modificar la carga de XAML. Revisa ratios, P95 y asignaciones con rangos. Registra el efecto observado y conserva una vía de comparación con la fábrica anterior.

## M · Resto del motor, en orden de comprobación

M1 y M2 tienen [mediciones antes y después](../../benchmarks/RESULTS.md#layout-m1-y-m2). Para los siguientes pasos, medir cada hipótesis antes de elegir la solución.

| Paso | Entrada y qué revisar | Prueba de salida |
| --- | --- | --- |
| M1 · Grid · hecho | `RenderScene.Grid.cs` conserva celdas y orden por span. Cada llamada tiene su propio espacio de trabajo. `RenderScene.Layout.cs` reutiliza medidas naturales de texto. | 256 anchos con cambios de visibilidad. 1,94× y 0 bytes administrados por paso en caliente. Coincidieron cajas, orden y muestras Raster. |
| M2 · Scroll anidado · hecho | `RenderScene.ScrollContent.cs` conserva geometría de hojas simples. La medición de un panel de altura fija puede omitir su subárbol. | Lista virtual, edición, foco, resize y saltos. 11,15× y 192 bytes por paso. Coincidieron barras, clips y muestras Raster. Smoke cubre la rueda. |
| M3 · Pintura dinámica | `RenderScene.Updates.cs`, `SkiaRenderer.Updates.cs` y `RenderScene.PaintMotion.cs`. La ruta local actual parte de UpdateText y excluye materiales y animación. Probar límites antiguos y nuevos para hover, opacidad y transformaciones. | Ensayo 6A.5 frente a XAML con indicador fijo y variable. Verificar píxeles y separar coste de copiar la superficie del trabajo evitado. |
| M4 · Imágenes y efectos | `SkiaRenderer.Images.cs`, `SkiaRenderer.Backdrop.cs` y `SkiaRenderer.Shadows.cs`. Medir decodificación en frío, cambios de escala, expulsiones y filtros móviles. Probar precarga cancelable, sin leer GPU a CPU. | Tarjetas con PNG y SVG, varios DPI, fondo fijo y móvil. Registrar memoria nativa, tiempo de primera imagen y coste estable. |
| M5 · Texto | `SkiaRenderer.Text.cs`. La caché por intervalos ya redujo asignaciones de anchos nuevos. Separar medidas de grafemas y construcción de blobs en cargas de texto que nunca se repite. | Comparar con motor recién creado para elipsis, emoji, RTL y cadenas largas. Contar fuentes, runs vivos, asignaciones y P95. |
| M6 · Entrada | `RenderScene.Keyboard.cs` crea una lista y un conjunto en Tab. `RenderScene.Input.cs` y gestos recorren candidatos. Medir antes de introducir índices o pools. | Tab, Shift+Tab, flechas y movimiento continuo sobre 2 000 controles. Excluir deshabilitados y conservar orden, hit testing y captura. |
| M7 · Host y accesibilidad | `FluentSurface.TextBoxes.cs` recorre cajas y copia el diccionario de editores. `FluentSurface.Accessibility.cs` materializa peers. Optimizar actualizaciones sin romper IME ni lectores de pantalla. | Formulario con 50 campos. Medir edición, scroll, eliminación de campos y liberación tras cerrar. Validar Narrador, composición de texto y foco. |
| M8 · Arranque y ciclo de vida | `FluentSurface.cs`, `FluentSurface.Power.cs` y `AngleGpuSurface.cs`. Separar contexto y recursos residentes de crecimiento por ventana. Revisar suspensión y recuperación. | Alternar 20 aperturas, cambios de DPI y minimización. Medir RAM estable, caché, CPU y cuadros en reposo. |
| M9 · Ampliar la comparación | Usar el guion de fase 6A para construcción, gráficos densos, dashboard, animaciones, redimensionado, materiales y energía. Separar GPU integrada y dedicada, y registrar Present cuando haya trazas válidas. | Una pareja funcional por sesión con sus propios datos crudos y límites. La meta de 10× se calcula por operación. |

Las rutas sin prefijo corresponden a Core para RenderScene, Skia para SkiaRenderer y FluentWinUI/Hosting para FluentSurface y AngleGpuSurface.

## Resultado de S · Uso del motor

Para filas simples, la galería ahora prepara dos diseños y obtiene solo el texto y la acción por índice. El sufijo del ID se genera con el índice. Un botón llamado `row` produce `row-0`, `row-1`, etc. Usa el modelo de la aplicación como origen del texto para conservar los cambios al salir de la ventana visible.

```csharp
FluentElement.VirtualTextList("activity", 100_000, 38,
    i => $"Elemento {i + 1:D6}",
    FluentElement.Button("row").Background(ThemeColor.SurfaceRaised),
    FluentElement.Button("row").Background(ThemeColor.SurfaceInset),
    onClick: SeleccionarFila)
    .Height(400).Apply(this);
```

El manejador `SeleccionarFila(int index)` pertenece a la aplicación. Elige `VirtualList` para filas anidadas, editores, controles con estado o acciones asíncronas. El nuevo camino conserva identidades distintas para los elementos entrantes, comparte estilo y layout y mantiene las medidas solo para filas simples de tamaño uniforme. La medida se repite al cambiar ancho, texto o medidor. El medidor debe ser estable para la misma entrada.

El Smoke comprueba equivalencia frente a la fábrica, incluidas cajas, índices, recortes y píxeles al 100 %, 125 %, 150 % y 200 %. Comprueba scroll inverso y fraccionario, salto, cambio de ancho, expulsión del foco y clic después de saltar. En el paso de 38 DIPs de la prueba se registró una medición de etiqueta entrante.

La opción `cachePixels: true` permite conservar hasta 64 imágenes Raster con un presupuesto de 4 MiB de píxeles por renderer. Exige un fondo cuyas líneas sean idénticas, comprueba la posición fraccionaria en píxeles, omite filas parciales y usa dibujo normal en GPU. No se habilitó por defecto. En la lista corta de texto, el coste de comprobar y capturar filas superó el ahorro mediano en la prueba alternada. Revisar [las cifras y sus límites](../../benchmarks/RESULTS.md) antes de activarla.

En el contexto ANGLE del perfil Performance se usa un solo envío explícito antes de SwapBuffers y se limita a 2 MiB el máximo configurado de textura de la caché de glifos de Skia. No constituye un límite de RAM del proceso. Verificar presión de caché con repertorios multilingües antes de extrapolar a editores de texto.

## M1 y M2 · Qué conservar al modificar el layout

- La colocación de Grid depende de la secuencia de hijos visibles y del número de columnas solicitado. Dos secuencias de igual longitud pueden tener celdas distintas. Se vuelven a resolver tamaños y offsets para cada ancho. Los buffers de hasta 64 valores usan la pila y los mayores se devuelven al pool al salir de cada Grid.
- `ITextMeasurer.MeasurementVersion` permite conservar medidas. Su valor predeterminado es `null` y desactiva la reutilización entre layouts. Si un medidor cambia de métricas para los mismos datos, debe emitir una versión nueva antes del siguiente layout. Las medidas naturales se guardan por nodo, texto, medidor y versión. El texto con restricciones de ancho se mide con sus límites actuales.
- En una columna desplazable solo se guarda geometría de hojas simples. Se valida el origen horizontal, ancho, texto, medidor y versión. Cada paso recalcula posición vertical, clip, orden y barra. Los editores, reglas dinámicas y contenedores conservan su propia lógica. El recorrido de la columna sigue siendo lineal. Para listas largas sigue siendo preferible virtualizar.
- Repetir [el protocolo y las comprobaciones](../../benchmarks/RESULTS.md#layout-m1-y-m2) al tocar estas rutas. Los factores comparan el motor con su versión anterior en caliente. La primera distribución construye las cachés. Queda por medir su coste en frío y la memoria retenida con reemplazos frecuentes de la escena.

**Siguiente tarea recomendada · M3.** Medir pintura dinámica con el ensayo 6A.5 antes de ampliar las regiones de repintado. Mantener M8 para investigar la memoria residual de la GPU con aperturas repetidas y una ventana de control que solo inicialice el contexto.
