# Una galería horizontal en C#

Un contenedor normal puede desplazar el contenido en un eje. Su ancho visible no limita el ancho de las tarjetas:

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

var scroll = new ScrollPosition();
var galeria = HStack("portadas", 12,
    Image("aurora.png").Size(200, 120),
    Image("nexus.png").Size(200, 120),
    Image("orbita.png").Size(200, 120))
    .Width(320).Scroll(ScrollAxis.Horizontal, scroll);

var avance = ProgressBar("avance", () => scroll.Progress).Bind(scroll);
var halo = Panel().Size(32).Translate(() => (scroll.Progress * 60, 0d)).Bind(scroll);
var vista = VStack(galeria, avance, halo);
```

`Progress` va de 0 a 1; vale 0 si todo cabe. Es de solo lectura. `.Bind(scroll)` enlaza también efectos de pintura o indicadores que vivan en otro árbol de la misma UI. Se actualiza cuando cambia el desplazamiento o el tamaño del viewport; no enciende un reloj. La traslación del ejemplo es decorativa: el hit testing de `.Translate()` sigue usando los límites del layout. Emplea un `ScrollPosition` por contenedor si quieres observarlo o conservar la posición entre composiciones.

En Windows, desplaza con la rueda horizontal, **Mayús + rueda**, arrastre táctil o el indicador inferior. La rueda normal sigue desplazando la página vertical exterior. Con el foco en el contenedor horizontal usa ←/→, Inicio/Fin o Re Pág/Av Pág. Un formulario o slider conserva sus propias teclas. Si lo anidas, el gesto puede continuar en un ancestro del mismo eje al llegar al límite. Las listas virtualizadas siguen siendo verticales; el nuevo contenedor horizontal organiza hijos ordinarios, no materializa elementos de forma virtual.
