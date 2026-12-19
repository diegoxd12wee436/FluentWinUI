# Scroll virtualizado frente a WinUI XAML · 18 de diciembre de 2026

Ver también la [comparación del layout antes y después de M1 y M2](#layout-m1-y-m2).

**Fluent GPU usó un 44,8 % menos de CPU de proceso que XAML para los mismos 720 avances.** La razón fue 1,81× en CPU y 1,012× en tiempo transcurrido. El ensayo sigue el ritmo de Rendering. No permite asignar una ventaja de 1,81× a los FPS ni estimar el rendimiento de todas las interfaces.

## Resultados

Cinco procesos por modo, en orden rotativo. Cada columna muestra la mediana entre los cinco salvo los rangos. Para las razones se dividen las medianas de tiempo de XAML por las de la variante. El [protocolo](README.md) describe la ventana, el calentamiento y los límites de los contadores.

| Métrica | XAML ListView | Fluent Raster | Fluent GPU |
| --- | ---: | ---: | ---: |
| CPU de proceso, ms | 3 765,6 | 3 265,6 | 2 078,1 |
| Rango de CPU, ms | 3 578,1–3 828,1 | 2 859,4–3 343,8 | 2 015,6–2 437,5 |
| CPU por avance, ms | 5,230 | 4,536 | 2,886 |
| Razón de CPU | 1,00× | 1,15× | 1,81× |
| Tiempo transcurrido, ms | 6 064,0 | 6 033,7 | 5 991,8 |
| Rango transcurrido, ms | 6 013,1–6 217,4 | 6 010,4–6 105,9 | 5 991,2–5 998,5 |
| Razón de tiempo transcurrido | 1,000× | 1,005× | 1,012× |
| P50 de solicitud a callback, ms | 8,300 | 8,300 | 8,296 |
| P95, ms | 9,531 | 9,313 | 9,057 |
| P99, ms | 11,032 | 9,938 | 9,383 |
| Bytes administrados del hilo UI | 1 025 288 | 3 727 176 | 2 361 528 |
| RAM privada inicial, MiB | 37,71 | 40,08 | 113,39 |
| Pico muestreado de RAM privada, MiB | 38,09 | 45,25 | 120,29 |
| Filas máximas observadas en caché o materializadas | 53 | 13 | 13 |

Los 15 procesos validaron las 720 posiciones sin tener que esperar callbacks adicionales. El tramo terminó a 27 360 DIPs con los índices 720 a 730 visibles. La paridad se comprobó por datos, geometría y posición. No se midieron presentaciones físicas. Los tiempos P50 próximos a 8,3 ms son compatibles con un ritmo de 120 Hz.

## Distancia al objetivo

A igualdad de trabajo, 10× en CPU exigiría bajar a 376,56 ms por recorrido, unos 0,523 ms por avance. El mejor modo requiere otra reducción de aproximadamente 81,9 % de su CPU para llegar ahí. Este porcentaje no es una estimación de cuánto se puede optimizar. El proceso incluye trabajo del host, callbacks e instrumentación. La GPU también puede asumir parte del trabajo y no se midió su ocupación.

El mayor coste observado de GPU fue la memoria privada, aproximadamente 3,16 veces el pico de XAML. Los dos modos Fluent asignaron más bytes administrados que XAML. Investigar primero qué se asigna al materializar filas entrantes, y separar CPU de layout, dibujo y host antes de atribuir la diferencia a un componente. El benchmark de cambio de una sola etiqueta es una carga distinta. Este scroll pasa por la ruta completa del renderer.

## Contexto de ejecución

- Release x64, host WinUI sin empaquetar, revisión base `ce1e15f` con cambios locales. Las sondas se compilaron con `FluentWinUITestHost=true`.
- Windows informó Intel64 Family 6 Model 165 Stepping 2, plan de energía Equilibrado, escala de ventana del 125 %, área de lista de 480 × 400 DIPs y dos adaptadores con salida activa.
- Intel UHD Graphics 31.0.101.2115 a 1920 × 1080 y 120 Hz. NVIDIA GeForce GTX 1650 32.0.16.2140 a 3840 × 2160 y 30 Hz. Fluent GPU confirmó ANGLE sobre GTX 1650 y D3D11 en las cinco rondas. No se identificó el adaptador de composición de XAML ni se fijó por software.
- Quedaron fuera de las estadísticas las tres ejecuciones piloto. Los archivos crudos de las rondas están en la carpeta temporal `FluentComparison-8156e0fd-e9ac-410f-9479-9343db451b5b` del equipo de prueba.

## Segunda comparación · Plantillas de fila y layout incremental

Se volvieron a ejecutar cinco rondas por modo antes de editar el motor y otras cinco después. Misma GTX 1650 para Fluent GPU, escala del 125 %, 720 pasos, geometría y datos del protocolo anterior. Las pruebas finales usaron VirtualTextList, sin caché de píxeles, y contadores de fases en el host de pruebas de Fluent. El ListView XAML quedó intacto. Las medianas son entre procesos. Los rangos de CPU advierten de variabilidad entre sesiones y carga de fondo.

| Modo | CPU antes → después, ms | Rango CPU antes, ms | Rango CPU después, ms | Bytes UI antes → después | Pico privado antes → después, MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 3 171,88 → 3 437,50 | 2 796,9–4 343,8 | 2 937,5–4 250,0 | 1 019 496 → 1 024 448 | 38,16 → 38,20 |
| Raster | 2 640,63 → 2 734,38 | 2 250,0–3 578,1 | 2 640,6–2 890,6 | 3 721 024 → 2 513 576 | 44,57 → 44,88 |
| GPU | 2 046,88 → 1 875,00 | 1 500,0–2 578,1 | 1 656,3–1 890,6 | 2 361 480 → 1 156 488 | 121,12 → 119,95 |

Los bytes administrados por el hilo UI disminuyeron un 32,4 % en Raster y un 51,0 % en GPU. La CPU de Raster subió un 3,6 % y la de GPU bajó un 8,4 %. La de XAML cambió aun sin modificaciones. Los rangos se solapan, por lo que no se puede atribuir toda la diferencia de CPU a los cambios. La diferencia de RAM privada de GPU es pequeña y no resuelve su coste de base.

| Modo final | Razón CPU frente a XAML | Reloj, ms | P95 de solicitud a callback, ms | P99, ms |
| --- | ---: | ---: | ---: | ---: |
| XAML | 1,00× | 6 031,84 | 8,65 | 9,44 |
| Raster | 1,26× | 5 990,42 | 8,54 | 8,72 |
| GPU | 1,83× | 5 990,62 | 8,40 | 8,67 |

El objetivo de 10× en CPU equivale aquí a 343,75 ms. Desde 1 875 ms haría falta recortar un 81,7 % adicional. En reloj la razón se mantiene alrededor de 1,01×. No hay medición física de presentación.

### Fases medidas en Fluent

En el tramo de 720 pasos, las medianas acumuladas de Arrange y Draw fueron 51,07 y 277,58 ms en Raster, y 38,90 y 76,65 ms en GPU. El bloque de envío y SwapBuffers registró una mediana de 339,83 ms y rango de 297,71 a 2 892,11 ms. Son tiempos de reloj de secciones de código que pueden incluir esperas. No se deben sumar a la CPU del proceso. El pico de caché reportado por Skia fue 3 727 104 bytes en cada proceso GPU. El siguiente diagnóstico de memoria debe aislar el contexto, la ventana y el controlador antes de recortar otras cachés.

### Decisión sobre reutilización de píxeles

Se alternaron seis procesos Raster con la opción desactivada y activada en orden 0, 1, 1, 0, 0, 1. Con la opción activa se reutilizaron 5 033 filas en cada proceso. La mediana de Draw pasó de 305,45 a 414,32 ms y la de bytes UI de 2 515 560 a 2 742 032. Los intervalos de dibujo se solapan y el trabajo adicional no justificó habilitar la caché por defecto. El [mapa de rendimiento](../docs/plan/RENDIMIENTO.md) explica el uso de la opción.

Carpetas temporales de esta medición en el equipo local

- Antes, `FluentComparison-21b31180-3432-447b-9f0f-bcb23467886c`.
- Prueba alternada, `FluentRow-93162e24-8e35-4dd9-8959-9da877968d45`.
- Después, `FluentComparison-9e25b5e7-b817-4b19-918e-cdd25ed728df`.

## Layout M1 y M2

El scroll anidado tardó un 91,0 % menos por paso y Grid un 48,6 % menos. La referencia es FluentWinUI antes de estos cambios. La prueba mide el trabajo del motor en CPU con la escena caliente, sin ventana. Para comparar con XAML, FPS o presentación física se necesita otro ensayo.

| Escenario | Media antes → después (µs/paso) | Aceleración | P95 antes → después (µs) | Bytes administrados/paso | Llamadas a MeasureText/paso |
| --- | ---: | ---: | ---: | ---: | ---: |
| M1 · Grid con spans | 199,146 → 102,435 | 1,94× | 296,1 → 144,6 | 81 496 → 0 | 351 → 48 |
| M2 · Scroll anidado | 153,184 → 13,742 | 11,15× | 196,6 → 19,4 | 192 → 192 | 384,5 → 3,5 |

Se ejecutaron cinco procesos antes de modificar el motor y cinco después, con el mismo [benchmark](../tests/FluentWinUI.Smoke/Program.LayoutBenchmarks.cs). Cada proceso calentó 256 pasos por escena y cronometró otros 1 024 con Stopwatch. La tabla muestra la mediana de las cinco medias y la mediana de los cinco P95. La aceleración divide ambas medianas de tiempo medio. Los bytes corresponden al hilo actual y excluyen la creación de las cachés, la memoria nativa y la GPU. Las llamadas al medidor incluyen aciertos en la caché interna de Skia y miden visitas a medición de texto, no el total de nodos recorridos.

| Rango entre procesos (µs) | Media antes | Media después | P95 antes | P95 después |
| --- | ---: | ---: | ---: | ---: |
| Grid | 193,084–213,695 | 100,368–105,471 | 224,7–335,3 | 106,7–163,9 |
| Scroll | 152,819–157,494 | 13,204–13,815 | 177,4–211,8 | 16,0–25,7 |

### Carga y equivalencia

- **Grid** combina 24 bloques con columnas Auto, estrella y fija, celdas que abarcan filas y columnas, texto envuelto, grids anidados y una celda implícita. Recorre 256 anchos de 420 a 675 y cambia la visibilidad cada 16 pasos.
- **Scroll** desplaza una página con dos paneles desplazables, 64 etiquetas con ajuste de línea, 64 botones, un editor y una lista virtual de 100 000 filas. Incluye foco, edición, desplazamiento fraccionario, saltos y cambios de ancho entre 500 y 540. El tiempo incluye las mutaciones y Arrange.
- Fuera del cronómetro se repitieron los 256 pasos por escenario. La traza recoge orden, texto, cajas, recortes, visibilidad, foco, desplazamientos, límites y barras. Incluye hashes de 24 imágenes Raster de 680 × 460 por escenario. En los diez procesos coincidió la huella completa de cada escenario. Los píxeles pueden cambiar en otros entornos de fuentes.
- [Smoke](../tests/FluentWinUI.Smoke/Program.LayoutReuse.cs) compara la disposición reutilizada con otra recién creada o sin caché. Cubre intercambios de hijos colapsados, una fila en el índice 70, cambios de columnas implícitas, edición y cambio de versión o de instancia del medidor. La suite general comprueba además rueda, foco, recortes y scroll de listas virtuales.

```text
M1-grid trace=D47090279F4555D3A598D6003B57F302769ECCF4387D8AD81E723F7CE2256FD2
M2-scroll trace=708E14E6F2A9965562E4DE61D1130D645E08C73D7CC778B565745B3714129061
```

### Repetir en PowerShell desde la raíz

```powershell
$p = 'tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj'
$previous = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    dotnet build $p -c Release --nologo -v:q
    if ($LASTEXITCODE) { throw 'Falló la compilación' }
    foreach ($round in 1..5) {
        dotnet run --project $p -c Release --no-build -- --benchmark-layout
        if ($LASTEXITCODE) { throw "Falló la ronda $round" }
    }
} finally {
    $env:DOTNET_TieredCompilation = $previous
}
dotnet run --project $p -c Release -- --benchmark
```

Para comparar cambios futuros, guardar la salida antes de modificar el motor y repetir el bloque después en el mismo equipo. Comprobar primero las dos huellas. El comando con `--benchmark-layout` ejecuta solo estas dos cargas. El último comando ejecuta las regresiones y las mediciones generales.
