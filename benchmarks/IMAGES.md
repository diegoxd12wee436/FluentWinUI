# M4 · Tarjetas PNG y SVG, sombras y fondos

**El mejor cociente final de CPU frente a XAML fue 0,95× en GPU.** En esta galería XAML usó menos CPU que ambos backends de Fluent. La optimización más clara está en el dibujo Raster, que pasó de 736,13 a 204,55 ms para los 120 cambios. Su CPU total bajó un 28,8 %. Las pruebas de actualización de texto de M3 miden otra carga.

## Comparación del host en Release

Las dos primeras columnas numéricas muestran antes → después en ms. La primera galería mide tiempo de reloj. La CPU suma los hilos del proceso durante 120 cambios de opacidad en caliente. La mejora propia divide CPU inicial por CPU final. El cociente frente a XAML divide la CPU final de XAML por la de cada motor. Un valor superior a uno favorece a Fluent. El P95 es por cambio y el reloj final cubre los 120.

| Motor | Primera galería | CPU en caliente | Mejora propia | Frente a XAML | P95 final | Reloj final |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 309,10 → 342,05 | 953,125 → 843,750 | control | 1,00× | 10,70 | 1051,33 |
| Raster | 447,57 → 510,98 | 1625,000 → 1156,250 | 1,41× | 0,73× | 10,31 | 1032,98 |
| GPU | 503,48 → 392,90 | 953,125 → 890,625 | 1,07× | 0,95× | 25,39 | 2029,90 |

**Distancia a 10×.** Con 843,75 ms de XAML, la meta es 84,375 ms de CPU. Faltaría reducir un 90,5 % la CPU actual de GPU y un 92,7 % la de Raster. GPU tardó casi el doble de tiempo de reloj que XAML en los 120 cambios. La nueva ruta Raster empleó más tiempo en la primera galería. El control XAML también varió entre bloques. La bajada del 6,6 % de CPU en GPU está dentro de la dispersión observada y su dibujo interno tardó algo más.

### Coste y memoria

| Motor | Pico privado antes → después (MiB) | Aumento privado final al cargar (MiB) | Bytes UI antes → después | Dibujo antes → después (ms) | Cajas por cambio antes → después |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 40,97 → 41,14 | 8,23 | 74112 → 74880 | n/d | n/d |
| Raster | 45,11 → 46,43 | 5,46 | 328680 → 83912 | 736,13 → 204,55 | 25 → 12 |
| GPU | 123,76 → 124,34 | 11,89 | 102448 → 102448 | 66,06 → 70,49 | 25 → 25 |

Ambos backends reportaron 2 278 400 bytes de píxeles para las 20 imágenes en cada proceso de la comparación. La métrica de dibujo abarca el trabajo del host dentro de PaintScene, incluida la copia de superficie si se utiliza. Excluye presentación y trabajo GPU asíncrono. Las cajas incluyen los contenedores. Los bytes UI son asignaciones administradas en caliente.

### CPU por ronda en ms

| Motor | Antes | Variante con regiones en GPU | Final |
| --- | --- | --- | --- |
| XAML | 1234,375 / 578,125 / 953,125 | 703,125 / 953,125 / 937,500 | 796,875 / 984,375 / 843,750 |
| Raster | 1625,000 / 1562,500 / 1640,625 | 1343,750 / 1375,000 / 1203,125 | 1390,625 / 1156,250 / 1078,125 |
| GPU | 1312,500 / 890,625 / 953,125 | 1421,875 / 1171,875 / 1171,875 | 890,625 / 921,875 / 812,500 |

Carpetas temporales de los JSON originales, por orden de ejecución.

- `FluentImages-a2cfb47a-d8a9-47b7-b40f-b524cca81306`
- `FluentImages-b08772b9-6626-4a55-855e-cbfebcae6f63`
- `FluentImages-7bd59667-f3a6-4fa0-a55d-e4002399e27a`

## Prueba aislada de Raster

Mediana de tres procesos por versión, Release con compilación escalonada desactivada. El tiempo es la media en milisegundos por dibujo dentro de cada fase. Los bytes corresponden al total administrado del hilo en esa fase. El cociente es tiempo antes dividido por tiempo después.

| Fase | Antes | Después | Cociente | Bytes de la fase |
| --- | ---: | ---: | ---: | ---: |
| Primer dibujo 100 % | 922,720 | 1028,648 | 0,90× | 604304 → 608672 |
| Cambio a 125 % | 49,457 | 37,332 | 1,32× | 455792 → 39640 |
| Cambio a 150 % | 10,823 | 9,469 | 1,14× | 1784 → 1784 |
| Cambio a 200 % | 76,274 | 35,347 | 2,16× | 444472 → 35208 |
| Vuelta a 100 % | 4,721 | 4,097 | 1,15× | 0 → 0 |
| Dibujo completo caliente | 4,993 | 5,756 | 0,87× | 0 → 0 |
| Cambio de opacidad | 7,047 | 5,158 | 1,37× | 136 → 1736 |
| Presión de caché | 8,393 | 6,905 | 1,22× | 880904 → 48232 |
| Vuelta a la galería | 45,275 | 18,676 | 2,42× | 442160 → 27360 |
| Acrylic fijo | 0,093 | 0,092 | 1,01× | 0 → 0 |
| Acrylic móvil | 1,998 | 1,804 | 1,11× | 0 → 0 |

