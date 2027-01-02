# Temas y estilos reutilizables en C#

## 1. Declara tus estilos una vez

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

static class Looks
{
    public static readonly FluentStyle Primary = new()
    {
        Bg = ThemeColor.AccentButton, Color = ThemeColor.OnAccent,
        Hover = ThemeColor.AccentButtonHover, Pressed = ThemeColor.AccentButtonPressed,
        Round = 12, Padding = 8, FontSize = 13, Weight = TextWeight.SemiBold,
        Border = ThemeColor.Border, BorderWidth = 1.5, HoverScale = 1.02,
        Ripple = "#66FFFFFF"
    };

    public static readonly FluentStyle Danger = Primary with
    {
        Bg = ThemeColor.DangerButton, Color = ThemeColor.OnDanger,
        Hover = ThemeColor.DangerButtonHover, Pressed = ThemeColor.DangerButtonPressed
    };
}
```

En cualquier vista con el `using` habitual:

```csharp
var actions = HStack(
    Button("Guardar").UseStyle(Looks.Primary),
    Button("Duplicar").UseStyle(Looks.Primary),
    Button("Exportar").UseStyle(Looks.Primary),
    Button("Eliminar").UseStyle(Looks.Danger));
```

Después de `.UseStyle()` puedes seguir con las demás llamadas Fluent. El último valor explícito gana. Por ejemplo, `.UseStyle(Looks.Primary).Round(22)` sólo cambia el radio. Propiedades nulas de otro estilo no borran las anteriores; `BorderWidth` sólo se aplica junto con `Border`. Un estilo no monta hijos, cambia el texto ni suscribe eventos. No contiene un callback de dibujo ni un selector de texto; cada aplicación se captura como el snapshot habitual del elemento. Para casos arbitrarios sigue existiendo `.Style(Action<FluentElement>)`.

`ColorRef` permite guardar un color literal ya parseado o un token con nombre en una variable compartida. Se puede usar también sin FluentStyle:

```csharp
static class Brand
{
    public static readonly ColorRef Lavender = "#B4A2FF";
    public static readonly ColorRef Outline = ThemeColor.Border;
}

// Las llamadas conservan el tipo del control:
var toggle = Toggle("motion").Bg(Brand.Lavender)
    .Border(Brand.Outline).OnChange(enabled => Console.WriteLine(enabled));
```

## 2. Tu pareja de temas

Define los colores semánticos propios de modo claro y oscuro, en una sola operación por paleta:

```csharp
var themes = new FluentThemeSet(
    FluentPalette.Light.With(
        (ThemeColor.Surface, "#F1EFFA"),
        (ThemeColor.AccentButton, "#5F43E8"),
        (ThemeColor.OnAccent, "#FFFFFF")),
    FluentPalette.Dark.With(
        (ThemeColor.Surface, "#151020"),
        (ThemeColor.AccentButton, "#B4A2FF"),
        (ThemeColor.OnAccent, "#22114C")));
```

En tu `FluentWindow`, `FluentPage` o `FluentHost`:

```csharp
ThemeSet = themes;
Theme = FluentTheme.System;   // cambia automáticamente entre las dos paletas
// Theme = FluentTheme.Dark; // sólo esta ventana o host
```

La paleta cambia sin reconstruir el árbol ni perder el estado de los controles. Si compartes un mismo FluentStyle entre dos ventanas, cada ventana resuelve los tokens contra su propia paleta. En el motor portable: `scene.Palette = themes.Dark`.

- `ThemeSet = null` restaura los modos incorporados.
- `PaletteOverride` fija una paleta independientemente del modo; asigna null para volver a ThemeSet.
- Si Windows activa alto contraste, se siguen usando los colores del sistema por prioridad. Los literales locales conservan su comportamiento existente; es preferible ThemeColor si deben responder al modo.
- `With((token,color), ...)` crea una copia inmutable y sólo copia el bloque de colores una vez. Acepta otro ThemeColor como valor: se lee de **la paleta de partida**, no de los cambios del mismo lote. Si repites una clave, se usa su último valor.
- No se hizo un selector CSS ni un nuevo diccionario de recursos por fotograma. Un FluentStyle se aplica al construir el elemento, un ThemeColor se resuelve con el camino de render ya existente. La selección de paleta pertenece al host, no al subárbol. Usar dos paletas simultáneas dentro de una misma superficie completa (incluidos controles nativos, popups y sombras) requiere un diseño adicional y no se simula aquí.

## 3. Diferencia en código de una vista

Antes, para repetir un botón de marca con su interacción:

```csharp
Button("Guardar").Bg(ThemeColor.AccentButton).Color(ThemeColor.OnAccent)
    .Hover(ThemeColor.AccentButtonHover, scale: 1.02)
    .Pressed(ThemeColor.AccentButtonPressed).Border(ThemeColor.Border, 1.5)
    .Round(12).Padding(8).Font(13, TextWeight.SemiBold).Ripple("#66FFFFFF");
