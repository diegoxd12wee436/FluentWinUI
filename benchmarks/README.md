# Comparación de scroll con WinUI XAML

La [guía del motor](../docs/plan/CONSOLIDACION.md) describe el montaje, las acciones, el dibujo y los diagnósticos. Consulta el [mapa de rendimiento](../docs/plan/RENDIMIENTO.md) antes de extrapolar resultados de una operación a otra.

Para medir 20 aperturas de una ventana por proceso, ejecuta `.\benchmarks\Run-Lifecycle.ps1`. Usa `-Collect` en otra serie para comprobar referencias vivas y memoria del adaptador. Con `-ObserveRendered` se cuentan los callbacks de WinUI por separado. Consulta [M8 · arranque y ciclo de vida](LIFECYCLE.md).

Para comparar un formulario de 50 campos en XAML, Raster y GPU, ejecuta `.\benchmarks\Run-Updates.ps1 -HostTest -Rounds 3`. Usa `-InspectHost -Rounds 1` en otra ejecución para comprobar UI Automation desde fuera del proceso. Consulta [M7 · host y accesibilidad](HOST.md) para interpretar los tiempos de edición, foco, scroll, retirada y cierre.

Para comparar la navegación y el puntero en 2 000 botones, ejecuta `.\benchmarks\Run-Updates.ps1 -InputTest -Rounds 3`. La sonda cede el hilo UI por tandas. Consulta [M6 · entrada y gestos](INPUT.md) antes de comparar con las mediciones originales sin pausas.

Para medir 24 textos nuevos por lote en XAML, Raster y GPU, ejecuta `.\benchmarks\Run-Updates.ps1 -Text`. Consulta [M5 · motor de texto](TEXT.md) para el ensayo aislado, la comparación alternada y la verificación de píxeles.

Para comparar las tarjetas PNG y SVG con sombra, ejecuta `.\benchmarks\Run-Updates.ps1 -Images`. Consulta [M4 · imágenes y efectos](IMAGES.md) para las pruebas de DPI, caché, precarga y acrylic.

Para comparar cambios de texto entre 2 000 etiquetas, consulta [M3 · actualización localizada frente a XAML](UPDATES.md). El ensayo de scroll se ejecuta por separado.

Desde la raíz del repositorio, en una sesión PowerShell dedicada con escritorio activo, ejecuta

```powershell
.\benchmarks\Run-Comparison.ps1
```

El script compila una sola vez en Release x64 sin empaquetar y con `FluentWinUITestHost=true`. Ejecuta cinco rondas, en cada una rota el primer motor y abre un proceso nuevo por variante. Mantén el mismo monitor, escala, frecuencia, alimentación y carga de fondo. Evita mover el ratón sobre la lista o cambiar el tamaño de la ventana. La ejecución se detiene si una muestra no cumple el contrato. Para una comprobación rápida usa `-Rounds 1`. Las sondas quedan fuera de las compilaciones normales.

## Qué se compara

- Una ventana WinUI por proceso. El tamaño inicial de 720 × 540 píxeles se reajusta a un cliente de 528 × 448 DIPs para que el viewport completo de 480 × 400 DIPs quepa incluso al escalar la pantalla.
- ListView de WinUI con ItemsStackPanel virtualizado, plantilla XAML ligera de ListViewItem, origen indexable bajo demanda y selección desactivada. En FluentWinUI se usa VirtualTextList con dos plantillas de botón, perfil Performance y backend forzado a Raster o GPU. La primera línea base utilizó VirtualList con fábrica por índice. Ambas listas permiten clic, muestran 100 000 filas de 38 DIPs con colores alternos, texto «Elemento 000001» en Segoe UI 15 y margen interior horizontal de 12 DIPs. Cada motor conserva su barra, caché y rasterización de texto. Es una comparación funcional de scroll, sin búsqueda de igualdad píxel a píxel entre motores.
- Antes del tramo medido se comprueban el inicio, el avance de 38 DIPs y el extremo final. Después se solicitan las posiciones 0 a 29 y se vuelve a cero. Se excluyen la creación de ventana y el calentamiento.
- Se solicitan 720 avances de una fila, sin animación. Para continuar, el callback de Rendering debe observar el offset y los dos índices visibles esperados. En Fluent debe haber además un nuevo dibujo. Al final se esperan 27 360 DIPs y los índices 720 a 730, contando desde cero. Se rechazan errores de posición, altura, virtualización, cambios de escala, fallback y tiempos agotados. Se validan texto y tamaño de filas en puntos de control.

