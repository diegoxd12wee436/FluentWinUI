# FluentWinUI · Guía rápida de C#

1. Configura cada hijo antes de añadirlo. `Child` y `Apply` capturan su configuración.
2. Usa `Button("Guardar", Save)` para texto y acción. `Button("save")` solo fija el ID. Si la etiqueta cambia o se repite, indica `id:` estable. Para una casilla con valor inicial usa `UI.Checkbox("Avisos", isChecked: true)`.
3. Pasa métodos con nombre. Un clic puede devolver `Task`. Para cancelación usa `OnClickAsync`. Mantén síncronos `OnChange`, `OnSelect` y `OnKey`.
4. Actualiza `State<T>.Value` en el hilo de interfaz. Usa `Text(estado)`, `Visible(estado)` o `Carousel(estado)`. Si una función mezcla estados y campos ordinarios, añade `PollBindings()`.
5. Empieza con `VStack` o `HStack`. Usa `Gap` entre hijos, `Padding` dentro del contenedor y `BorderRadius` para las esquinas. Las medidas están en DIPs.

### Nombres preferidos al escribir código nuevo

| Para… | Usa | Alternativa compatible |
| --- | --- | --- |
| Crear un contenedor | `Panel("id")` | `Design("id")` |
| Pintar el fondo o el texto | `Background(color)` / `Color(color)` | `Bg(color)` / `TextColor(color)` |
| Redondear esquinas | `BorderRadius(12)` | `Round(12)` |
| Fijar el tamaño del texto | `Font(16)` | `FontSize(16)`; ambas conservan el peso previo |
| Envolver o abreviar texto | `Wrap()` / `Ellipsis()` | `WrapText()` / `TextEllipsis()` |
| Usar un estilo de botón conocido | `Accent()`, `Subtle()`, `Outline()`, `Danger()` | `UseButtonTheme(variant)` sigue siendo útil para elegir el estilo en ejecución |
| Repartir espacio por peso | `Grow(2)` | No es un alias de `FlowGrow(2)`: usa este último si el peso solo debe aplicarse en `Flow` |
| Ejecutar un método que devuelve `Task` | `OnClick(GuardarAsync)` | `OnClickAsync(GuardarAsync)` observa la misma tarea. Usa `OnClickAsync(GuardarCancelableAsync, Observar)` para recibir el token y observar el estado |

Los bloques forman un archivo con los mismos tres imports. Cada clase devuelve una vista. En una `FluentPage`, llama a `Mount(new Inicio().Build())` desde `Compose()`. Conserva la instancia como campo si quieres mantener su estado al recomponer.

## 1. Crear una vista

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

sealed class Inicio
{
    public FluentElement Build()
    {
        return VStack(Title("Biblioteca"), Text("Atlas", id: "libro"))
            .Gap(8).Padding(16);
    }
}
```

## 2. Cambiar el estado con un botón

```csharp
sealed class Ficha
{
    readonly State<string> estado = new("Pendiente");

    public FluentElement Build()
    {
        return VStack(
            Text(estado, id: "estado"),
            Button("Guardar", Guardar, id: "save").Accent().BorderRadius(12)
        ).Gap(12);
    }

    void Guardar() { estado.Value = "Guardado"; }
}
```

## 3. Personalizar un interruptor

`DayNight` muestra la luna al activar. `ToggleColors` define el cielo nocturno y el diurno. Puedes cambiar `sun`, `moon`, `clouds` y `stars`. El evento de este ejemplo cambia la etiqueta de estado.

```csharp
sealed class Lectura
{
    readonly State<string> modo = new("Día");

    public FluentElement Build()
    {
        return HStack(
            Toggle("night").Text("Modo nocturno").DayNight(moon: "#FFE4AB")
                .ToggleColors(on: "#302750", off: "#387EBB")
                .Width(240).OnChange(Cambiar),
            Text(modo, id: "modo")
        ).Gap(12).StackBelow(360);
    }

    void Cambiar(bool activo) { modo.Value = activo ? "Noche" : "Día"; }
}
```

## 4. Elegir una lista

`TextRows` captura etiquetas por posición. `TextList` lee por índice y reutiliza una plantilla. Usa `List` con claves únicas cuando el estado de la fila deba seguir al elemento al cambiar de orden.

```csharp
sealed class Catalogo
{
    readonly string[] libros = ["Atlas", "Bitácora", "Cuaderno"];

    public FluentElement Build()
    {
        return TextRows("libros", libros, 36).Height(72);
    }
}
```

## 5. Combinar controles y navegación

El carrusel y la etiqueta leen el mismo índice. La casilla controla la visibilidad. El borde animado pertenece al botón.

```csharp
sealed class Biblioteca
{
    readonly State<int> indice = new(0);
    readonly State<bool> mostrar = new(true);
    readonly string[] libros = ["Atlas", "Bitácora"];

    public FluentElement Build()
    {
        return VStack(
            Panel("covers").Height(80).Carousel(indice).Visible(mostrar)
                .Child(Title(libros[0]), Title(libros[1])),
            Text(Actual, id: "current"),
            Button("Siguiente", Siguiente).Height(44).BorderRadius(16)
                .ConicBorder(2, Motion.Loop(0, 360, 3),
                    ("#64F9D5", 0), ("#9982FF", .5), ("#64F9D5", 1)),
            UI.Checkbox("Ver portada", id: "details", isChecked: true)
                .OnChange(Mostrar),
            Checkbox("Acepto"),
            ValueSlider("progress", 35)
        ).Gap(8).Padding(16);
    }

    string Actual() { return libros[indice.Value]; }
    void Siguiente() { indice.Value = (indice.Value + 1) % libros.Length; }
    void Mostrar(bool? valor) { mostrar.Value = valor == true; }
}
```

Ejecuta `pwsh -NoProfile -File tests/Check-FluentApi.ps1` desde la raíz para compilar y montar las cinco vistas. [CanteraStudio](samples/CanteraStudio.cs) muestra dibujo con Skia y mediciones.
