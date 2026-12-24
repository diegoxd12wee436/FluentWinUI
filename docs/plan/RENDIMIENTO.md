# Optimización de FluentWinUI por pasos

## Consolidación anterior a M9

Consulta la [migración del motor](CONSOLIDACION.md) y los [comandos públicos](../../benchmarks/README.md). Los valores siguientes corresponden a una estación de trabajo en Release x64, escala 125 % y perfil equilibrado. Son resultados locales. La carga del sistema y la inicialización de los controladores afectan a la comparación.

| Operación | Raster | GPU | XAML | Unidad |
| --- | ---: | ---: | ---: | --- |
| Desplazamiento, 720 pasos | 4078,1 | 2000,0 | 3625,0 | CPU ms |
| Actualización fija, 120 pasos | 703,1 | 640,6 | 781,3 | CPU ms |
| Actualización variable, 120 pasos | 531,3 | 218,8 | 875,0 | CPU ms |
| Imágenes, 120 pasos | 968,8 | 671,9 | 515,6 | CPU ms |
| Texto, 120 pasos | 890,6 | 953,1 | 2078,1 | CPU ms |
| Tabulador, 512 pasos | 31,3 | 31,3 | 4734,4 | CPU ms |

Medianas de cinco rondas de desplazamiento y tres de cada otra operación en la pasada completa. El coste de CPU no representa el tiempo de presentación. En esta muestra XAML gastó menos CPU con imágenes que los dos motores y menos que Raster en desplazamiento. La base anterior de desplazamiento era de una sola ronda, con 2343,8 / 1500,0 / 2843,8 ms respectivamente. No se infiere un factor general de aceleración de estas series.

### Memoria y ventanas

- En la carga de imágenes controlada se pasó de 24 MiB a 8 MiB al recortar y a 2 MiB tras simular la ocultación. Recuperar la carga pesada volvió a exigir 22 incorporaciones a la caché. Son bytes de imágenes, no la memoria del proceso.
- El primer arranque GPU incluyó 1239 ms de inicialización de ANGLE en una sonda de 1611 ms. La reapertura cercana osciló entre 113 y 131 ms. Tras 900 ms osciló entre 1526 y 1550 ms. Se conserva la reserva de 750 ms.
- En la sonda aislada de 40 formularios Raster, el máximo compartido del adaptador pasó de 418,7 MiB con el lienzo original a 144,1 MiB con un mapa persistente por ventana. Quitar la fuente de la imagen dio 146,1 MiB. Reutilizar el mapa entre ventanas dejó una raíz en una repetición y se descartó. La sonda aísla el coste del destino de dibujo. La serie de M8 también incluye restauración, cambios de tamaño y foco. El crecimiento compartido continúa bajo esta carga y no se puede atribuir por completo a objetos administrados.
- En la regresión completa se detectó que, tras cerrar la ventana, podía sobrevivir el último grupo de cinco editores y sus pares de automatización. El host ahora los desconecta al destruir la ventana y también al descargar la superficie. Los cierres conservan el control independiente de foco y selección. No se fuerza la recolección desde el motor.

### Verificación tras ajustar los editores

Durante la repetición, el cliente de automatización recibió otra instancia para el mismo campo al volver del desplazamiento. Cada editor conserva ahora el par solicitado mientras está montado. Pasaron la sonda interna y el cliente externo. Al terminar la serie diagnóstica de 20 cierres por modo quedaron cero ventanas, raíces y referencias de editores o pares en Raster, GPU y XAML.

| Serie normal | Raster | GPU | XAML |
| --- | ---: | ---: | ---: |
| Mediana de reapertura en ms, ciclos 2 a 20 | 69,43 | 96,04 | 182,26 |
| Mediana de restauración en ms, ciclos 2 a 20 | 16,24 | 16,13 | 16,43 |
| Memoria privada al final en MiB | 62,72 | 149,22 | 111,90 |

En una repetición independiente de 720 pasos, la CPU de Raster pasó de 2500,0 a 2390,6 ms, GPU de 1609,4 a 1578,1 y XAML de 3234,4 a 3109,4. Para la actualización variable Raster pasó de 328,1 a 421,9 ms y GPU de 218,8 a 187,5. La variación entre rondas aconseja conservar los dos resultados.

El contador compartido de Raster terminó en 280,4 MiB en la serie diagnóstica. En controles nativos sin el motor, con un solo mapa por ventana, se observaron hasta 24,7 MiB en 40 aperturas. Con tres cambios adicionales de tamaño y de mapa por ventana, hasta 62,4 MiB en 20. El recambio de superficies de WinUI reproduce parte del comportamiento. La persistencia del mapa ayuda en los formularios de tamaño fijo, pero queda pendiente aislar el resto del consumo al cambiar de tamaño. Estas cifras de adaptador no se suman a la memoria privada.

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

