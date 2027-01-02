# Atlas de imágenes y marcos NineSlice

Un atlas es una sola imagen que contiene varias piezas (iconos, marcos, sprites).
NineSlice protege las esquinas de un marco cuando cambia el tamaño del elemento.
Son parte del mismo sistema de imágenes, disponibles en cualquier Panel o Image:

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

// Una pieza de 32 × 32 píxeles en la posición (64, 16) del atlas.
var insignia = Image("Assets/ui.png")
    .Atlas(64, 16, 32, 32)
    .Size(48);

// Un marco: toma un fragmento del atlas, conservando sus bordes.
var tarjeta = Panel("marco")
    .Size(280, 120)
    .Image("Assets/ui.png")
    .Atlas(128, 0, 96, 64)
    .NineSlice(12)
    .Child(Text("Inventario").Center());
```

- `Atlas(x, y, width, height)`: rectángulo en píxeles originales (origen arriba a la izquierda). Respeta el ajuste Cover/Contain/Stretch de Image, no el tamaño decodificado de una miniatura.
- `NineSlice(border)`: conserva el contorno de la fuente y estira el centro. Con `NineSlice(left, top, right, bottom)` puedes elegir cada borde. No necesitas poner `.Atlas()` cuando el marco ocupa toda la imagen.
- Los bordes se expresan en píxeles de la fuente. La densidad predeterminada es 1 píxel fuente por DIP: `.NineSlice(24, pixelsPerDip: 2)` crea un marco lógico de 12 DIP con un archivo @2x. NineSlice llena el elemento; no utiliza Cover/Contain en ese caso.
- Si el elemento queda pequeño, los bordes se reducen con un factor **común a ambos ejes** para que las esquinas no pierdan sus proporciones. El centro puede desaparecer. El marco no reserva padding para el texto automáticamente; si lo necesitas, usa el Padding habitual.
- Los filtros de imagen usan las mismas muestras bilineales que el motor. Las muestras se limitan al fragmento fuente, sin copiar una textura por sprite. El mismo atlas original se reutiliza aunque cambien tamaños, DPI o regiones.
- Para estos efectos la fuente debe ser raster local, con orientación normal, como máximo 4096 píxeles por eje y 32 MiB de RGBA decodificado. No se redimensiona para poder mantener índices exactos. Comparte el presupuesto total de 32 MiB de imágenes del renderer; las imágenes más antiguas pueden expulsarse. Espacio de 32 MiB no equivale a tope de memoria total del proceso o GPU.
- Una región fuera del archivo, bordes cuya suma no deje centro en la imagen, SVG, EXIF rotado, archivo ausente o fuente fuera de ese límite no pintan la imagen. El resto del elemento sigue visible. Los argumentos negativos, dimensiones cero y densidad inválida se rechazan de inmediato. Usar un archivo como imagen normal sigue permitido si el decodificador estándar lo admite.
- `InvalidateImage(path)` del host o renderer permite refrescar el archivo incluyendo todos sus sprites, marcos y errores previos. Llamar a `.Image(newPath)` reinicia la región y los bordes.
- Los clips, opacidad, radio de borde y transformaciones 2.5D habituales siguen aplicándose. El hit-testing continúa siendo el del elemento, no el alfa del sprite. No es un lector automático de la metadata Android .9.png ni un parser de atlas JSON; usa las coordenadas y bordes declarados en C#.
