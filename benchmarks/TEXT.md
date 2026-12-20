# M5 · Motor de texto

**En la serie principal, XAML consumió 2,29 veces la CPU de Fluent GPU y 2,13 veces la de Raster.** La versión previa de Fluent ya tenía ventaja. En esta serie el cambio de motor aumentó la CPU total un 13,0 % en GPU y un 3,7 % en Raster. La medición aislada de texto largo mejoró 7,23×. Son comparaciones distintas.

## Host Release x64

Medianas por columna de tres procesos por motor antes y otros tres después. Cada proceso realiza 120 actualizaciones de 24 etiquetas tras 20 de calentamiento. Las flechas indican antes → después. La aceleración propia divide CPU anterior por CPU nueva. El cociente XAML/Fluent usa el control del mismo bloque. Una razón mayor que uno favorece a Fluent.

| Motor | CPU de proceso (ms) | Propia | XAML/Fluent antes → después | Reloj total (ms) | P50 por lote (ms) | P95 por lote (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 1828,125 → 1859,375 | control | 1,00× | 2042,01 → 2000,12 | 16,59 → 16,59 | 16,90 → 16,85 |
| Raster | 843,750 → 875,000 | 0,96× | 2,17× → 2,13× | 1003,69 → 1003,04 | 8,30 → 8,30 | 8,70 → 8,48 |
| GPU | 718,750 → 812,500 | 0,88× | 2,54× → 2,29× | 1003,89 → 1001,93 | 8,30 → 8,30 | 8,71 → 8,40 |

**Distancia a 10× en CPU.** El presupuesto sería 185,94 ms por los 120 lotes, un recorte adicional del 77,1 % en GPU o del 78,8 % en Raster respecto al bloque final. El reloj mide hasta el callback de Rendering. No se midieron Present, FPS físicos, energía ni tiempo de ejecución de la GPU.

| CPU por proceso (ms) | Serie previa | Serie final |
| --- | --- | --- |
| XAML | 1828,125 / 1812,500 / 1890,625 | 1828,125 / 1890,625 / 1859,375 |
| Raster | 1015,625 / 765,625 / 843,750 | 875,000 / 859,375 / 937,500 |
| GPU | 671,875 / 718,750 / 734,375 | 796,875 / 812,500 / 812,500 |

### Primera carga y memoria

Primera carga desde la creación del contenido hasta el primer callback válido, con ventana y backend ya iniciados. Cada proceso aporta una muestra fría. Tres muestras por motor permiten dar una mediana, pero serían insuficientes para caracterizar un P95 de arranque. La caché de fuentes del sistema queda intacta.

| Motor | Primera carga (ms) | Primera CPU (ms) | Bytes UI al cargar | Privada final, inicio → cargado (MiB) | Pico privado antes → después (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 42,57 → 40,38 | 46,875 → 31,250 | 64056 → 76392 | 31,67 → 32,80 | 67,97 → 68,22 |
| Raster | 53,98 → 58,38 | 62,500 → 62,500 | 157096 → 150224 | 42,09 → 42,32 | 44,71 → 48,16 |
| GPU | 70,93 → 63,45 | 62,500 → 62,500 | 155624 → 148752 | 124,47 → 128,74 | 135,48 → 142,60 |

XAML abrió antes. La CPU fría tiene una granularidad observada de 15,625 ms. El pico muestreado toma la memoria privada al cargar y cada 30 lotes medidos. Incluye recursos nativos del proceso y excluye la medición directa de VRAM. El pico subió en ambos backends de Fluent. GPU ya partía de 124,47 MiB antes de montar las etiquetas.

| Motor | Bytes UI en caliente | Tiempo en las actualizaciones (ms) | Dibujo del host (ms) |
| --- | ---: | ---: | ---: |
| XAML | 644608 → 644608 | 17,44 → 17,88 | n/d |
| Raster | 2572488 → 775512 | 195,00 → 82,63 | 216,33 → 138,24 |
| GPU | 2585136 → 793696 | 193,16 → 67,87 | 189,21 → 98,97 |

Las asignaciones administradas del hilo UI bajaron un 69,9 % en Raster y un 69,3 % en GPU. Ambas siguieron por encima de XAML. El tiempo de actualización suma los setters de TextBlock o las llamadas a UpdateText, que pueden incluir layout en Fluent. Los motores difieren en el trabajo diferido. Dibujo incluye el repintado y las copias del host. En Fluent se contaron 4440 cajas por proceso en caliente. Estos dos cronómetros miden secciones de reloj y no se suman a la CPU de todos los hilos.

## Comprobación alternada

Para investigar la subida de CPU repetí el ensayo con una compilación del host y dos DLL de FluentWinUI.Skia. A usa `SkiaRenderer.Text.cs` de `88ac033`, idéntico al archivo previo a M5. B usa el motor final. El resto de fuentes, incluidos los cambios locales de M4, son comunes. Cuatro rondas, 20 procesos nuevos en total. Se alternó el orden A/B y qué backend se probaba primero. XAML se ejecutó entre las dos parejas de cada ronda. Cada celda muestra CPU en ms, siempre en orden A → B aunque el proceso B arrancara primero.

| Ronda | XAML | Raster | GPU |
| --- | ---: | ---: | ---: |
| 1 | 1937,500 | 1171,875 → 953,125 | 937,500 → 812,500 |
| 2 | 1859,375 | 1031,250 → 1031,250 | 765,625 → 765,625 |
| 3 | 1921,875 | 968,750 → 796,875 | 937,500 → 953,125 |
| 4 | 1828,125 | 765,625 → 828,125 | 656,250 → 796,875 |
| Mediana | 1890,625 | 1000,000 → 890,625 | 851,563 → 804,688 |

La razón de medianas de CPU propia fue 1,12× en Raster y 1,06× en GPU. Las razones XAML/B fueron 2,12× y 2,35×. GPU mejoró en una pareja, empató en otra y empeoró en dos. El signo del cambio entre medianas se invirtió respecto a la serie principal. Con esta dispersión no se puede atribuir al motor una reducción estable de la CPU total, del coste frío ni del pico privado.

| Motor | Primera carga (ms) | P95 caliente (ms) | Pico (MiB) | Bytes UI calientes | Actualización (ms) | Dibujo (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 41,56 | 17,16 | 67,71 | 644864 | 18,08 | n/d |
| Raster | 60,20 → 58,19 | 8,54 → 8,50 | 47,69 → 47,59 | 2572488 → 775440 | 187,06 → 85,24 | 209,89 → 146,68 |
| GPU | 61,29 → 68,25 | 8,53 → 8,48 | 140,24 → 137,39 | 2585160 → 793480 | 175,00 → 72,55 | 174,02 → 102,12 |

**Decisión.** Conservar los cambios por el ahorro repetido de asignaciones, tiempo en UpdateText y dibujo, con equivalencia visual en las pruebas. Investigar el resto de CPU por hilo y las esperas de presentación antes de estimar el beneficio visible.

## Motor aislado

[Benchmark sin ventana](../tests/FluentWinUI.Smoke/Program.TextBenchmarks.cs). Release, compilación escalonada desactivada, tres procesos por versión. Cada caso usa su propio renderer, 640 operaciones de calentamiento y 2048 medidas con Stopwatch. Se muestra la mediana de las medias y la de los P95 por proceso, en µs por operación. Los bytes corresponden al hilo actual y excluyen la generación de cadenas y la memoria nativa.

| Caso | Media antes → después | Mejora propia | P95 antes → después | Bytes/op |
| --- | ---: | ---: | ---: | ---: |
| plain | 4,335 → 2,003 | 2,16× | 4,5 → 2,1 | 200 → 0 |
| ellipsis | 16,624 → 2,517 | 6,60× | 20,5 → 2,6 | 328 → 0 |
| wrap | 25,111 → 3,765 | 6,67× | 38,8 → 3,8 | 608 → 0 |
| emoji | 21,310 → 4,307 | 4,95× | 29,6 → 4,4 | 880 → 0 |
| rtl | 23,115 → 5,241 | 4,41× | 33,9 → 5,7 | 496 → 0 |
| long | 112,333 → 15,544 | 7,23× | 131,4 → 15,9 | 3952 → 0 |
| resize | 0,594 → 0,445 | 1,33× | 0,4 → 0,5 | 8,26 → 3,98 |
| hit | 0,198 → 0,179 | 1,11× | 0,2 → 0,2 | 0 → 0 |
| dynamic | 54,023 → 24,094 | 2,24× | 66,3 → 29,0 | 1760 → 320 |

- `plain`, `ellipsis` y `wrap` miden etiquetas latinas nuevas con un prefijo numérico. `emoji` incluye combinaciones, tonos de piel, ZWJ, banderas y espaciado 0,75. `rtl` mezcla árabe, hebreo y números. `long` combina varios sistemas de escritura y una palabra de 256 letras. El ancho es 184 DIPs y la altura con elipsis es 42.
- `resize` aumenta el ancho 1/16 DIP por paso. El P95 subió 0,1 µs aunque bajó la media. Los pocos fallos de caché pueden elevar la media por encima del P95. `hit` repite el mismo texto y ancho. Las diferencias de décimas de microsegundo están cerca de la resolución del reloj.
- `dynamic` incluye medición explícita, UpdateText, limpieza y dibujo Raster de una etiqueta con espaciado. Todavía se asignan 320 bytes por operación. La medición sola llegó a cero bytes administrados en caliente para las seis cargas de cadenas nuevas.
- Cada caso acabó con una fuente y 512 entradas de texto, salvo `resize` con 33 y `hit` con dos, en ambas versiones. El contador incluye las medidas sin blob. No representa el total de blobs nativos ni todos los recursos internos de Skia.

## Decisiones del motor

[SkiaRenderer.Text.cs](../FluentWinUI.Skia/SkiaRenderer.Text.cs) conserva la API Fluent, el framework y SkiaSharp 4.158.1. Se revisaron las [versiones publicadas](https://github.com/dotnet/SkiaSharp/releases) y las firmas del paquete instalado.

1. Se separó [SKFont.MeasureText](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skfont.measuretext?view=skiasharp) de [SKTextBlob.Create](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.sktextblob.create?view=skiasharp). Una línea guarda el intervalo UTF-16, el indicador de elipsis y el ancho exacto. Se crean los blobs al primer dibujo y se liberan al expulsar el registro o destruir el renderer. Si la fuente salió de caché entre medición y dibujo, se resuelve por la misma clave.
2. Cada una de las 64 fuentes conserva sus métricas. Para el ajuste, una tabla opcional de 256 posiciones valida la unidad UTF-16 completa y vuelve a medir en caso de colisión. Otro índice ordinal reutiliza hasta 32 grafemas compuestos de hasta 16 unidades por fuente. Los demás siguen la medición normal. Se mantienen los 512 registros de texto y los 128 intervalos de ajuste. Estos límites cuentan entradas y no limitan el tamaño de cada cadena.
3. Se evita volver a segmentar pares ASCII dentro de una línea y se usa StringInfo para límites complejos, incluida una base ASCII seguida de una marca. Se conservan la acumulación original, el ancho completo de Skia, los saltos explícitos, los espacios indivisibles, el recorte por altura y la resta exacta del marcador. Sustituir el ancho final por una suma aproximada o cortar por unidades UTF-16 arriesgaría diferencias en los bordes.
4. Al expulsar se libera el blob y se recicla como máximo una matriz por longitud de una a 32 líneas y un intervalo. Se usan spans en la pila hasta 256 posiciones o 256 unidades de texto con marcador. Para tamaños mayores se reservan matrices administradas. En una variante inicial con reciclaje hasta ocho líneas y sin índice de grafemas compuestos, `long` aún asignaba 552 bytes por operación y `emoji` tardaba 6,51 µs de media en un proceso. Se descartó esa variante.
5. El trabajo mantiene la conversión de [texto a glifos de Skia](https://api.skia.org/classSkFont.html) y el orden previo. Las pruebas de árabe, hebreo y emoji cubren el ajuste, los grafemas y los píxeles del renderer existente. No certifican bidi completo, sustitución automática de fuentes, ligaduras ni emoji en color. Añadir [shaping con HarfBuzz](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.harfbuzz.skshaper.shape?view=skiasharp) cambiaría posiciones y requeriría una referencia visual nueva.

## Equivalencia y regresiones

- Se compararon medidas y píxeles Raster contra un renderer nuevo en 240 combinaciones por proceso, con cinco textos, anchos fraccionarios, dos alturas, espaciado positivo, negativo o nulo y escalas 100 %, 125 %, 150 % y 200 %. La huella acumulada de medidas y píxeles coincidió en los tres procesos iniciales y los tres finales. Depende del entorno de fuentes.
- [Ajuste](../tests/FluentWinUI.Smoke/Program.TextFitting.cs) prueba además 80 comparaciones de intervalos, expulsión de fuentes antes del dibujo, 1100 etiquetas distintas y una línea larga con espaciado. Redibujo y resize ya cacheado asignaron cero bytes en 256 pasos cada uno. Los 256 anchos nuevos asignaron 32824 bytes.
- En una ronda independiente, `FLUENT_VERIFY_UPDATES=1` comparó byte a byte cuatro cuadros M5 por backend con un redibujo completo en el mismo dispositivo, ocho en total. [M3](UPDATES.md) pasó otras 16 comparaciones. Estas rondas se excluyeron de las tablas. XAML se valida por texto y geometría.
- Pasaron Smoke completo y las huellas de [M1 y M2](RESULTS.md#layout-m1-y-m2) y [M4](IMAGES.md). En el control de una ronda por versión, la CPU GPU en ms pasó de 531,25 a 562,50 para M3 fijo, de 234,375 a 187,50 para M3 variable y de 531,25 a 546,875 para M4. Una ronda sirve como control funcional y no permite concluir una tendencia.
- Pasó el recorrido comparativo de 720 posiciones en los tres motores. Las sondas nativas de editor con intercambio de backend, movimiento, suspensión y scroll pasaron en Raster y GPU. La compilación normal Release x64 terminó sin errores, con una advertencia IL2104 de recorte en SkiaSharp.Views.WinUI.Native.Projection.

```text
M5 trace=6089494DFA6AABFBDBABB2AAF37F571F8EEC6A93CEB080AF93460767FA31DA04
```

## Protocolo y reproducción

[TextScenario](../tests/FluentWinUI.WinUI.Smoke/TextScenario.cs) construye 12 filas de dos celdas de 336 × 44 DIPs en un cliente de 720 × 576. Usa Segoe UI 15, elipsis, una línea a la izquierda y ajuste a dos a la derecha. Se generan las mismas 3384 cadenas antes de medir, incluidas las de primera carga y calentamiento. XAML utiliza Canvas y TextBlock. Fluent utiliza pilas, etiquetas y perfil Performance. Los motores tienen métricas y capacidades tipográficas distintas. La comparación mide la misma tarea funcional con los mismos datos y restricciones.

Cada paso solicita 24 cambios. CompositionTarget.Rendering verifica el texto y el tamaño de las 24 celdas y, en Fluent, un cuadro nuevo con el backend solicitado. En XAML se comprueba el espacio de layout y altura visible positiva. Se excluyó un piloto que exigía que la altura visual de TextBlock coincidiera exactamente con la de su celda y agotó el plazo. El P95 es la muestra 114 al ordenar los 120 intervalos desde la solicitud hasta el callback. La CPU incluye todos los hilos de la aplicación y el coste de las comprobaciones. XAML y Fluent esperan distintos números de milisegundos entre callbacks. El método no determina cuándo se presentó cada cambio en pantalla.

Base `88ac033` más los cambios locales anteriores de M4. Windows, SDK .NET 11.0.101, destino .NET 10, perfil Equilibrado, escala 125 %, Intel64 modelo 165, Intel UHD y GeForce GTX 1650 activas. Fluent GPU confirmó ANGLE D3D11 en la GTX 1650 con controlador 32.0.16.2140. No se fijó el adaptador de XAML. [Run-Updates.ps1](Run-Updates.ps1) rota el orden de los motores en procesos independientes. Los directorios temporales de la serie principal fueron `FluentText-8c65fdc4-5d74-4a8f-9a43-9315496bbd21` y `FluentText-1c5b5acb-0e13-4f63-a534-c983d1f95791`.

Desde la raíz en PowerShell, con escritorio activo y sin mover el puntero sobre la prueba, ejecutar el host en sesiones dedicadas. El script escribe las rutas de los JSON originales.

```powershell
.\benchmarks\Run-Updates.ps1 -Text -Rounds 3
$env:FLUENT_VERIFY_UPDATES = '1'
try {
    .\benchmarks\Run-Updates.ps1 -Text -Rounds 1
    .\benchmarks\Run-Updates.ps1 -Rounds 1
} finally { Remove-Item Env:FLUENT_VERIFY_UPDATES }
```

Para el motor aislado, abrir otra sesión de PowerShell. Comparar las huellas antes de interpretar tiempos.

```powershell
$p = 'tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj'
dotnet run --project $p -c Release -- --benchmark
$previous = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    foreach ($round in 1..3) {
        dotnet run --project $p -c Release --no-build -- --benchmark-text
        if ($LASTEXITCODE) { throw "Falló la ronda $round" }
    }
} finally { $env:DOTNET_TieredCompilation = $previous }
```

Para repetir la comprobación alternada, compilar la misma sonda con la versión inicial y final de SkiaRenderer.Text.cs en salidas separadas. Usar procesos nuevos, con XAML en el centro de cada ronda. El orden fue Raster A/B y GPU B/A, Raster B/A y GPU A/B, GPU B/A y Raster A/B, GPU A/B y Raster B/A. Comparar siempre la misma escala, adaptador y cantidad de cajas pintadas.
