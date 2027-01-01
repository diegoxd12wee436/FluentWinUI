# R8 — Benchmark pareado y descarte de gradientes invisibles (Windows)

Base: main c2cf1a32073f846d7fdb641c62340445f002bf47. Medición en Windows a 125% DPI, monitor de 120 Hz, GPU seleccionada ANGLE/NVIDIA GTX 1650. Cada ejecución fue un proceso nuevo, se rotó el orden XAML/Raster/GPU y se verificaron los criterios de cada sonda. No se cambió la escala, el contenido o el adaptador para mejorar un resultado.

## Referencia del motor sin el cambio R8

CPU total de proceso en ms (medianas, menor es mejor); RAM es compromiso privado del proceso, no memoria privada residente, dedicada GPU ni VRAM:

| Escenario | Rondas | CPU XAML / Raster / GPU | Ventaja Raster / GPU frente a XAML | p95 de pasos XAML / Raster / GPU (ms) | Pico privado XAML / Raster / GPU (MiB) |
|---|---:|---|---|---|---|
| Scroll, 100.000 filas, 720 posiciones, viewport 480×400 DIP | 5 | 2640,63 / 2500 / 1640,63 | 1,06× / 1,61× | 8,45 / 8,48 / 8,46 | 38,49 / 46,00 / 119,44 |
| Texto, 24 etiquetas nuevas ×120 | 3 | 2031,25 / 906,25 / 906,25 | 2,24× / 2,24× | 19,29 / 8,44 / 8,48 | 68,25 / 47,42 / 136,45 |
| Imágenes y sombras, cambio de opacidad ×120 | 3 | 328,13 / 703,13 / 609,38 | 0,47× / 0,54× | 8,41 / 8,40 / 8,43 | 41,12 / 46,27 / 126,23 |

33 ejecuciones válidas. En scroll se contabilizaron 53 filas realizadas de XAML y 13 de Fluent; se igualó viewport, contenido e índices, no la rasterización exacta entre motores. El wall fue de aproximadamente 6 segundos para todos (sincronización). La CPU de dibujo propia no basta para explicar la diferencia: en scroll GPU se observaron medianas de 31,66 ms Arrange, 76,70 Draw y 302,58 Submit+Swap sumados en todo el tramo; Raster 39,88 Arrange y 274,64 Draw. Son contadores de tiempo de reloj, **no** una descomposición de CPU total. Pico cache Skia GPU en scroll: 3.727.104 bytes; excluye recursos WDDM y del controlador. No confundir con el pico de RAM.

Texto fue más rápido en el flujo comparado; imágenes/sombras fue más costoso, incluso con p95 parecido por la sincronización. No se demostró 5× universal. El siguiente cuello para investigar es la ruta de composición/presentación y actualización de regiones de UI con imagen/sombra, medir Present/ETW con instrumentación separada antes de tocarla. No reducir calidad, cambiar resolución o forzar otro adaptador.

## Mejora elegida

La receta lineal de dos colores ya tiene caché nativa de 32 shaders. A diferencia del gradiente multipunto, creaba/consultaba shaders aunque su rectángulo estuviera enteramente fuera del clip. Se añade únicamente `canvas.QuickReject(rect)` antes de consultar el caché; el límite, el algoritmo existente, la API, las sombras, el DPI, la entrada y las reglas de composición no se modifican.

Prueba 384 comparaciones raster exactas warm/cold y exactamente los mismos hashes antes/después en 100%, 125%, 150% y 200%; incluye clip fraccionario, cambio de estado, rotaciones/proyección y esquinas asimétricas. La prueba de propiedad comprueba capacidad de 32, no insertar un shader cuando la figura está totalmente recortada y liberar el shader real al disponer el renderer.

Cinco parejas alternadas de un único escenario al 125%, 360 dibujos por muestra, mismo ejecutable de prueba y mismas dependencias salvo Skia.dll/pdb:
- Clip: 783.360 → 0 bytes administrados del dibujo; mediana de cambios pareados wall −8,52%, p50 −16,32%, p95 −11,73%, p99 −5,52%.
- Churn visible: 783.360 → 783.360 bytes, p95 −4,49%, p99 −0,80%, wall −1,37%.
- Estático caliente: misma asignación despreciable (mediana 48 B), p95 +0,51%, p99 +3,84%, wall +1,62%.

El prototipo alternativo LRU de 32 slots redujo 50% las asignaciones en churn y también mantuvo píxeles. Sin embargo, su primer conjunto amplio mostró p95 de churn al 125% +31,5%; en el control aislado p95 mejoró pero p99 quedó alrededor de +5%. No hay evidencia suficientemente consistente para adoptarlo. Se conserva fuera de la rama real y se documentan ambas series. La mejora aceptada **no** incluye LRU ni promete reducir 783.360 bytes de RAM residente: son bytes administrados asignados durante 360 dibujos del caso, no retención.

## Reproducir

```powershell
dotnet run --project tests/FluentWinUI.GradientCache.Tests -c Release
dotnet run --project tests/FluentWinUI.GradientCache.Tests -c Release -- oracle
dotnet run --project tests/FluentWinUI.GradientCache.Tests -c Release -- bench
.\benchmarks\Run-Comparison.ps1 -Rounds 5
.\benchmarks\Run-Updates.ps1 -Text -NoBuild -Rounds 3
.\benchmarks\Run-Updates.ps1 -Images -NoBuild -Rounds 3
```

El modo bench de gradientes prepara las escenas fuera del intervalo medido y no mide GPU ni presentación. La prueba A/B estricta externa se hizo con el mismo runtime y archivo de fixture, intercambiando sólo la implementación de Skia. El runner global ejecuta la prueba de regresión, no impone un tiempo absoluto sensible a carga del equipo. No se publican binarios ni raw logs en Git.

## Última etapa: NuGet

Core + Skia + Hosting.WinUI ya tienen pack local y consumidor PackageReference validado. Los cuatro proyectos de presets y adaptadores de texto/WinUI todavía tienen IsPackable=false. Antes de una publicación, definir licencia con el titular (no existe LICENSE en main), metadatos/versionado/README, dependencias mínimas y paquetes opcionales sin cargar módulos innecesarios; comprobar consumidores limpios que elijan Core, Host, Presets.WinUI o TextPresets.WinUI. Probar native assets por RID, ejecución física WinUI en Release/Debug empaquetado y sin empaquetar, permisos/accesibilidad, CLI y Visual Studio, trimming y Hot Reload como puertas distintas. No anunciar una licencia ni publicar externamente hasta autorización.

## Validación Windows posterior al cambio

Smoke completo y prueba nueva de gradientes pasaron. El MSBuild instalado de Visual Studio 18 compiló Release x64 sin empaquetar (host de pruebas) y en configuración MSIX (sin generar/registrar paquete), además de Atlas.slnx x64 Release. La sonda nativa Motion Raster no terminó con éxito: agotó la espera de animación visible. Se constató la sesión de trabajo de otro proyecto abierta; no se activaron otras ventanas para repetirla. No se certificó Motion GPU ni F5 en este ciclo; tampoco se atribuye la espera al cambio de shader sin un control con las mismas condiciones de visibilidad. El baseline original sí ejecutó las 33 muestras reales. El parche no afecta el reloj ni reduce calidad.
