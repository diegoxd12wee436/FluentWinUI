# Revisión de la API fluida

La revisión original parte de `b039fbd`. Esta guía cubre las secciones 0 a 13 y los casos de compatibilidad comprobados en el proyecto. Hay cambios de comportamiento en la composición de efectos, en el recorrido del foco y en la validación de las filas virtuales.

## Sección 1 · Primeras dos decisiones

1. Usa `Panel(id)` para los contenedores. `Design(id)` delega en `Panel` y se conserva por compatibilidad. Se oculta de las sugerencias de los editores que respetan `EditorBrowsable`.
2. Usa `Button(texto, acción)` para una acción síncrona o una que devuelve `Task`. La versión asíncrona utiliza `OnClickAsync`, que ignora activaciones adicionales mientras se ejecuta. Para recibir un token de cancelación sigue disponible `Button(id).Text(texto).OnClickAsync(...)`.

```csharp
using static FluentWinUI.Core.FluentElement;

static FluentWinUI.Core.FluentElement Form(Action save, Func<Task> upload) =>
    Panel("form").Child(
        Button("Guardar", save),
        Button("Subir", upload, id: "upload"));
```

Con un argumento, `Button("save")` sigue creando un botón sin texto con ID `save`. Con una acción, el texto inicial también sirve de ID si se omite `id`. Usa un ID explícito y estable para etiquetas traducibles, repetidas o cambiantes y para listas que se reordenan. Dos hermanos con el mismo ID producen una excepción. Cambiar el ID al reconstruir la escena puede hacer que el botón pierda el foco.

## Sección 1 · Espacios y texto

3. `Spacer()` reparte el espacio libre con los otros separadores de una fila o de una columna con altura fija. Se conserva `Spacer("id")`.
4. `UI.Text`, `UI.Title` y `UI.Caption` aplican los estilos `Typography.Body`, `Typography.Title` y `Typography.Caption`. Puedes personalizarlos después con la API fluida.

```csharp
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

var header = Panel("header").HStack(8).Child(
    Title("Biblioteca"),
    Spacer(),
    Text("En línea"),
    Caption("Última conexión", id: "last-seen"));
```

Para contenido estático, cada elemento sin ID recibe uno según su posición entre hermanos. Los textos pueden repetirse o cambiar sin que cambie la identidad de la posición. El prefijo `@auto:` se usa para estos IDs. Evítalo en IDs manuales. Al insertar, quitar o reordenar elementos, usa IDs explícitos y estables para los que deban conservar su identidad, por ejemplo `Text(nombre, id: clave)`. Esta regla también se aplica a las filas de listas.

## Sección 1 · Imágenes y pilas con hijos

5. `Image(path)` crea un elemento con una imagen local. Las rutas relativas parten del directorio de la aplicación. El ajuste predeterminado es `ImageFit.Cover` (recorta para llenar). Usa `ImageFit.Contain` para mostrar toda la imagen o `ImageFit.Stretch` para estirarla. Si el diseño no asigna altura, indica `Height` o `Size`.
6. `VStack(a, b)` apila los hijos en una columna y `HStack(a, b)` los coloca en una fila. La separación inicial es de 8 DIPs. Usa `Gap` para modificarla. Si necesitas un ID estable para la pila, pásalo antes de los hijos.

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.UI;

var book = HStack("book",
    Image("Assets/cover.png", ImageFit.Contain, id: "cover").Size(72, 96),
    VStack(
        Title("Atlas"),
        Caption("Edición ilustrada")
    ).Gap(4)
).Gap(12);
```

Las pilas capturan la configuración de cada hijo al crearse, igual que `Child`. Puedes seguir usando `Panel(id).VStack(gap).Child(...)` o añadir hijos después. Para aplicar una imagen a un elemento existente, usa `ImageFile(path, fit)`.

## Sección 2 · Cuadrados y límites de tamaño

`Size(32)` equivale a `Size(32, 32)`. Fija el mismo tamaño preferido en ambos ejes. El ancho y el alto finales siguen sujetos a sus respectivos límites y al espacio del contenedor.

```csharp
using static FluentWinUI.Core.FluentElement;

var icon = Panel("icon").Size(32);
var save = Button("save").Text("Guardar")
    .Width(min: 120, max: 240)
    .Height(min: 36, max: 48);
var name = TextBox("name", "Nombre")
    .Width(320).Width(min: 200, max: 400)
    .Placeholder("Ana");
