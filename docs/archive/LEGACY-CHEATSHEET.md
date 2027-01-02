# FluentWinUI · Ejemplos históricos de la API legacy

> Archivo de compatibilidad, no usar como guía para código nuevo. Sus clases siguen siendo verificadas por Check-FluentApi.

**Para código nuevo:** [skill Fluent](../../skills/fluent-ui/SKILL.md). Usa un único import estático de Fluent (no lo mezcles con los imports legacy de esta guía). Los ejemplos históricos siguientes conservan su compatibilidad.

1. Configura cada hijo antes de añadirlo. `Child` y `Apply` capturan su configuración.
2. Con la API nueva, `Fluent.Button("Guardar")` **muestra** «Guardar» y usa ese texto como ID inicial. Con la fábrica legacy, `FluentElement.Button("save")` sólo fija el ID y necesita `.Text("Guardar")`. Las dos aceptan `Button("Guardar", Save)` para texto y acción. Si la etiqueta cambia o se repite entre hermanos, especifica `id:` estable en la fábrica compacta. Para una casilla con valor inicial usa `Fluent.Checkbox("Avisos", isChecked: true)` (o `UI.Checkbox` legacy).
3. Pasa métodos con nombre. Un clic puede devolver `Task`. Para cancelación usa `OnClickAsync`. Mantén síncronos `OnChange`, `OnSelect` y `OnKey`.
4. Para un texto que cambia, declara `readonly State<string> estado = new("Pendiente");`, muestra `Text(estado, id: "estado")` y en tu método `estado.Value = "Guardado";`. Actualiza `State<T>.Value` en el hilo de UI. No necesitas una lambda para leer un `State`; conserva ese campo si recompones. `Visible(estado)` y `Carousel(estado)` usan sus tipos booleano e índice respectivamente. Si una función mezcla estados y campos ordinarios, añade `PollBindings()`.
5. Empieza con `VStack` o `HStack`. Usa `Gap` entre hijos, `Padding` dentro del contenedor y `BorderRadius` para las esquinas. Las medidas están en DIPs.

### Área cliente
La raíz interactiva empieza ahora en (0,0), sin los 24 DIP implícitos.
Un único panel raíz sin tamaño explícito ocupa el área cliente disponible;
sus controles siguen respetando sus medidas, alineación, padding y scroll.
Si prefieres el margen de antes, configura `Panel("root").Padding(24)`.
Las raíces de tamaño explícito conservan su tamaño; varias raíces conservan
su disposición vertical y separación. No cambia el marco nativo de Windows.

El indicador de teclado aparece al navegar con Tab/flechas o al enfocar
programáticamente. Un clic lo oculta conservando el foco lógico, la
activación y la accesibilidad. El caret de un editor nativo no se modifica.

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

Los bloques forman un archivo con los mismos cuatro imports. Cada clase devuelve una vista. En una `FluentPage`, llama a `Mount(new Inicio().Build())` desde `Compose()`. Conserva la instancia como campo si quieres mantener su estado al recomponer.

## 1. Crear una vista

```csharp
using FluentWinUI.Core;
using FluentWinUI.Skia;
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

Ejecuta `pwsh -NoProfile -File tests/Check-FluentApi.ps1` desde la raíz para compilar y montar las vistas. [CanteraStudio](../../samples/CanteraStudio.cs) muestra dibujo con Skia y mediciones.

## 6. Girar una tarjeta y repartir sus capas

`Rotate(45)` gira el dibujo local en 2D (solo pintura; no modifica el área interactiva). `Rotate(x: 20)`, `Rotate(y: 30)` y `Rotate(12, -18)` giran el panel y sus hijos en grados, con proyección que también sigue el puntero. Un eje omitido conserva su valor. `Pivot(0, .5)` sitúa una bisagra a la izquierda. La distancia automática de la cámara es tres veces el lado mayor, con un mínimo de 1 DIP. Puedes fijarla con `Perspective(600)`.

```csharp
sealed class Capas
{
    public FluentElement Build() =>
        Card("perfil").Size(300, 200).RotateOnHover().Child(
            UI.Text("Diego").Depth(20),
            Panel("logo").Size(32, 32).Background("#258976").Depth(80).Float(),
            Panel("acciones").HStack().Gap(8).Delay(400).Stagger(200).Child(
                Button("Abrir", Abrir).Depth(50),
                Button("Guardar", Guardar).Depth(50)));