El [benchmark](../tests/FluentWinUI.Smoke/Program.ImageBenchmarks.cs) pinta una vez por cambio de escala en una superficie de 1 344 × 800. Después de ocho cuadros de calentamiento ejecuta 60 dibujos completos y 60 cambios de opacidad con destino descartable. La presión de caché recorre dos veces los 20 recursos a 960 × 640 DIPs. Al volver a la galería se mide una sola llamada. El acrylic de 240 × 144 DIPs con radio de blur 12 se prueba en otra superficie de 320 × 210 durante 80 cuadros por fondo.

El tiempo de vuelta a la galería mejoró 2,42× y el cambio al 200 % mejoró 2,16×. El coste fue más memoria cuando se usan varias resoluciones. Tras el cambio a 200 %, los píxeles retenidos subieron de 7 782 400 a 20 039 680 bytes. Bajo presión, el máximo observado al terminar cada paso fue 33 547 776 bytes en ambas versiones, dentro de 32 MiB. El contador de sombras fue de 501 368 bytes al terminar la fase de opacidad. Estos límites de caché no incluyen búferes temporales durante una decodificación.

Las medianas del primer dibujo y del dibujo completo en caliente empeoraron. El primero varió entre 889 y 1 077 ms antes y entre 746 y 1 093 ms después. La prueba en caliente varió entre 4,78 y 6,12 ms antes y entre 3,76 y 5,93 ms después. No se demostró una mejora general al abrir imágenes. El camino de opacidad incluye la inicialización de la superficie retenida.

Las seis ejecuciones dieron la misma huella SHA-256 de los píxeles del último cuadro de cada fase, incluidos todos los cambios de escala.

```text
E2CE2C42DF99A3C48EE36A2027BAC0D60597165845A9BBC2C869F34ED5D12243
```

## Qué cambió en el motor

- [Imágenes](../FluentWinUI.Skia/SkiaRenderer.Images.cs). La caché de píxeles conserva el límite de 32 MiB y 256 entradas. Si se pide otra resolución de un PNG que Skia decodifica entero, se puede guardar el original de hasta 1 280 KiB cuando cabe sin expulsar miniaturas. Así, en cambios posteriores se escala desde el original. Los originales también participan en la expulsión por uso reciente. Los PNG grandes siguen el camino normal.
- Se reutiliza la representación de SVG por ruta, tamaño de archivo y fecha de escritura para generar nuevas resoluciones. Hay hasta 16 entradas y 2 MiB de peso estimado entre archivo y SKPicture. La estimación excluye otros objetos del parser y no limita toda la RAM. Las imágenes rasterizadas ya presentes siguen identificadas por ruta y resolución. Para sustituir un recurso en caliente, usar una ruta nueva.
- [Sombras](../FluentWinUI.Skia/SkiaRenderer.Shadows.cs) y [regiones](../FluentWinUI.Skia/SkiaRenderer.Updates.cs). Raster incluye el alcance de la sombra de cada hoja móvil y los vecinos que proyectan sombra sobre el área borrada. Una imagen con opacidad conserva el origen de la capa para evitar errores de redondeo. Las sombras de grupos, el cambio de elevación al pasar el puntero y las redistribuciones que mueven sombras requieren el camino completo.
- [Backdrop](../FluentWinUI.Skia/SkiaRenderer.Backdrop.cs). Si el fondo cambia antes de poder usar una captura anterior, se omiten las capturas durante tres cuadros. Skia sigue aplicando el filtro en cada cuadro. Solo se reutiliza una imagen cuando la entrada coincide byte a byte. Las filas contiguas se comparan de una vez.

### Decisión para GPU

También se probó repintado parcial en GPU con sombras. En esa variante se pintaron 12 de 25 cajas por cambio. La mediana de CPU ascendió a 1 171,875 ms frente a 953,125 ms inicialmente. El tiempo dentro del dibujo pasó de 66,058 a 68,442 ms por 120 cambios y el contador de caché de Skia en GPU pasó de 6 227 256 a 7 907 256 bytes. El control XAML de ese bloque consumió 937,500 ms. Al no observar ahorro de dibujo y necesitar una superficie extra, el motor usa dibujo directo en GPU para escenas con sombras. Las escenas sin sombras conservan la ruta de M3 cuando son compatibles.

### Comprobaciones

