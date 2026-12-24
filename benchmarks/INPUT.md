# M6 · Entrada, navegación y gestos

**Para 120 cambios de foco con repintado, la CPU de XAML fue 3,91 veces la de Raster y 3,69 veces la de GPU.** Frente al motor anterior, la mejora propia fue 2,97× y 1,49×. No se alcanzó 10× en esta interacción. Los tiempos hasta Rendering no son FPS ni mediciones de presentación física.

## Incidencia de «No responde» y protocolo vigente

Durante la prueba original Windows llegó a indicar que la ventana XAML no respondía. La sonda ejecutaba hasta 512 consultas y cambios consecutivos sin devolver el control al despachador. La mediana final del lote de flechas fue 8,48 s de reloj. Esto explica por qué la ventana podía dejar de procesar mensajes. No permite atribuir una pausa de segundos a una sola tecla en una aplicación normal.

[InputScenario](../tests/FluentWinUI.WinUI.Smoke/InputScenario.cs) ahora cede el hilo al alcanzar 24 ms de trabajo o cada 32 pasos, también durante el calentamiento si supera el presupuesto. Una operación individual puede cruzar el umbral. Los tiempos por operación y `stepBytes` excluyen las pausas. La CPU, el reloj y los bytes del lote incluyen el despachador, las continuaciones y cualquier trabajo intercalado. El script rechaza recorridos sin cesiones.

En una ronda independiente del protocolo nuevo, los tres motores validaron todos los destinos. El proceso de XAML respondió en 25 de 25 consultas de Windows durante una muestra de unos ocho segundos. Es una comprobación puntual de la ventana. Los máximos de la tabla corresponden al bucle caliente, excluyen construcción de ventana, layout inicial y el trabajo que WinUI ejecute al recibir el control.

| XAML, 512 pasos | Cesiones | Tanda máxima (ms) | Lote con pausas (ms) |
| --- | ---: | ---: | ---: |
| Tab | 188 | 39,86 | 6962,82 |
| Shift+Tab | 245 | 44,55 | 9012,81 |
| Flechas | 311 | 58,05 | 13792,15 |
| Puntero | 27 | 49,39 | 763,45 |

En esa ronda, el tramo separado de 120 cambios con pintura consumió 3156,25 ms de CPU en XAML, 890,625 ms en Raster y 828,125 ms en GPU. P95 de 26,06 / 8,46 / 16,92 ms. Hubo variación incluso en GPU. No se mezcla esa ronda con las medianas históricas. Para comparar futuras versiones hay que medir ambas con la sonda vigente.

## Serie principal antes y después de M6

Tres procesos por motor y versión, mediana independiente de cada columna. Las flechas indican antes → después. Los cambios de foco con pintura siempre se sincronizaron con Rendering, incluso antes de corregir las fases en lote. Cada proceso calienta 20 cambios y mide 120. XAML/Fluent divide la CPU del control por la del backend en el mismo bloque. La mejora propia divide CPU anterior por CPU nueva.