    void Abrir() { }
    void Guardar() { }
}
```

`RotateOnHover()` sigue al puntero. Con `RotateOnHover(x: 12, y: -18)` mantiene una orientación fija. En este grupo los botones comienzan a elevarse a los 400 y 600 ms. Fuera de una transición, `Depth(50)` coloca la capa 50 DIP hacia el observador. Los hermanos comparten la cámara del contenedor: basta con `Overlay().Child(...Depth(40), ...Depth(-30))`, sin exigir un giro. La capa más cercana recibe la pintura y la interacción. Los paneles estáticos opacos bloquean los clics sobre capas proyectadas que cubren; los transparentes no. Evita que sus planos se crucen. Un editor nativo mantiene plano su grupo.

## 7. Voltear y animar

```csharp
sealed class Caras
{
    public FluentElement Build() => VStack(
        Card("producto").Child(UI.Text("Frente")).Back(UI.Text("Reverso")).FlipOnClick(),
        Panel("sello").Size(64, 64).Translate(y: Motion.PingPong(0, -6, 1)),
        UI.Cube(72).Rotate(x: 18).Rotate(y: Motion.Loop(0, 360, 6)));
}
```

Usa `FlipOnHover()` para mostrar la otra cara al entrar y volver al salir. `Flipped(true)` selecciona el reverso al componer. El cubo acepta seis vistas opcionales en orden frontal, derecha, trasera, izquierda, superior e inferior. Los ciclos de `Motion` se expresan en segundos.

**Secuencias de varios keyframes (tiempos en milisegundos):**
```csharp
sealed class Secuencias
{
    public FluentElement Build() => VStack(
        Card("entrada").Scale(Motion.Keyframes(
            (0, .85), (180, 1.08, AnimationCurve.EaseOut), (320, 1, AnimationCurve.EaseInOut)))
            .Opacity(Motion.Keyframes((0, 0), (200, 1))),
        Panel("pulso").Scale(Motion.Keyframes(MotionPlayback.PingPong,
            (0, 1), (160, 1.04), (260, 1.12))));
}
```

Cada punto define tiempo, valor y, opcionalmente, la curva del tramo que llega a él.
Empieza en 0 y ordena los tiempos. Sin indicar reproducción, una secuencia termina
en el último valor y libera la demanda de cuadros; `Loop` o `PingPong` repiten.
`Motion.Delay(.2, motion)` añade segundos de espera. Todas las pistas de un
elemento usan el mismo reloj; las que terminan antes conservan su último valor.
En movimiento reducido las secuencias finitas muestran el último estado, no
desaparecen si comienzan con opacidad cero; las repetidas muestran el primero.
Las pistas de pintura normales empiezan cuando el nodo es visible y se
reinician al desmontarlo u ocultarlo. En un nodo proyectado con keyframes
la pintura comparte el reloj de montaje de la proyección, incluso si su
primer dibujo llega más tarde. Las transformaciones 2D siguen
siendo de pintura; las 2.5D conservan su proyección y área interactiva.


**Entrada y animación automática cuando cambia un State:**
```csharp
sealed class EstadoAnimado
{
    readonly State<bool> seleccionado = new(false);
    readonly State<double> giro = new(0);
    void Cambiar() => seleccionado.Value = !seleccionado.Value;
    void Girar(double angulo) => giro.Value = angulo;
    public FluentElement Build() => VStack(
        Button("Cambiar", Cambiar),
        Card("tarjeta").Size(140, 90).Enter(Entrance.Pop)
            .AnimateOnChange(seleccionado, MotionProperty.Scale,
                whenTrue: 1.08, whenFalse: 1),
        Card("plano").Size(140, 90).Perspective(400)
            .AnimateOnChange(giro, MotionProperty.RotateY, ms: 320),
        ValueSlider("ángulo", 0, min: -45, max: 45).OnChange(Girar));
}
```

`AnimateOnChange` funciona también con `State<double>`. Usa DIP para X/Y,
grados para rotación, factor positivo para escala y 0–1 para opacidad.
`ms` indica milisegundos (0 = inmediato). La curva predeterminada es
`AnimationCurve.Spring`; el giro o la opacidad pueden usar `AnimationCurve.EaseOut`.
Si cambia el objetivo mientras se anima, parte del valor realmente alcanzado.
El primer valor del State es inmediato; los cambios posteriores se inician en
el muestreo de la escena. No hay reloj privado ni sondeo de State. Los objetivos
numéricos inválidos se ignoran; se conserva el último válido. El último setter
de una propiedad gana; las otras pistas siguen independientes.

`Enter(Entrance.Fade)`, `Pop`, `Rise` y `Bounce` son entradas de una sola vez
por montaje. Las entradas comienzan al pintarse, no al construir el objeto.
En el movimiento reducido los valores saltan al destino y las entradas
terminan; no se reanudan al reactivar el movimiento. Una rama colapsada o
completamente recortada no solicita cuadros de estas pistas.

Una salida decorativa se puede hacer animando `MotionProperty.Opacity` de 1 a
0 con un State, mientras el nodo siga montado. Esto **no** cambia su visibilidad,
layout ni hit testing: para desmontar/colapsar un botón, usa `Visible` o cambia la
composición; no se mantiene una copia interactiva durante una salida. No hay
desmontaje retrasado automático. La escala, rotación Z y traslación siguen
siendo efectos pintados del elemento (no relayout ni picking 3D); la opacidad
compone el subárbol. `RotateX` y `RotateY` actualizan las proyecciones y el área
interactiva, con el fallback de editores nativos ya existente.

## 8. Ilustrar en el espacio local

Para una ilustración completa usa `Panel("arte").Image("arte.svg", ImageFit.Contain)`. En `Shapes`, las medidas están en DIP. `X(50)` y `Y(50)` señalan el centro. `Radius(10)` calcula el 10 % del lado corto. `Animate(seconds: 2)` activa el reloj y repite el progreso de 0 a 1. Un dibujo estático no necesita reloj.

```csharp
sealed class Insignia
{
    public FluentElement Build() => VStack(
        Panel("insignia").Size(160, 100).Animate(seconds: 2).Shapes(d =>
            d.Gradient(0, 0, d.Width, d.Height, "#154666", "#097C75", radius: 12)
             .Circle(d.X(50), d.Y(50), d.Radius(18), "#FFFFFF")
             .Arc(d.X(50), d.Y(50), 24, -90, 360 * d.Progress, "#81F4ED", 3)
             .Curve(10, 80, 20, 60, 30, 80).Text("A", 75, 55, 14, "#154666")),
        Panel("marca").Size(64, 64).Shapes(d => d.Path("M8 8 L56 32 L8 56 Z", "#097C75")),
        Panel("libre").Size(80, 32).Draw(d =>
            d.DrawLabel("Atlas", 4, 22, 14, SkiaSharp.SKColors.Teal)));
}
```

`Svg("arte.svg", 0, 0, 40, 40)` admite un archivo local dentro de Shapes y conserva su relación de aspecto. Si falta el archivo, no dibuja; llama a `renderer.InvalidateImage(ruta)` cuando lo reemplaces. Los trazados SVG constantes entregados a `Path(...)` se conservan en una caché acotada: usa el mismo texto para ilustraciones que se repiten. `Draw` permite usar el lienzo de Skia directamente. En ambos casos `ElapsedSeconds` da el tiempo de animación y `Progress` la fracción del ciclo actual.


## HUD, carga y cooldown

Las barras y anillos normales mantienen su estilo anterior. Aplica retoques sólo donde los necesites.
Los valores de progreso van de 0 a 1; `null` indica actividad sin porcentaje.

```csharp
sealed class IndicadoresHud
{
    readonly State<double> vida = new(.85);
    readonly State<double?> recarga = new(.4);