[Program.Images.cs](../tests/FluentWinUI.Smoke/Program.Images.cs) compara píxeles Raster de 25 cuadros con cinco opacidades en una secuencia de escalas de 125 %, 100 %, 150 %, 200 % y vuelta al 125 %. Cubre además cancelación previa, precarga concurrente y archivos ausentes. La suite general cubre ajustes de imagen, recortes redondeados, expulsión de sombras y equivalencia de fondos con y sin reutilización.

## Protocolo y límites

[Run-Updates.ps1](Run-Updates.ps1) con `-Images` inicia un proceso Release x64 sin empaquetar por motor y ronda. Rota el orden de inicio. Se hicieron tres rondas antes de los cambios y tres después en la misma GeForce GTX 1650 mediante ANGLE D3D11 al 125 %. Cada mediana corresponde a una columna y a tres procesos. Los bloques se ejecutaron en momentos distintos. Conviene mirar la dispersión y el control XAML antes de interpretar diferencias pequeñas.

[ImageScenario](../tests/FluentWinUI.WinUI.Smoke/ImageScenario.cs) usa los mismos [recursos de prueba](../tests/FluentWinUI.Smoke/Program.ImageBenchmarks.cs) en los tres motores. Se crean en una carpeta temporal antes del cronómetro. La ventana y el backend de Fluent ya están iniciados. La galería de 672 × 400 DIPs contiene cuatro filas de cinco tarjetas de 112 × 76 DIPs. Cada archivo representa un fondo opaco con un círculo, en diez PNG y diez SVG distintos, todos de 672 × 456. No se vació la caché de archivos de Windows.

- La primera carga comienza al construir la galería y termina en el callback Rendering que observa todos los ImageOpened de XAML o un nuevo cuadro Fluent con la estructura y los píxeles de caché esperados. Incluye inicialización tardía del decodificador y del JIT. No mide el arranque de la aplicación.
- XAML usa Image con BitmapImage y SvgImageSource a resolución de destino y DropShadow de composición. Fluent usa ImageFile en modo Stretch, tamaños de caché por intervalos y sombra Skia. Difieren los filtros de sombra y el muestreo. La comparación es funcional. El acrylic se prueba por separado en Raster.
- Tras 20 cambios de calentamiento se alterna la opacidad de una tarjeta entre 50 % y 100 % durante 120 pasos. En cada Rendering se verifica el valor en XAML y el avance del contador de cuadros en Fluent. El reloj y el P95 incluyen espera de callbacks. La CPU suma todos los hilos del proceso. No se midieron presentación física, energía ni tiempo de GPU.
- El muestreo de memoria privada se hace antes de montar las tarjetas, con la galería lista y cada 30 cambios. Incluye memoria administrada y nativa del proceso. El tamaño de caché de Skia es solo un contador de recursos, no toda la VRAM. No se leen píxeles de GPU en esta prueba.

## Reproducir

Desde la raíz en PowerShell, con el escritorio activo, la misma escala y sin mover el puntero sobre la prueba, ejecutar en sesiones separadas para no heredar variables del host.

```powershell
.\benchmarks\Run-Updates.ps1 -Images -Rounds 3
```

Para medir la precarga de forma independiente, activar `$env:FLUENT_PRELOAD_IMAGES='1'` en una sesión nueva y ejecutar una ronda. El informe JSON cuenta la espera de preparación dentro de `firstMs`. El script muestra la carpeta de informes.

```powershell
$p = 'tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj'
dotnet run --project $p -c Release -- --benchmark
$env:DOTNET_TieredCompilation='0'
dotnet build $p -c Release
foreach ($i in 1..3) {
    dotnet run --project $p -c Release --no-build -- --benchmark-images
}
```

## Precarga opcional

En el hilo UI de una FluentPage o FluentWindow montada, antes de mostrar un recurso local, pasar las dimensiones de destino en DIPs. En SkiaRenderer se usan píxeles físicos. La precarga comparte las claves de ImageFile y permite dos decodificaciones simultáneas por renderer.

```csharp
bool lista = await PreloadImageAsync(ruta, 112, 76, ImageFit.Stretch, cancellationToken);
```

Si se cancela la espera, la llamada propaga la cancelación. Una decodificación nativa en curso puede terminar antes de descartar los píxeles. La precarga prepara CPU y no sube las texturas a GPU. Al descargar la superficie se libera la caché y se rechazan resultados tardíos.

En la ronda de control se midieron 472,9 ms de preparación y 573,9 ms totales en Raster, y 474,9 ms de preparación y 584,0 ms totales en GPU. Usar la precarga cuando pueda solaparse con otra tarea. No se la descontó para calcular la ventaja sobre XAML.

## Qué medir después

Separar el tiempo de espera en presentación del coste de dibujar y comprobar por qué 120 cambios en GPU necesitaron unos dos segundos. Repetir con fotografías y SVG complejos, comparar primera apertura con y sin preparación anticipada y comprobar el coste de conservar originales para usuarios que cambian de monitor. Las tarjetas con acrylic real de XAML y los materiales a pantalla completa siguen pendientes en 6A.10.