```

Con un argumento, `Width` y `Height` establecen la medida preferida. Con dos, sustituyen juntos el mínimo y el máximo sin borrar esa medida. En el ejemplo, el editor conserva su preferencia de 320 DIPs. Para cambiar un solo límite usa `MinWidth`, `MaxWidth`, `MinHeight` o `MaxHeight`.

Los límites admiten valores iguales y deben cumplir `0 ≤ min ≤ max`. Las medidas deben ser finitas y caber en un `float`. Si falla la validación, se conserva la configuración anterior.

## Sección 2 · Espaciado por eje o por lado

`Padding` ajusta el espacio interior y `Margin` el exterior. Ambos aceptan `x` para izquierda y derecha, `y` para arriba y abajo, y los lados `left`, `top`, `right` y `bottom` por separado.

```csharp
using static FluentWinUI.Core.FluentElement;

var header = Panel("header").Padding(x: 16, y: 8).Margin(bottom: 12);
var field = TextBox("name", "Nombre")
    .Padding(12).Padding(top: 4)
    .Margin(x: 10, right: 0)
    .Placeholder("Ana");
```

Los lados omitidos conservan su valor anterior. En el editor, el espacio interior superior queda en 4 DIPs y los otros tres en 12. Un lado explícito prevalece sobre su eje, incluso si vale cero. Por eso el margen izquierdo queda en 10 y el derecho en 0.

Se mantienen las llamadas de uno, dos y cuatro valores y los nombres `all`, `horizontal` y `vertical`. Para restablecer todos los lados usa `Padding(0)` o `Margin(0)`. Una llamada sin argumentos no modifica el espaciado.

## Sección 3 · Reparto de espacio y columnas automáticas

Aplica `Grow()` a los hijos que deben recibir espacio libre. El peso predeterminado es 1. En esta fila, cada hijo parte de su ancho mínimo y el segundo recibe el doble de espacio adicional que el primero.

```csharp
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

var row = HStack(
    Panel("summary").MinWidth(80).Grow(),
    Panel("details").MinWidth(120).Grow(2)
).Gap(12);

var page = VStack(
    Title("Biblioteca"),
    Panel("books").Grow().AutoGrid(160, gap: 8).Child(
        Text("Atlas"), Text("Bitácora"), Text("Cuaderno")),
    Caption("Tres libros")
).Height(360);
```

| Contenedor | Cómo se reparte el espacio |
|---|---|
| `HStack` | Los hijos con peso parten de su ancho mínimo. Los demás conservan su ancho fijo o preferido. Sin pesos ni separadores, los anchos automáticos siguen compartiendo el espacio por igual. |
| `VStack` | Con altura asignada, primero mide el contenido y reparte el alto sobrante. Con altura automática o contenido de desplazamiento vertical, conserva el alto natural. |
| `Flow` | Cada fila reparte su ancho sobrante a partir del ancho preferido de sus hijos. `FlowGrow` sigue disponible para limitar el efecto a este diseño. |

El reparto descuenta márgenes y separaciones. Una medida fija en el eje del reparto tiene prioridad. Si un hijo alcanza su máximo, el resto se redistribuye entre quienes aún pueden crecer. En las pilas, `Spacer()` participa con peso 1. `Grow(0)` quita el peso y los valores negativos o no finitos se rechazan.

`AutoGrid(160)` crea tantas columnas iguales como quepan, con al menos una columna. El ancho mínimo predeterminado es 160 DIPs. Con `gap: 8`, dos columnas requieren 328 DIPs de ancho interior. También puedes usar `.AtWidth(w => w >= 328, layout => layout.AutoGrid(160, gap: 8))`. La forma numérica `Grid(160)` sigue disponible. Para una plantilla explícita usa `Grid("240, *")`.

## Cómo usar la API

```csharp
using FluentWinUI.Core;

var card = FluentElement.Panel("card")
    .Padding(x: 16, y: 8)
    .BorderRadius(20).Glass()
    .Elevation(3).Glow("#6600FF00", 7)
    .AddShadow("#33000000", inset: true, offsetY: 2, blur: 3)
    .AtWidth(w => w >= 600, layout => layout.HStack());

var name = FluentElement.TextBox("name", "Nombre")
    .Bold().Background(ThemeColor.SurfaceRaised).Shadow()
    .Placeholder("Ana");

var volume = FluentElement.ValueSlider("volume", 35, min: 5, max: 95, step: 5);
var swatch = FluentElement.Panel("swatch").Size(48, 24)
    .Gradient(45, "#123456", "#ABCDEF").ShowAtWidth(w => w >= 320);

