# FluentWinUI · Guía rápida de la API

Los bloques de C# forman un único ejemplo. Usa los dos imports estáticos para combinar las fábricas de controles con las de texto, imágenes y pilas. El ejemplo devuelve un árbol que puedes montar en una ventana o página.

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

public static class LibraryExample
{
    public static FluentElement Build(Func<Task> save)
    {
        var selected = new State<int>(0);
        var expanded = new State<bool>(true);
        var name = new State<string>("Atlas");
        var progress = new State<double>(.35);
        string[] books = ["Atlas", "Bitácora", "Cuaderno"];
```

## Montar elementos y actualizar la vista

Cambia `Value` en el hilo de la interfaz. `Text(state)`, `Visible(state)` y `Carousel(state)` observan el estado directamente. Para una expresión calculada, encadena un `Bind` por cada estado del que depende. La vista deja de observarlos cuando se desmonta.

```csharp
        var header = HStack("header",
            Title("Biblioteca"),
            Spacer(),
            Button("Guardar", save, id: "save").Accent()
                .Width(min: 120, max: 240).Height(min: 36, max: 48)
                .Hover(scale: 1.02, elevation: 4).Pressed(ThemeColor.ButtonPressed, .98)
                .Ripple(ThemeColor.Focus).Animate()
        ).Gap(Space.M);

        var carousel = Panel("books").Height(100).Carousel(selected)
            .Child(books.Select(title => Card().Child(Subtitle(title))).ToArray());
        var navigation = HStack(
            Button("Anterior", () => selected.Value = (selected.Value + 2) % 3).Outline(),
            Text(() => books[selected.Value], id: "current").Bind(selected).Grow().Center(),
            Button("Siguiente", () => selected.Value = (selected.Value + 1) % 3).Subtle()
        );
```

## Controles y eventos

`OnChange` recibe `string` en el editor, `bool` en el interruptor, `bool?` en la casilla y `double` en el deslizador. `OnSelect` recibe el índice desde cero. Los controles conservan su tipo tras aplicar estilos comunes como `Padding`, `Bg` y `Round`. Coloca el evento antes de cualquier método que devuelva `FluentElement`.

```csharp
        var editor = TextBox("name", "Nombre").Placeholder("Escribe un título")
            .OnChange(value => name.Value = value).Padding(x: 12, y: 8);
        editor.Text = name.Value;
        var options = VStack("options",
            editor,
            Text(name).Font(size: 20, weight: TextWeight.SemiBold).Wrap(),
            UI.Checkbox("Mostrar detalles", id: "details", isChecked: true)
                .OnChange(value => expanded.Value = value == true),
            Checkbox("Acepto"),
            Toggle("enabled").Text("Activo").Variant(ToggleVariant.Pill)
                .ToggleColors(ThemeColor.Success, ThemeColor.Muted).OnChange(value => expanded.Value = value),
            ValueSlider("progress", 35, min: 0, max: 100, step: 1)
                .OnChange(value => progress.Value = value / 100),
            ProgressBar("bar", () => progress.Value).Bind(progress),
            Dropdown("book", books).OnSelect(i => selected.Value = i),
            Tabs("tabs", [new("Ficha", Text("Ficha")), new("Notas", Text("Notas"))])
                .OnSelect(i => expanded.Value = i == 0),
            Button("Publicar", async () => await save()).Danger(),
            Button("refresh").Text("Actualizar").OnClick(async () => await save())
        ).Gap(Space.S);
```

## Diseño, imágenes y colores

`Size(32)` fija ambos ejes. `Grow(2)` da el doble de peso que `Grow()` en una fila, en cada línea de `Flow` y en columnas con alto asignado. Los tamaños fijos prevalecen. `AutoGrid` calcula cuántas columnas caben. `Grid("240, *")` conserva una plantilla explícita.

```csharp
        var covers = Panel("covers").AutoGrid(160, gap: Space.S)
            .AtWidth(w => w < 320, x => x.VStack())
            .Visible(expanded).Child(
                Image("Assets/cover.png", ImageFit.Contain).Size(72, 96).Round(8)
                    .AutomationName("Portada del atlas"),
                Panel().Size(32).Gradient(45, ThemeColor.Surface, ThemeColor.AccentButton),
                Caption("Guardado").Color(ThemeColor.Text).Ellipsis().ShowAtWidth(w => w >= 240));
        var summary = Card("summary").Bg(ThemeColor.SurfaceRaised).Round(16)
            .Elevation(2).Glow(ThemeColor.Focus, 4).AddShadow("#33000000", inset: true)
            .Padding(x: Space.L, y: Space.M, top: Space.XL).Margin(bottom: Space.S)
            .Child(covers);
```

## Listas y desplazamiento

`List` captura los datos y las claves al construir el árbol. La fábrica de filas solo se ejecuta para los elementos que el motor necesita. Al volver a montar, el estado de las filas que siguen materializadas se asocia por clave. Usa claves únicas y estables. `TextList` reutiliza una plantilla para filas sencillas.

```csharp
        var rows = List("library", books, row: title => Text(title), height: 36, key: title => title)
            .Height(108);
        var labels = TextList("suggestions", 100, 32, i => $"Sugerencia {i}", Text(""))
            .Height(96);
        return VStack("library-page", header, carousel, navigation, options, summary, rows, labels)
            .Gap(Space.L).Padding(Space.XL).Scroll();
    }
}
```

## Compatibilidad

- Sin ID, los elementos estáticos usan su posición. Los botones con texto y acción y las casillas con etiqueta usan el texto como ID predeterminado. Indica un ID explícito si la etiqueta cambia o se repite.
- Con ambos imports, `Checkbox("Acepto")` muestra la etiqueta y `Checkbox("accept", isChecked: true)` conserva la llamada anterior con ID. Usa `UI.Checkbox("Acepto", isChecked: true)` para mostrar texto y definir el valor inicial. `FluentElement.Checkbox("accept")` y `Button("save")` reciben un ID.
- Cada fila de `VirtualList` requiere un ID explícito. Para datos que cambian de orden, usa `List` con una clave estable.
- `ValueSlider("progress", 35)` usa el intervalo de 0 a 100 y un paso de 1. La firma anterior `Slider(id, minimum, maximum, step, value)` mantiene el orden original.
- En `Text(name).Visible(() => show)`, el estado `name` actualiza el texto y el host sigue comprobando `show`. Si usas `Bind` explícitamente, vincula todas las dependencias de las funciones de ese elemento.
- `OnClick(Func<Task>)` observa la tarea e impide activaciones simultáneas. Para cancelación usa `OnClickAsync` con un token. Evita `async void`.
- Las funciones sin `Bind` de `Text`, `Visible` y `Carousel` se comprueban periódicamente en el host WinUI mientras la vista está activa. Deben ser baratas y sin efectos secundarios. Un host propio puede escuchar `LayoutInvalidated`, llamar a `RefreshBindings()` cuando `NeedsBindingPoll` esté activo y ejecutar `Arrange` al invalidarse.
- `Padding` y `Margin` conservan los lados omitidos. Los lados explícitos prevalecen sobre `x` e `y`. Usa cero para borrar un valor.
- `Space.XL` y `Space.XXL` equivalen a 24 y 32 DIPs. `Subtitle` usa 20 DIPs y peso seminegrita. `Animate()` usa `EaseOut` y `Motion.Normal`.

Ejecuta `pwsh -File tests/Check-FluentApi.ps1` desde la raíz del repositorio para compilar los bloques, probar la navegación y la visibilidad y comprobar los diagnósticos.