## Lectura de los datos

La carpeta temporal que imprime el script contiene `environment.json`, un JSON por proceso, `steps.csv` con una fila por ejecución y `summary.json` con las medianas entre procesos. Conserva esa carpeta junto con la revisión del código para revisar los datos crudos. El hash del ejecutable identifica el host y la marca dirty indica cambios locales.

| Campo | Interpretación |
| --- | --- |
| cpuMs | Tiempo de CPU del proceso completo sumado entre hilos durante los 720 pasos. Incluye el trabajo de la sonda. |
| elapsedMs | Tiempo de reloj monotónico del tramo. La frecuencia de callbacks limita el ritmo observable. |
| stepMs, p50, p95, p99 | Milisegundos desde la solicitud hasta el callback que cumple el criterio. Los percentiles se calculan por proceso por rango más próximo y después se toma su mediana. |
| extraTicks | Callbacks adicionales antes de observar la posición y los índices. No mide cuadros perdidos. |
| uiBytes, gc0–gc2 | Asignación administrada del hilo UI y colecciones del proceso. Excluye buffers y asignaciones nativas de WinUI y Skia. |
| initialMiB, peakMiB | Memoria privada inicial y máximo muestreado cada 60 pasos. No es VRAM. |
| realized | Máximo observado de filas en el rango de caché de ItemsStackPanel o de filas materializadas por VirtualList. |
| arrangeMs, drawMs | Solo en JSON de Fluent. Tiempo de reloj acumulado en Arrange y Draw durante el tramo. En GPU el dibujo puede seguir ejecutándose tras devolver el control al host. |
| submitSwapMs | En ANGLE, tiempo acumulado dentro del envío y SwapBuffers, incluidas posibles esperas. |
| skiaGpuCachePeak | Pico en bytes del contador de caché de Skia observado en la sonda. No incluye todos los recursos del controlador. |
| reusedRows | Aciertos Raster durante la medición. Usa `$env:FLUENT_SCROLL_CACHE='1'` para probar la caché opcional o `'0'` para la ruta predeterminada. |

Para tiempos, divide la mediana de XAML por la mediana de cada variante. Un cociente mayor que uno favorece a FluentWinUI. Un objetivo de 10× en CPU equivale a consumir el 10 % del tiempo de CPU de XAML por la misma secuencia.

No se capturan eventos de presentación de DXGI, energía, ocupación de GPU ni costes internos de XAML. La comprobación del ListView usa [FirstVisibleIndex](https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.itemsstackpanel.firstvisibleindex) y LastVisibleIndex. El callback confirma el estado observado por la aplicación, sin acreditar cuándo se presentó en el monitor. Esta prueba no mide la capacidad máxima sin sincronización ni la latencia física de entrada. Los observadores usan rutas distintas y no se ha descontado su sobrecarga. La sonda histórica `--test-scroll` usa otro protocolo y sigue disponible.

## Navegación proyectada y pruebas globales

`dotnet run --project tests/FluentWinUI.Smoke -c Release -- --bench-global-visibility` mide el primer Tab después de nueva disposición para 100, 1000 y 5000 planos; después recorre el orden caliente. Las medianas y bytes se reportan por separado. La búsqueda de oclusión usa una fase amplia conservadora; no promete velocidad independiente del solapamiento.

`--global-properties` compara 320 árboles pequeños generados por dos semillas y 1920 renderizados entre actualización retenida y montaje limpio, con DPI 100/125/150/200 y cuatro cambios de texto. Los errores incluyen semilla, caso y geometría reproducible. No es una prueba exhaustiva.

La sonda de fallback textual mide dos ventanas consecutivas de 128 frames después de un calentamiento fijo de 8192 frames; reporta también bytes y tiempo del calentamiento. Se conserva el umbral original de 1024 bytes por ventana. La inicialización tiered del runtime puede asignar una vez; esto no implica que la preparación fría ni todas las operaciones sean zero-allocation.

## Siguiente revisión local R8

[Baseline pareada y gradientes recortados](R8-GRADIENTES.md): medición XAML/Raster/GPU y una mejora incremental con paridad de píxeles.