card.Child(name, volume, swatch);
```

| Caso validado | Decisión y compatibilidad |
|---|---|
| Sombras | `Shadow` sustituye la sombra principal. `AddShadow` añade una capa exterior por defecto. La sobrecarga anterior `Shadow(color, inset: false)` sigue añadiendo una capa. |
| Resplandor | `Glow` conserva su propia capa. Repetirlo la actualiza. Se puede combinar en ambos órdenes con `Elevation`. Esta última sigue sustituyendo la sombra principal. |
| Vidrio | `Glass` aplica desenfoque y tinte. Solo aporta borde y radio si faltan. Respeta el cero explícito, las cuatro esquinas y los bordes temáticos. Para recuperar el aspecto anterior, indica el borde y el radio deseados después de `Glass`. |
| Editor | `FluentControl<T>` comparte los métodos tipados entre el editor y los demás controles. `Bold`, `Background(ThemeColor)`, `Border` y las sobrecargas de sombra conservan `FluentTextBox`. |
| Clic y teclado | Un panel con `OnClick` u `OnClickAsync` entra en la navegación y ofrece invocación accesible. Mantiene su aspecto y medidas. `AsButton` sigue disponible para aplicar también el estilo. Los grupos, indicadores y contenedores de desplazamiento conservan sus roles. Usa `TabIndex(-1)` para excluir una acción del recorrido con Tab. |
| Espaciado | `Padding(x: 16, y: 8)` y `Margin(x: 16, y: 8)` producen el mismo resultado que las llamadas con `horizontal: 16, vertical: 8`. |
| Degradado | `Gradient(45, from, to)` y `ConicGradient(45, centro, ...)` admiten el ángulo primero. Se conservan las formas con los colores o el centro primero. |
| Ancho | `ShowAtWidth` equivale a `VisibleWhen` y evalúa el ancho disponible del contenido del padre. `AtWidth` equivale a `When` y evalúa el del propio elemento. Ambos usan DIPs. |
| Deslizador | `ValueSlider(id, value, min: 0, max: 100, step: 1)` permite indicar el valor primero y omitir los tres argumentos opcionales. El nombre distinto evita reinterpretar llamadas a `Slider(id, minimum, maximum, step, value)`. |

## Secciones 3 y 4 · Alineación y estado

`Center()` combina `HAlign(Align.Center)` y `VAlign(Align.Center)` dentro de la celda disponible. La [bitácora](../../FluentWinUI/Launcher/LauncherWindow.cs) usa `Carousel` con un `State<int>` de selección y un `State<double>` de desplazamiento, tanto para navegación por teclado como para arrastre.

Cambia `Value` en el hilo de interfaz. `State<T>` compara valores con `EqualityComparer<T>.Default`. Sustituye las colecciones si quieres notificar un cambio interno. Usa `Bind` por cada dependencia de una expresión calculada. Cada escena comparte una suscripción por estado, actualiza sus dependencias al distribuir los elementos y se desvincula al descargar o desmontar la vista.

`Visible(() => false)` colapsa el nodo. Usa `Visibility(ElementVisibility.Hidden)` para reservar espacio. Para funciones de `Text`, `Visible` y `Carousel` sin estado vinculado, WinUI comprueba los valores con un temporizador de 33 ms y solicita una nueva distribución cuando cambian. La variante con estado no necesita temporizador.

En un mismo elemento se pueden combinar `Text(estado)` y `Visible(() => mostrar)`. La función sigue comprobándose aunque el texto use un estado. Al sustituir una propiedad se libera su dependencia implícita. Si usas `Bind` explícitamente, indica todos los estados de los que dependen las funciones del elemento. Cada distribución usa una sola lectura de la selección y del desplazamiento del carrusel. Una escena descargada permanece desvinculada incluso si se reemplaza su contenido.

## Secciones 5, 6 y 10 · Apariencia y tipografía

- `Bg`, `Color` y `Round` delegan en los métodos descriptivos. `Accent()`, `Subtle()`, `Outline()` y `Danger()` seleccionan variantes del botón. `Hover(elevation: 4)` y `Pressed("#123456", scale: .96)` personalizan la interacción. `Animate()` usa `EaseOut` y `Motion.Normal`.
- `Shadow`, `AddShadow`, `Glow`, `Ripple`, `ToggleColors` y las paradas de degradado admiten `ThemeColor`. El dibujo resuelve los colores con la paleta activa. Se pueden mezclar paradas literales y temáticas.
- `Blur` modifica el desenfoque, `Acrylic` también fija el tinte y `Glass` completa los valores visuales ausentes.
- `Font(size: 20, weight: TextWeight.Bold)`, `Wrap()` y `Ellipsis()` simplifican la tipografía. Se eligieron 20 DIPs en seminegrita para `Subtitle` y 24 y 32 DIPs para `Space.XL` y `Space.XXL`.

## Secciones 7 y 8 · Controles y eventos

Las fábricas devuelven tipos especializados para `OnChange` y `OnSelect`. Los métodos de personalización del interruptor aparecen en `FluentToggle`. Las firmas anteriores de la clase base quedan ocultas en editores compatibles con `EditorBrowsable`. Encadena los eventos tipados antes de los estilos que devuelvan `FluentElement`. Recompila los consumidores de la biblioteca por los cambios en tipos devueltos y sobrecargas.

`UI.Checkbox("Acepto")` crea una casilla con etiqueta. `FluentElement.Checkbox("accept")` conserva el ID. Con los dos imports estáticos, `Checkbox("Acepto")` muestra la etiqueta y `Checkbox("accept", isChecked: true)` conserva el ID sin añadir texto. Para indicar el estado inicial y la etiqueta, usa `UI.Checkbox("Acepto", isChecked: true)` o pasa `id` además de la etiqueta.

`OnClick(Func<Task>)` reutiliza la gestión de tareas de `OnClickAsync`, que mantiene la sobrecarga cancelable. `ProgressBar` y `ProgressRing` aceptan una función como segundo argumento. Usa `Bind` para actualizar el progreso cuando cambie el estado.

## Sección 9 · Imágenes y listas

En `VirtualList` la fila necesita un ID explícito, por ejemplo `i => UI.Text(nombres[i], id: $"fila-{i}")`. La validación se hace al crear cada fila. Si el orden puede cambiar, usa `List` con una clave estable. Su fábrica de filas puede omitir el ID porque recibe la identidad de la clave.

Usa `UI.Image(path)` para crear un elemento o `.Image(path)` sobre uno existente. `Scroll()` habilita el desplazamiento vertical. `List(id, items, row, height, key)` captura los datos e indexa las claves por su representación de texto con cultura invariable. Deben ser únicas y estables. Al recomponer, las filas materializadas se emparejan por clave. Las que salen de la ventana de virtualización se descartan. Para conservar datos a largo plazo, guárdalos en el modelo. `TextList` simplifica las filas de texto y `VirtualTextList` conserva las opciones de caché.

## Secciones 11 a 13 · Ejemplos y diagnósticos

Consulta [CHEATSHEET.md](../archive/LEGACY-CHEATSHEET.md). [Check-FluentApi.ps1](../../tests/Check-FluentApi.ps1) compila sus bloques juntos, monta el árbol y prueba navegación y visibilidad en dos anchos. También verifica el ejemplo de Guardar, las casillas, las dimensiones, los pesos y los valores inválidos del deslizador (`FW0001`), acciones sin observar (`FW0002`) e intervalos invertidos (`FW0005`). Se conservan los avisos de asignaciones repetidas y la sugerencia de combinar dimensiones. No se ha medido ahorro de tokens.

## Pruebas

[Program.ModernApi.cs](../../tests/FluentWinUI.Smoke/Program.ModernApi.cs) comprueba el ciclo de vida de las suscripciones, la selección y el desplazamiento del carrusel, los controles, las filas con claves y los colores al cambiar la paleta. El host de prueba comprueba también el texto reactivo y el carrusel sin invalidación manual.

[Program.Flow.cs](../../tests/FluentWinUI.Smoke/Program.Flow.cs) verifica el reparto por pesos, los límites y la interacción con separadores. [Program.Layout.cs](../../tests/FluentWinUI.Smoke/Program.Layout.cs) prueba el umbral de columnas y la vuelta a una plantilla explícita en un diseño adaptable.

[Program.LayoutConstraints.cs](../../tests/FluentWinUI.Smoke/Program.LayoutConstraints.cs) comprueba tamaños, límites, espaciado por eje y lado, compatibilidad con las llamadas anteriores y encadenamiento en editores.

[Program.FluentApi.cs](../../tests/FluentWinUI.Smoke/Program.FluentApi.cs) comprueba las fábricas, las pilas anidadas, los estilos, el ancho y la navegación. [Program.Images.cs](../../tests/FluentWinUI.Smoke/Program.Images.cs) verifica el dibujo de PNG con los tres modos de ajuste, el recorte y los archivos no válidos. [TextBoxProbe.cs](../../tests/FluentWinUI.WinUI.Smoke/TextBoxProbe.cs) verifica el nombre, el rol, la invocación y el recorrido con Tab en el host de WinUI. El procedimiento para ejecutar el host figura en [TEXTBOX.md](TEXTBOX.md).