Button("Exportar").Bg(ThemeColor.AccentButton).Color(ThemeColor.OnAccent)
    .Hover(ThemeColor.AccentButtonHover, scale: 1.02)
    .Pressed(ThemeColor.AccentButtonPressed).Border(ThemeColor.Border, 1.5)
    .Round(12).Padding(8).Font(13, TextWeight.SemiBold).Ripple("#66FFFFFF");
Button("Eliminar").Bg(ThemeColor.DangerButton).Color(ThemeColor.OnDanger)
    .Hover(ThemeColor.DangerButtonHover, scale: 1.02)
    .Pressed(ThemeColor.DangerButtonPressed).Border(ThemeColor.Border, 1.5)
    .Round(12).Padding(8).Font(13, TextWeight.SemiBold).Ripple("#66FFFFFF");
```

Una vez declarada la clase Looks, misma vista:

```csharp
Button("Guardar").UseStyle(Looks.Primary);
Button("Exportar").UseStyle(Looks.Primary);
Button("Eliminar").UseStyle(Looks.Danger);
```

12 líneas de configuración repetida en esta vista pasan a 3 líneas. La clase Looks es código compartido: se declara una vez para todas las vistas. La ventaja aumenta al reutilizarla. Antes ya era posible reutilizar una acción con `.Style(...)`; esta alternativa no necesita funciones ni lambdas para definir los casos habituales.

## 4. Cinco tarjetas, sin contar el estilo como gratis

**Configuración anterior:**

```csharp
var profile = Card("Profile").Text("Profile").Size(180, 34)
    .Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
    .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border);
var settings = Card("Settings").Text("Settings").Size(180, 34)
    .Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
    .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border);
var sync = Card("Sync").Text("Sync").Size(180, 34)
    .Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
    .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border);
var inbox = Card("Inbox").Text("Inbox").Size(180, 34)
    .Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
    .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border);
var files = Card("Files").Text("Files").Size(180, 34)
    .Bg(ThemeColor.SurfaceRaised).Color(ThemeColor.Text)
    .Round(14).Padding(8).FontSize(13).Border(ThemeColor.Border);
```

**La misma configuración con estilo reutilizable:**

```csharp
var cardLook = new FluentStyle
{
    Bg = ThemeColor.SurfaceRaised, Color = ThemeColor.Text,
    Round = 14, Padding = 8, FontSize = 13, Border = ThemeColor.Border
};
var profile = Card("Profile").Text("Profile").Size(180, 34).UseStyle(cardLook);
var settings = Card("Settings").Text("Settings").Size(180, 34).UseStyle(cardLook);
var sync = Card("Sync").Text("Sync").Size(180, 34).UseStyle(cardLook);
var inbox = Card("Inbox").Text("Inbox").Size(180, 34).UseStyle(cardLook);
var files = Card("Files").Text("Files").Size(180, 34).UseStyle(cardLook);
```

En estos fragmentos exactos, incluyendo la declaración del estilo reutilizable, pasamos de 15 líneas y 896 caracteres a 10 líneas y 548 caracteres. Los 5 controles se renderizaron de forma idéntica en los tests de modo claro, oscuro y alto contraste. Es una comparación de código de esta vista, no de tokens de todos los proyectos.