    public FluentElement Build() => HStack(
        ProgressBar("vida").Size(150, 12).Progress(vida)
            .Direction(ProgressDirection.RightToLeft).Segments(10, gap: 3)
            .ProgressColors("#76DAB4", "#263B42").Trail("#F1B66B"),
        ProgressRing("recarga").Size(56).Progress(recarga)
            .Arc(start: -130, sweep: 260, thickness: 6).Segments(8, gap: 2)
            .ProgressColors(ThemeColor.AccentButton, ThemeColor.Border));

    public void Damage() => vida.Value = Math.Max(0, vida.Value - .1);
    public void Reload() => recarga.Value = null;
}
```

`Direction` admite los cuatro sentidos; usa `BottomToTop` con una barra alta y estrecha.
`Arc` mide grados: una vuelta completa es 360 y un giro antihorario usa un número negativo.
El espesor y el espacio entre segmentos son DIPs también en el anillo. El motor
limita gaps y espesor cuando el tamaño es muy pequeño, para no generar geometría inválida.
`Trail(color, durationMs: 360, delayMs: 90)` muestra temporalmente el valor previo cuando baja el progreso;
una subida, movimiento reducido o paso de indeterminado a determinado lo ajusta al valor real.
`Progress(vida)` usa el State del motor para solicitar actualización sin polling; si actualizas
un campo ordinario con `Progress(() => valor)`, invalida el dibujo por la vía existente del host.
La geometría del HUD se compone con máscaras, temas, imágenes de fondo y demás elementos.
