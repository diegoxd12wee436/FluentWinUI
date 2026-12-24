# Consolidación del motor antes de M9

## Migración por componente

1. Conserva `Apply` para agregar contenido. Usa `Mount(raiz)` en una escena, página o ventana para sustituir el contenido completo y `Unmount()` para retirarlo. Mantén el estado de la aplicación fuera del árbol que reemplazas. La virtualización puede desmontar filas fuera del área visible.
2. Encadena tamaño, nombre accesible, estado y opciones de edición en el tipo devuelto por `FluentElement.TextBox`. El texto pertenece al editor nativo. Emplea `OnTextChanged` para actualizar el modelo.
3. Conserva `OnClick` para trabajo síncrono. Migra los manejadores que devuelven `Task` a `OnClickAsync`. Un control montado admite una operación a la vez. El observador recibe cambios de estado en el hilo de la vista. Muestra el error, permite reintentar y actualiza la vista cuando cambien sus valores. Al desmontar se solicita cancelación y se omiten avisos tardíos. La operación debe respetar el token para interrumpir su trabajo.
4. Separa una decoración del nodo que conserva nombre, foco, teclado y acción. Usa `VisualTemplate.Create` para cada instancia editable. `Layers` toma la instancia prestada. Tras retirar el último consumidor, desconecta el repintado y libera la instancia.

```csharp
var nombre = FluentElement.TextBox("nombre", "Nombre")
    .Size(260, 64).AutomationName("Nombre").Placeholder("Escribe tu nombre");

var guardar = FluentElement.Button("guardar").Text("Guardar")
    .Enabled(() => !string.IsNullOrWhiteSpace(nombre.Text))
    .OnClickAsync(ct => GuardarAsync(nombre.Text, ct), MostrarEstado);
```

En este fragmento, la aplicación aporta `Task GuardarAsync(string texto, CancellationToken ct)` y `void MostrarEstado(FluentAction accion)`. Lee `IsRunning`, `Status` y `Error` para decidir qué mostrar. No uses el mensaje bruto de una excepción como texto de interfaz.

## Edición y coste de dibujo

Una capa tiene clave única y un delegado de grabación. El lienzo prestado solo es válido durante la grabación. Define posiciones para reposo, puntero y pulsación. Las traslaciones usan unidades lógicas y el giro se expresa en grados. Reutiliza la grabación durante la animación.

```csharp
var plantilla = new VisualTemplate(new VisualLayer("marca", GrabarMarca));
var visual = plantilla.Create(100, 48);
visual.Changed += InvalidateDrawing;
var boton = FluentElement.Button("accion").Size(100, 48)
    .AutomationName("Aplicar").Layers(visual).OnClick(Aplicar);
Mount(boton);

visual.Edit(capas => capas.Replace(capas["marca"] with
{
    Hover = _ => new LayerPose(8, 0)
}));

// Al retirar este componente de la página
Unmount();
visual.Changed -= InvalidateDrawing;
visual.Dispose();
```

El ejemplo presupone una página con `void GrabarMarca(SKCanvas canvas, SKSize tamano)` y `void Aplicar()`. Realiza las ediciones en el hilo de la vista. Cada edición valida y vuelve a grabar el conjunto de capas antes de sustituirlo. Una excepción durante la grabación conserva el dibujo anterior. Las capas obligatorias se pueden reemplazar y reordenar. Usa `Required: false` para las que deban poder retirarse. La decoración queda recortada al control y carece de elementos de automatización propios.

## Diagnósticos al compilar

| Regla | Nivel | Acción |
| --- | --- | --- |
| FW0001 | Error | Corrige la constante fuera del intervalo admitido por la API. |
| FW0002 | Error | Devuelve la tarea con `OnClickAsync` y observa el estado. |
| FW0003 | Aviso | Revisa los objetos Skia que se crean en el dibujo repetido. Si los conservas, define su propietario y su liberación. |
| FW0004 | Sugerencia | Simplifica las dimensiones constantes consecutivas con `Size`. |

Los proyectos [de análisis](../../FluentWinUI.Analyzers/FluentAnalyzer.cs) y [de correcciones](../../FluentWinUI.CodeFixes/FluentCodeFix.cs) están separados del motor. El proyecto de la aplicación carga el analizador al compilar y reserva las correcciones para el entorno de diseño. La oferta depende de la forma concreta de la expresión y del editor. Las comprobaciones de ejecución siguen siendo necesarias para los valores dinámicos.

## Memoria y validación

La caché de imágenes mantiene el límite de 32 MiB. Tras la inactividad intenta bajar a 8 MiB respetando imágenes en uso y a 2 MiB al minimizar. Una imagen expulsada puede requerir otra decodificación. El host libera el temporizador y deshace las suscripciones de accesibilidad al descargar la superficie. Los formularios Raster compatibles emplean un mapa de bits persistente por superficie. Se conserva el camino alternativo para tamaños o búferes incompatibles.

Consulta el [mapa de mediciones](RENDIMIENTO.md), la [receta de reproducción](../../benchmarks/README.md) y las [limitaciones de M8](../../benchmarks/LIFECYCLE.md). Los ensayos de código, instrumentación adicional y registros de la máquina permanecen privados. No se ha establecido una aceleración general de 10× ni una reducción de código del 90 %.