M1 y M2 tienen [mediciones antes y después](../../benchmarks/RESULTS.md#layout-m1-y-m2). Se compararon [M3](../../benchmarks/UPDATES.md), [M4](../../benchmarks/IMAGES.md), [M5](../../benchmarks/TEXT.md), [M6](../../benchmarks/INPUT.md), [M7](../../benchmarks/HOST.md) y [M8](../../benchmarks/LIFECYCLE.md) con XAML. Para los siguientes pasos, medir cada hipótesis antes de elegir la solución.

| Paso | Entrada y qué revisar | Prueba de salida |
| --- | --- | --- |
| M1 · Grid · hecho | `RenderScene.Grid.cs` conserva celdas y orden por span. Cada llamada tiene su propio espacio de trabajo. `RenderScene.Layout.cs` reutiliza medidas naturales de texto. | 256 anchos con cambios de visibilidad. 1,94× y 0 bytes administrados por paso en caliente. Coincidieron cajas, orden y muestras Raster. |
| M2 · Scroll anidado · hecho | `RenderScene.ScrollContent.cs` conserva geometría de hojas simples. La medición de un panel de altura fija puede omitir su subárbol. | Lista virtual, edición, foco, resize y saltos. 11,15× y 192 bytes por paso. Coincidieron barras, clips y muestras Raster. Smoke cubre la rueda. |
| M3 · Pintura dinámica · hecho | `RenderScene.Updates.cs` y `SkiaRenderer.Updates.cs` unen las huellas anterior y actual en hojas con hover, opacidad o transformaciones. `FluentSurface.Raster.cs` conserva los píxeles y GPU reutiliza una superficie del contexto. | [6A.5](../../benchmarks/UPDATES.md) con 2 000 etiquetas. En CPU frente a XAML, GPU alcanzó 1,22× con indicador fijo y 4,10× con ancho variable. Pasaron las comparaciones de píxeles. Pendiente medir presentación física. |
| M4 · Imágenes y efectos · hecho | Precarga cancelable, reutilización de originales PNG pequeños y SVG, regiones con sombras en Raster y capturas adaptativas para blur. GPU mantiene el dibujo directo con sombras. | [Mediciones de la galería](../../benchmarks/IMAGES.md). 2,42× al volver tras expulsiones en Raster. Frente a XAML en CPU, GPU 0,95× y Raster 0,73×. Vigilar el coste en frío y la memoria al cambiar de DPI. |
| M5 · Texto · hecho | `SkiaRenderer.Text.cs` difiere SKTextBlob hasta dibujar, conserva métricas y avances por fuente y reutiliza líneas expulsadas. | [Mediciones de texto](../../benchmarks/TEXT.md). Medición de la cadena larga 7,23× frente al motor previo. CPU frente a XAML en el bloque final de 24 etiquetas, GPU 2,29× y Raster 2,13×. Bajaron las asignaciones UI cerca del 70 %. La mejora de CPU propia varió de signo entre series. Coincidieron las huellas. |
| M6 · Entrada · hecho | Orden de Tab reutilizable, geometría para flechas, bloques para hit testing, gestos sin asignaciones calientes y repintado acotado del foco estático. | [Entrada y gestos](../../benchmarks/INPUT.md). CPU de 120 cambios con repintado frente a XAML, 3,91× en Raster y 3,69× en GPU. Mejora propia de 2,97× y 1,49×. Índices de 81 KiB con 2 000 botones. La sonda ya cede el hilo UI. |
| M7 · Host y accesibilidad · medido | Los editores conservan su geometría y recorte. Solo se recopilan las bajas. WinUI gestiona los peers de edición y el host omite los campos invisibles. | [Formulario de 50 campos](../../benchmarks/HOST.md). Colocación estable sin asignaciones por paso. En scroll bajaron los bytes UI un 53,1 % en Raster y un 72,7 % en GPU. XAML mantuvo menor CPU en scroll. Pasó el cliente externo de UI Automation. Pendientes las pruebas manuales de Narrador e IME. |
| M8 · Arranque y ciclo de vida · medido | En Performance se conserva la conexión de ANGLE durante 750 ms entre ventanas. Cada cierre libera superficie y contexto. Se comprueba el foco al volver y solo Auto observa el ahorro de energía del sistema. | [20 aperturas por proceso](../../benchmarks/LIFECYCLE.md), con minimización, restauración y cambio de tamaño al 125 %. Se separan series normales, recolección forzada y callbacks de WinUI. Pendientes cambio real de DPI y seguimiento de la memoria compartida de Raster. |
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

## Siguiente tarea · M9 · Ampliar la comparación

1. **Primera pareja de 6A.** Comparar la construcción de una escena equivalente en XAML y Fluent con Raster y GPU. Fijar contenido, geometría, número de controles, fuentes, escala y acciones antes de medir. Usar el mismo cliente y una ventana auxiliar como en [M8](../../benchmarks/LIFECYCLE.md). Separar construcción del árbol, montaje, layout y primer cuadro. Verificar geometría, contenido, navegación y accesibilidad.
2. **Protocolo.** Medir la base antes de optimizar. Repetir Release x64 con el mismo monitor, adaptador y perfil. Separar el primer uso de la ruta caliente, rotar procesos y conservar los datos crudos. Aplicar las [cesiones de M6](../../benchmarks/INPUT.md) a las tandas, también al calentar. Registrar máxima tanda, CPU, media, P95, bytes UI y memoria privada y del adaptador. Separar las esperas superiores a 750 ms de las reaperturas rápidas de ANGLE.
3. **Criterio.** Calcular XAML/Fluent por operación. Distinguir la mejora propia de la meta de 10× frente a XAML y conservar las regresiones. Separar integrada y dedicada cuando se conozca el adaptador. Informar Present solo con trazas válidas. Repetir Smoke, las sondas nativas y los controles de [M7](../../benchmarks/HOST.md) y M8.
4. **Después, una pareja por sesión.** Gráficos densos, dashboard, animaciones, redimensionado, materiales y energía. Seguir la memoria compartida de Raster entre ventanas y comprobar cambios reales de DPI cuando haya monitores con escalas distintas. Se mantienen las pruebas manuales de Narrador e IME de M7.
