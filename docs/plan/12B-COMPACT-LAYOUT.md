# 12B — Layout compacto

Implementación portátil del plan V2, encima del snapshot final verificado de FluentGoals + 42 cambios raíz/foco. La API nueva es opt-in. No se cambia el significado de VStack/HStack/Grow/Gap/Margin/HAlign/VAlign existentes.

## API

- `Distribute(Justify.Start|Center|End|Between|Around|Evenly)`: para stacks horizontales/verticales. Primero se reservan medidas preferidas o fijas, los gaps mínimos y márgenes; los hijos Grow consumen su parte de espacio hasta sus límites; sólo el excedente positivo se reparte. Oculto conserva espacio; colapsado no. Un único hijo en Between permanece al inicio. En vertical sin altura acotada (incluido contenido con scroll) no hay excedente que distribuir. En overflow horizontal se conservan los gaps mínimos y se limitan los slots por el ancho disponible, igual que en el stack previo.
- `Place(left:42, top:31)`, `Place(right:42, bottom:25)`: hijo de Overlay; las aristas son físicas, relativas al área de contenido (después del padding), en DIPs no negativos. Una arista toma tamaño fijo o preferido; las dos aristas opuestas estiran el eje sin dimensión fija. Stretch explícito con una arista también llena el resto del slot; si un máximo limita el tamaño, se mantiene esa única arista. Un eje sin Place conserva la configuración previa. Min/Max y viewport pueden limitar el tamaño; nunca se vuelve negativo. Dos aristas con Width/Height fijo, Margin no cero en el mismo eje, o alineación contradictoria producen diagnóstico. Place no es Translate y no modifica capas/perspectiva. Usarlo fuera de Overlay produce error de layout. Una variante responsive no-Overlay con un hijo Place siempre visible se rechaza durante la composición. Si ese hijo tiene VisibleWhen o visibilidad dinámica/binding, puede permanecer en el árbol siempre que colapse en toda variante no-Overlay; si no colapsa, se mantiene el diagnóstico de layout. UpdateText en un subárbol Place solicita un Arrange completo para preservar el slot padre.
- `FluentElement.Circle(diameter, color, id)` con fill string o ThemeColor, o sin fill. Círculo **hoja**, ratio 1:1: el menor slot/constraint limita ambos lados, sin aumentar sobre su diámetro. En VStack acotado se reduce al espacio restante después de filas previas, gaps y márgenes; el scroll vertical no acota su altura de contenido. Un SetSize/Width/Height o BorderRadius contradictorio produce diagnóstico; también min/max imposibles para un cuadrado. Use Overlay para colocar texto/hijos encima. Hit circular propio (también proyección inversa), sin cambiar hit rectangular de los Panel heredados; los clips ancestrales siguen activos.
- `Overlay(...)` factory canónica se integra fuera de este delta reutilizando Panel().Overlay().Child(...), sin nuevo pipeline.

Se difiere `SizeMode.Hug/Fill` como API general por eje: interactúa con Grow, grid, slots naturales, scroll no acotado y constraints. Place, Grow, Align y medidas existentes cubren estas decoraciones sin introducir una semántica parcialmente aplicada. Estabilizar el contrato y pruebas independientes antes de añadirla.

## Implementación

ElementLayout contiene Distribution, Placement y CircleDiameter; ValidateCompactLayout valida capturas. RenderScene reutiliza cálculos de tamaño preferido, SpaceAllocation, stack/overlay y painter existente. Las asignaciones para stacks >64 reutilizan ArrayPool (también legado); no se crea una escena o nodo extra por forma. Las esquinas existentes limitan el radio a la medida dibujada. Un círculo plano consulta la misma geometría de esquinas que las proyecciones ya consultaban.

## Reproducción

En la versión integrada, llamar a CheckCompactLayout() desde Main del Smoke. Ejecutar el proyecto Smoke Release completo con .NET 10 y paquetes existentes (sin cambiar frameworks o versiones). Las pruebas incluyen 6 distribuciones × 2 ejes, oculto/colapsado, Grow limitado, overflow, scroll ilimitado, un hijo/ninguno, layout legado, anchors y padding, conflictos, círculo/clip/hit 2D y profundidad, DPI 100/125/200%, paridad del raster retenido/completo y paridad visual GlassLab.

Los tests son portátiles (SkiaSharp Linux). No certifican Windows/GPU físicos. El informe de integración debe ejecutar también la suite WinUI y revisión del delta.
