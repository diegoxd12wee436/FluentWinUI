# Máscara alpha de imagen + efectos GPU declarativos (C#)

Carga una imagen PNG pequeña una sola vez, conserva la máscara, reutilízala:

```csharp
using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;

var silhouette = ImageMask.Load("silhouette.png", hitThreshold: 128);
var card = Overlay(
    Panel().Size(240, 130).Bg("#233A53")
        .AuroraWaves("#A06CD8D0", spacing: 48, speed: 16),
    Text("AURORA", 28, TextWeight.Bold, "#E8F8E8").Center()
).Size(240, 130).Mask(silhouette);
```

También puedes crear una máscara desde los bytes de alpha ya disponibles:

```csharp
var mask = GroupMask.Alpha(2, 2, new byte[] { 0, 255, 128, 64 });
Panel().Size(140).Bg("#D9BA80").Mask(mask);
```

- Alpha 0 = transparente; 255 = opaco. La imagen se ajusta al rectángulo de layout del dueño
  y a su proyección, con muestreo **nearest**. La máscara recorta al dueño y sus descendientes.
  La composición usa DstIn sobre una capa privada, antes de aplicar el filtro/mezcla del grupo.
- El umbral de entrada es 1–255 (1 por defecto). Alpha inferior al valor puede verse
  débilmente, pero no recibe clics/foco. La interacción sigue las muestras de la imagen,
  no un AABB aproximado. No promete hit-test de los píxeles creados por un blur posterior.
- Límite por máscara: 1–256 píxeles por lado, 4.096 runs horizontales en el umbral.
  El cargador verifica el PNG (≤2 MiB de archivo) antes de decodificar su alpha.
  Sin lectura de GPU ni decodificación por fotograma. No es un editor de máscaras de resolución ilimitada.
- El motor conserva el límite de 4.194.304 píxeles de capa acumulados, incluidos grupos
  anidados y los filtros ya existentes. Si no cabe la composición suave, usa el recorte binario
  del mismo umbral: Entrada y visibilidad de las regiones admitidas siguen ese criterio.
  `AlphaMaskFallbacks` indica cuántas capas tomaron esta variante.
  Una composición con editor nativo mantiene el fallback de grupos existente, sin fingir
  que WinUI recorta su editor externo. La transición por ID continúa con el fallback de grupos.
- La caché conserva hasta ocho imágenes (alpha, máximo 64 KiB de muestras cada una),
  más copias de datos originales/recursos nativos y hasta cuatro paths binarios.
  No es el total de RAM/VRAM. Se libera al ocultar el host, cuando un cuadro no usa máscaras o al
  disponer el renderer. Los hosts con dos escenas comparten la vida de la caché.

## Efectos adicionales

```csharp
Panel().Bg("#182938").AuroraWaves("#996DDDD0", spacing: 48, speed: 16);
Panel().Bg("#182938").LightSweep("#95ECCB91", spacing: 64, speed: 24);
Panel().Bg("#182938").Particles("#A0C7E8FF", spacing: 32, speed: 12);
```

Ondas de luz y barrido diagonal analíticos. Decoraciones del fondo, no deformación
de imágenes, texto ni contenido detrás. El último preset sustituye el anterior en el
mismo elemento. Utilizan el reloj, el límite **conjunto** de cuatro capas y cuatro shaders/colores,
1.048.576 píxeles visibles por capa y 2.097.152 por cuadro del host. Spacing y speed tienen
el mismo significado, rango y fallback que las partículas R16. Los diagnósticos públicos
con nombre Particle cuentan ahora toda esa familia de efectos. Sin uniformes que cambien,
compilación de SkSL por cuadro, texturas dinámicas, ni simulación de CPU.

Raster, software-host, ahorro, preferencia de movimiento reducido, alto contraste,
área demasiado grande o shader no disponible: fondo normal sin decoración ni reloj del efecto.
Modo auto hardware intenta el backend existente cuando el efecto es visible; sólo el host
autorizado habilita la ejecución. Velocidad cero es estática. La máscara alpha, al ser necesaria
para la geometría de interacción, **sí** se mantiene en raster.

Pruebas offline: `dotnet run -c Release --project tests/FluentWinUI.AlphaFx.Tests -- --gl ./evidence`.
Omite `--gl` para raster. GLES en Mesa software verifica la ruta de shader, no GPU física
ni VRAM/FPS de Windows.
