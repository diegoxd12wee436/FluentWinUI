# Grillas que se adaptan al ancho

Para una docena de tarjetas normales, el motor ya tenía AutoGrid. Ahora también puedes crearla directamente desde Fluent:

```csharp
using static FluentWinUI.Core.Fluent;

var panel = AutoGrid("cards", 160, 12,
    Card("a").Text("Diseño"),
    Card("b").Text("Código"),
    Card("c").Text("Pruebas"));
```

Para miles de elementos, una grilla virtualizada:

```csharp
var galeria = VirtualGrid("galeria", 100_000, minTileWidth: 120,
    tileHeight: 72, createItem: i => Button($"Elemento {i}", id: $"tile-{i}"), gap: 10)
    .Height(380);
```

El número de columnas cambia con el ancho restante después del padding. Cada columna ocupa la misma fracción del ancho, con un mínimo de 120 DIP mientras quepa; una sola columna se encoge si la ventana mide menos. La separación se aplica en ambas direcciones. La fila final conserva las mismas columnas; sus celdas vacías no se convierten en tarjetas ni estiran las otras. Pon MaxWidth en un hijo si quieres limitar su tamaño visual dentro de la celda.

La grilla virtualizada fija la altura de cada slot. Construye sólo las filas visibles y una fila adicional por lado. Al desplazar se descartan las celdas que salen de esa ventana. Usa IDs únicos en la fábrica. No construye 100.000 controles de inicio y no ejecuta tareas al estar quieta. El viewport es vertical; puedes anidarlo con otros contenedores scroll.

Si los datos cambian de orden, usa claves estables:

```csharp
var inventario = GridItems("inventario", articulos,
    articulo => Card().Text(articulo.Nombre),
    minTileWidth: 100, tileHeight: 90, key: articulo => articulo.Id, gap: 8);
```

Esta variante conserva una instantánea de los datos y un mapa de claves para reconciliar identidad; no materializa las UI de todos los elementos. Usa VirtualGrid con conteo y acceso por índice para evitar además esa instantánea.

Al cambiar el número de columnas, conserva el primer elemento lógico de la fila visible al inicio del viewport y la fracción desplazada dentro de esa fila cuando sea posible. El foco retenido tiene prioridad para seguir a la vista; el final del contenido limita el offset y al cambiar las columnas el elemento puede pasar a otra posición horizontal. En GridItems se usa la clave del primer elemento realizado para mantener el ancla al reordenar. Si se elimina esa clave, se usa el índice restante. Las teclas de flecha navegan por las celdas visibles y otros controles; Tab y Re Pág/Av Pág siguen el sistema de foco/desplazamiento común.

No se aceptan alturas o mínimos virtuales menores que un DIP, ni números no finitos. Para evitar que un rectángulo artificialmente gigantesco y tiles subpíxel creen millones de controles se rechazan viewports que podrían necesitar más de 32.768 tiles simultáneos. Aumenta el tamaño mínimo o limita el viewport. Esto no restringe el número de datos lógicos (admite hasta Int32.MaxValue) ni el alcance del desplazamiento.