| Motor | CPU de proceso (ms) | Propia | XAML/Fluent | Reloj total (ms) | Media por paso (ms) | P95 por paso (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 2062,500 → 2015,625 | control | 1,00× | 2009,79 → 2016,29 | 16,74 → 16,79 | 16,92 → 17,01 |
| Raster | 1531,250 → 515,625 | 2,97× | 1,35× → 3,91× | 1165,80 → 994,21 | 9,71 → 8,28 | 11,89 → 8,52 |
| GPU | 812,500 → 546,875 | 1,49× | 2,54× → 3,69× | 995,32 → 994,70 | 8,29 → 8,29 | 8,47 → 8,45 |

Con 2015,625 ms de CPU de XAML, 10× exigiría bajar a 201,56 ms. Falta reducir un 60,9 % adicional en Raster y un 63,1 % en GPU. Los rangos finales de ambos backends se solapan. El reloj total de GPU se mantuvo prácticamente igual.

| Motor | CPU previa por ronda (ms) | CPU final por ronda (ms) |
| --- | --- | --- |
| XAML | 1843,750 / 2093,750 / 2062,500 | 2375,000 / 2015,625 / 1953,125 |
| Raster | 1531,250 / 1500,000 / 1562,500 | 500,000 / 531,250 / 515,625 |
| GPU | 812,500 / 1015,625 / 781,250 | 515,625 / 546,875 / 562,500 |

| Motor | Bytes UI en 120 pasos | Cajas pintadas | Dibujo del host (ms) | Privada al terminar (MiB) |
| --- | ---: | ---: | ---: | ---: |
| XAML | 54120 → 54120 | n/d | n/d | 147,15 → 148,75 |
| Raster | 8200560 → 68424 | 244920 → 3912 | 998,00 → 52,25 | 55,31 → 52,52 |
| GPU | 7968248 → 79280 | 244920 → 3912 | 371,71 → 44,62 | 152,10 → 153,37 |

Fluent redujo cerca del 99 % las asignaciones administradas de la fase. XAML aún asignó menos. Las cajas incluyen contenedores. El reloj dentro del dibujo mejoró 19,10× en Raster y 8,33× en GPU respecto a Fluent previo. Excluye la presentación y el trabajo asíncrono de GPU. La memoria privada se muestreó al final de la fase. No mide el pico ni la VRAM.

### Lotes originales sin esperas de dibujo entre operaciones

Los cuatro recorridos de 512 pasos se hicieron con el protocolo que produjo el aviso en XAML. Primera significa la primera operación de la fase en una ventana ya montada. Puede incluir JIT y reutilizar trabajo previo. Se calentaron 32 pasos. Media y P95 usan los tiempos individuales. CPU y bytes UI corresponden al lote caliente completo.

| Recorrido | Primera (µs) | Media (µs) | P95 (µs) | CPU (ms/lote) | Bytes UI/lote |
| --- | ---: | ---: | ---: | ---: | ---: |
| Tab · XAML | 10159,5 → 7498,6 | 7283,981 → 6249,141 | 8611,5 → 7824,3 | 3734,375 → 3281,250 | 0 → 0 |
| Tab · Raster | 1646,2 → 1104,5 | 429,393 → 0,592 | 944,7 → 0,1 | 281,250 → 0,000 | 33693696 → 0 |
| Tab · GPU | 1641,4 → 1118,2 | 464,523 → 0,439 | 950,7 → 0,1 | 296,875 → 0,000 | 33693696 → 0 |
| Shift+Tab · XAML | 7481,0 → 7140,5 | 9219,363 → 10442,351 | 11950,5 → 15256,6 | 4703,125 → 5187,500 | 0 → 0 |
| Shift+Tab · Raster | 179,3 → 40,7 | 79,015 → 0,155 | 119,0 → 0,1 | 31,250 → 0,000 | 33693696 → 0 |
| Shift+Tab · GPU | 222,7 → 43,2 | 82,437 → 0,152 | 128,9 → 0,1 | 46,875 → 0,000 | 33693696 → 0 |
| Flechas · XAML | 14695,4 → 13802,4 | 16025,968 → 16567,932 | 21849,0 → 23196,2 | 8187,500 → 8453,125 | 0 → 0 |
| Flechas · Raster | 1236,5 → 1889,6 | 169,061 → 71,380 | 276,5 → 93,0 | 78,125 → 46,875 | 45056 → 0 |
| Flechas · GPU | 1248,8 → 1883,0 | 167,068 → 69,064 | 237,9 → 92,1 | 78,125 → 31,250 | 45056 → 0 |
| Puntero · XAML | 5748,4 → 5558,1 | 235,262 → 252,844 | 230,6 → 308,8 | 109,375 → 125,000 | 678144 → 678144 |
| Puntero · Raster | 2277,4 → 2247,1 | 21,712 → 2,160 | 33,3 → 3,3 | 15,625 → 0,000 | 0 → 0 |
| Puntero · GPU | 2358,8 → 2487,0 | 23,297 → 2,170 | 32,0 → 3,2 | 0,000 → 0,000 | 0 → 0 |

Los ceros de CPU reflejan lotes sin incremento observable del contador de proceso, con saltos de 15,625 ms. Se evita dividir por ellos. El reloj mostró una resolución de 0,1 µs. Unas pocas operaciones lentas pueden subir la media por encima del P95. Los 512 Tab finales ocuparon 0,751 ms en Raster y 0,609 ms en GPU incluyendo el bucle. La primera flecha empeoró en Fluent al construir la lista espacial.

WinUI busca controles nativos con FindNextElement y solicita Focus con teclado. Fluent cambia el foco lógico de la escena. En puntero se comparó FindElementsInHostCoordinates hasta encontrar el botón con MovePointer y la comprobación de hover. Son rutas funcionales con costes diferentes. No se inyectaron pulsaciones físicas. La meta global se evalúa con la fase con repintado, no con estos lotes.

## Motor aislado

[Prueba sin ventana](../tests/FluentWinUI.Smoke/Program.InputBenchmarks.cs), Release sin compilación escalonada. Mediana de tres procesos por versión. Se calientan 128 operaciones y se miden 1024 por caso, salvo layout y reconstrucción con 128. La primera llamada incluye inicialización tardía. Los bytes se refieren al hilo actual en caliente.

| Caso | Primera (µs) | Media (µs) | P95 (µs) | Bytes/op |
| --- | ---: | ---: | ---: | ---: |
| tab | 6418,3 → 3975,1 | 152,289 → 0,021 | 226,7 → 0,1 | 65808 → 0 |
| reverse | 489,2 → 544,7 | 151,347 → 0,022 | 199,3 → 0,1 | 65808 → 0 |
| arrows | 3110,6 → 3239,4 | 136,333 → 17,841 | 170,0 → 18,3 | 88 → 0 |
| pointer | 7371,2 → 6357,1 | 6,131 → 0,434 | 11,3 → 0,6 | 0 → 0 |
| drag | 4734,8 → 4305,0 | 27,053 → 1,401 | 38,5 → 1,7 | 88 → 0 |
| layout | 950,3 → 1010,4 | 449,201 → 535,384 | 513,9 → 830,1 | 0 → 0 |
| rebuild | 860,0 → 604,9 | 155,870 → 83,077 | 198,0 → 132,1 | 65808 → 0 |

- Las flechas mejoraron 7,64×, el movimiento de puntero 14,13× y el arrastre 19,31× frente al motor anterior. Cada arrastre pulsa en el botón 201, cruza otros controles y termina alternando cancelación o liberación con swipe. No se midieron gestos físicos en XAML.
- Tab y Shift+Tab eliminaron la asignación de 65 808 bytes por paso caliente. Sus tiempos finales se acercan demasiado a la resolución del reloj para publicar un multiplicador fiable. La primera flecha pasó de 88 a 98 448 bytes asignados al crear la lista espacial. El primer Tab pasó de 65 960 a 65 712 bytes.
- `layout` mide Arrange. `rebuild` mide limpiar el foco, un Tab, una consulta de puntero y su salida tras cada cambio de ancho, excluyendo el Arrange. La primera consulta es lineal. El índice de bloques se crea en la segunda consulta si hay al menos 128 cajas.
- El layout empeoró un 19,2 % en la serie principal. Para comprobarlo se repitió la prueba en dos copias aisladas del mismo código con motor anterior A y final B, alternando A/B, B/A, B/A, A/B. Las medianas fueron 731,64 → 713,72 µs en layout y 280,71 → 122,32 µs en reconstrucción. El último par de reconstrucción empeoró de 297,26 a 370,32 µs. El incremento de layout de la primera serie no se reprodujo de manera estable. Se conservan ambas series.

### Qué se guarda y cuándo se invalida

- [Teclado](../FluentWinUI.Core/RenderScene.Keyboard.cs). Tab reutiliza la posición y el orden solo con índices estáticos sin grupos ni popup. Omite ordenar si las entradas ya están en orden. Si se mueve el foco por otra vía se busca el origen real. Los grupos y los índices calculados se resuelven al navegar. Las flechas reutilizan los rectángulos visibles en orden de layout y conservan el criterio de distancia y desempate.
- [Puntero](../FluentWinUI.Core/RenderScene.Input.cs). Los límites de bloques consecutivos de 32 cajas permiten descartar zonas al recorrer de atrás hacia delante. Se mantienen el recorte, el orden, el bloqueo por deshabilitados, los predicados y la capa modal. Cursor y tooltip siguen resolviendo sus objetivos. Se reutiliza la tarjeta GPU de la caja alcanzada.
- [Gestos](../FluentWinUI.Core/RenderScene.Gestures.cs). Una estructura conserva el estado de captura y movimiento. Se separa antes de los callbacks de fin y cancelación. La acción de activación solo se crea cuando es necesaria.
- [Host](../FluentWinUI/Hosting/FluentSurface.Accessibility.cs) y [pintura](../FluentWinUI.Skia/SkiaRenderer.Updates.cs). En escenas estáticas compatibles se unen los bordes de foco anterior y nuevo. Se descartó el recorte general que alteraba píxeles en bordes con opacidad o rotación. Al cambiar el foco se vuelve al dibujo completo si hay capas de opacidad, sombras o pintura dinámica. Se conservan las exclusiones de editores, popups y controles complejos.
- Layout completo, recomposición y reflujo local con cambios geométricos invalidan las listas y los bloques. Los cambios efectivos de habilitación y disponibilidad GPU invalidan navegación. Los índices se vuelven a obtener tras scroll. No se modificó la API pública ni las dependencias.

Una sonda local leyó las capacidades de las matrices tras usar las tres rutas. En 2 000 botones quedaron **81 KiB** de datos de índices, sin cabeceras ni auxiliares. Son 2048 entradas de Tab de 16 bytes, 2048 entradas espaciales de 24 bytes y 64 bloques de 16 bytes. Al invalidar se sueltan las referencias de Tab y queda capacidad reutilizable. Una escena grande puede dejar más capacidad retenida.

## Validación

[Regresiones de entrada](../tests/FluentWinUI.Smoke/Program.Input.cs) comparan la secuencia de 512 movimientos de foco y 512 destinos de puntero y eventos de captura, liberación y cancelación con una escena nueva redistribuida antes de cada paso. Coincidió la huella previa y final en las series principal y alternada. Se cubrieron también TabIndex dinámico, grupos de opciones, deshabilitados, colapsados, recortes, superposiciones, popup, reflujo local, identidad virtual y cursor.

```text
M6 trace=B454BF956471E411CFD658B6B1331C5044F25A2F8E527C9520EBA598DEB444AA
```

Se compararon byte a byte 96 cuadros Raster de foco, con y sin capas, en dos modalidades de búfer al 100 %, 125 %, 150 % y 200 %. El host comparó cuatro cuadros contra redibujo completo en cada backend de Fluent. XAML se comprobó por geometría y destino de foco. Se excluyó una ronda auxiliar que perdió el foco esperado durante el calentamiento.

Pasaron Smoke general, las trazas de [M1 y M2](RESULTS.md#layout-m1-y-m2), las huellas de [M4](IMAGES.md) y [M5](TEXT.md), controles de host de [M3](UPDATES.md), M4 y M5 y verificaciones independientes de píxeles M3 y M5. Pasaron las sondas de edición con cambio de backend, movimiento y scroll en Raster y GPU. El control de 720 posiciones dio 6105,86 ms de reloj en XAML, 6056,72 ms en Raster y 12003,95 ms en GPU. La CPU respectiva fue 5312,50 / 4968,75 / 2578,125 ms. Repetir en M8 antes de atribuir la espera a una causa.

La compilación normal Release x64 terminó sin errores con una advertencia IL2104 de recorte en `SkiaSharp.Views.WinUI.Native.Projection`.

## Reproducción

Base `88ac033` con los cambios locales hasta M5. Release x64 sin empaquetar, escala 125 %, Fluent GPU con ANGLE D3D11 sobre GTX 1650 y controlador 32.0.16.2140. El adaptador de XAML no se fijó. [Run-Updates.ps1](Run-Updates.ps1) rota el orden de los procesos. El cliente solicitado mide 848 × 688 DIPs. Se usan 40 filas de 50 botones sin texto de 16 × 16 DIPs, TabIndex explícito por fila y margen de 24. Se validan posiciones y tamaños. Es una prueba de estrés.

El orden es Tab, Shift+Tab, flechas en un cuadrado de 16 pasos por lado y puntero en la celda `(37 × paso) % 2000`. Después se mide Tab con pintura. Cada callback verifica el foco y, en Fluent, también el avance del contador de cuadros. La CPU suma todos los hilos. El P95 es el valor de rango más cercano superior dentro del proceso. Las pausas del protocolo vigente permiten trabajo intercalado y se informan aparte.

En PowerShell desde la raíz, mantener el escritorio activo y el foco en la ventana de la prueba. Evitar otras tareas de escritorio durante las mediciones. El script imprime la carpeta de informes. Usar la sonda vigente en ambos lados de cualquier nueva comparación.

```powershell
.\benchmarks\Run-Updates.ps1 -InputTest -Rounds 3
$env:FLUENT_VERIFY_UPDATES = '1'
try { .\benchmarks\Run-Updates.ps1 -InputTest -Rounds 1 }
finally { Remove-Item Env:FLUENT_VERIFY_UPDATES }
```

En otra sesión de PowerShell para no heredar variables del host, ejecutar el motor aislado.

```powershell
$p = 'tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj'
dotnet run --project $p -c Release -- --benchmark
if ($LASTEXITCODE) { throw 'Smoke' }
$old = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    foreach ($round in 1..3) {
        dotnet run --project $p -c Release --no-build -- --benchmark-input
        if ($LASTEXITCODE) { throw "Falló la ronda $round" }
    }
} finally { $env:DOTNET_TieredCompilation = $old }
```

Carpetas temporales de la serie principal, `FluentInput-82f7601c-abac-42f2-a6ec-b5034ba8d263` y `FluentInput-7325b70b-6e7e-48a8-b48a-c4c490289dee`. La ronda con cesiones se guardó en `FluentInput-1df7a761-0848-4179-b04f-786a4514fe5a`.
