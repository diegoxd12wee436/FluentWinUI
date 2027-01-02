# Arrastrar y soltar en Fluent C#

Conecta una fuente y un destino con el mismo tipo de dato. La acción de destino es tu lógica normal de C#: mueve, inserta o intercambia datos y vuelve a montar la vista (o actualiza sus State).

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

var tareas = new List<string> { "Diseño", "Código", "Pruebas" };

FluentElement Tarjeta(int i) =>
    Panel($"tarea-{i}").Size(180, 48).Text(tareas[i])
        .DragSource(i, preview: tareas[i])
        .DropTarget<int>(origen =>
        {
            var tarea = tareas[origen];
            tareas.RemoveAt(origen);
            tareas.Insert(i, tarea);
            ActualizarVista(); // tu función para recomponer la lista
        }, accepts: origen => origen != i);
```

También sirve para datos propios: `.DragSource(archivo)` + `.DropTarget<Documento>(MoverDocumento)`. Para dos slots, el callback puede intercambiar sus contenidos en lugar de insertarlos. Las fuentes y destinos deben declarar el mismo tipo genérico de dato, sin strings de protocolos ni casts. Un toque corto sobre un botón conserva su clic; un arrastre reconocido lo consume. Los destinos anidados evalúan el más interno, no ejecutan varios callbacks.

- Solo el destino aceptado recibe el dato al soltar; el predicado se comprueba otra vez en el release.
- `preview:` es una etiqueta opcional, con color de aceptación, pintada sobre la UI sin interceptar el hit testing. No captura una textura de la tarjeta ni crea una ventana.
- `onCancel:` recibe una sola llamada si se reconoció el arrastre y luego fue rechazado, perdió captura o cambió la escena. No ejecuta el callback de destino. Si el predicado lanza una excepción se pierde la captura y se conserva el error original; si la cancelación también falla, ambos errores aparecen en AggregateException.
- Teclado: enfoca la fuente, pulsa Espacio, navega con Tab o flechas y pulsa Enter/Espacio en el destino; Escape cancela y devuelve el foco a la fuente si sigue disponible.
- Usa un pequeño handle para el gesto táctil dentro de una lista: el handle es el que arrastra; el resto de la lista conserva el desplazamiento. Rueda durante un arrastre conserva la fuente normal aunque quede fuera del viewport; al evaporarse una fila virtual, la interacción se cancela.
- `DragSource` no comparte el gesto con OnDrag, OnSwipe ni DragRotate. Ponlo en un wrapper normal (no dentro de un control o editor nativo). No es drag & drop entre aplicaciones o ventanas del sistema. El renderer no copia ni decide mutaciones del modelo de datos.
