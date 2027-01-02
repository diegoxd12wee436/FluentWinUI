# FluentWinUI · Una API de C# para diseñar sin lambdas

> Registro de mediciones históricas; no usar sus ejemplos como API vigente. La guía actual es [Fluent UI Skill](../../skills/fluent-ui/SKILL.md).

**Revisión del 29 y 30 de diciembre de 2026** · Base [82bf489](https://github.com/diegoxd12wee436/FluentWinUI/commit/82bf4895bc86d31b71d6d0378e4e50a6e43ced82) · [Muestra ejecutable](../../samples/CanteraStudio.cs) · [Plan de correcciones vigente](GOAL-FLUENTWINUI.md)

**Recomendación.** Mantener `BorderRadius`. Concentrar el trabajo en que el primer intento compile, el texto sea predecible y el orden de los estilos conserve los eventos. Para diseños más complejos, añadir primero un borde animado reutilizable y estados visuales por parte del control.

![Tarjeta Cantera Studio renderizada por FluentWinUI y Skia con una onda multicolor, un interruptor y un botón de borde cónico.](FluentWinUI-Muestra.png)

La imagen original usaba un panel exterior y un botón interior. Desde el Goal 4 la muestra ejecutable usa un único botón con `ConicBorder`. La onda es sintética. El clic cambia el texto a «Mezcla guardada» sin capturar ni escribir audio. Las secciones 1–6 describen la revisión inicial. Consulta el registro final para los resultados actuales.

| Qué se comprobó | Qué cambia en la decisión |
| --- | --- |
| De 15 cadenas probadas con `Toggle`, 8 perdieron `OnChange`. | Conservar el tipo después de aplicar estilos evita que el orden sea una regla que la IA tenga que memorizar. |
| La guía usa 19 lambdas. La primera pantalla usa 20. | Mostrar primero métodos con nombre y valores `State<T>`. Dejar las expresiones avanzadas en otra sección. |
| El formulario y las tarjetas requirieron menos tokens que XAML. En la lista sencilla ganó XAML. | Simplificar el caso de lista de texto antes de agregar más abreviaturas. |
| Reemplazar las 72 barras por un dibujo dejó los mismos píxeles y redujo un 77,1 % los bytes administrados al construir esta tarjeta. | Reservar nodos interactivos para las acciones, el foco y la accesibilidad. Agrupar la decoración densa. |

Este informe y la muestra permiten evaluar el diseño sin modificar la API pública. Las tareas pendientes del plan anterior siguen abiertas.

## 1. Cómo debería aprenderse la API

La ruta básica usa un árbol, referencias a métodos y estado explícito. Este ejemplo **compila hoy**. Se montó en `RenderScene`, se activaron el interruptor y el botón y se comprobaron los dos cambios de texto con `NeedsBindingPoll == false`.

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

sealed class Profile
{
    readonly State<string> status = new("Listo");

    public FluentElement Build()
    {
        return VStack(
            Title("Perfil"),
            TextBox("name", "Nombre").Placeholder("Nombre"),
            Toggle("alerts").Text("Avisos").OnChange(ChangeAlerts),
            Text(status),
            Button("Guardar", Save).Accent().BorderRadius(12)
        ).Gap(12).Padding(16);
    }

    void ChangeAlerts(bool enabled)
    {
        status.Value = enabled ? "Avisos activos" : "Avisos desactivados";
    }

    void Save()
    {
        status.Value = "Guardado";
    }
}
```

En una `FluentPage` se puede montar el árbol con `Mount(new Profile().Build())` desde `Compose()`. Para mantener datos entre composiciones, guardar la instancia de `Profile` como campo de la página.

### Cinco reglas para personas y agentes

1. Escribe el árbol de afuera hacia dentro con `VStack`, `HStack` y `Child`. Configura cada hijo antes de añadirlo. `Apply` y `Child` capturan su configuración.
2. Para un botón con etiqueta y acción usa `Button("Guardar", Save)`. Si se repite o traduce, añade un `id:` estable. Hoy `Button("save")` solo establece el ID. Para una casilla con estado inicial y etiqueta escribe `UI.Checkbox("Avisos", isChecked: true)`.
3. Pasa el nombre del método. `Button("Guardar", SaveAsync)` admite un método que devuelve `Task`. Usa `OnClickAsync` con token cuando se necesite cancelación. Mantén síncronos los manejadores de `OnChange`, `OnSelect` y `OnKey`.
4. Pasa `State<string>` a `Text` y `State<bool>` a `Visible`. Si varias propiedades determinan una cadena, actualiza su estado desde un método. Reserva los delegados calculados y `Bind` para la sección avanzada.
5. Hasta corregir el encadenamiento coloca `OnChange` u `OnSelect` antes de un modificador que devuelva `FluentElement`. Hoy funciona `Toggle("m").OnChange(Handle).Cursor(CursorKind.Hand)`.

**Contexto para la IA.** El ejemplo de arriba ocupa 163 tokens con sus tres imports. La [guía completa](../archive/LEGACY-CHEATSHEET.md) ocupa 1.831 con el mismo contador. Cumplen funciones distintas. Propongo entregar primero el ejemplo y las cinco reglas, y recuperar solo el bloque de listas, pintura o accesibilidad si la petición lo requiere.

## 2. Qué cuesta escribir una vista

Se compilaron los tres fragmentos C# con Core y el analizador, y se montaron en escenas de 520 × 380 DIPs. Se compilaron los tres fragmentos XAML juntos en una página WinUI x64 con `x:Bind` y un manejador de clic. Son ensayos de sintaxis para la misma intención visual. No se midió paridad de píxeles entre XAML y FluentWinUI.

| Caso | C# con formato | XAML con formato | C# compacto | XAML compacto |
| --- | ---: | ---: | ---: | ---: |
| Perfil con campo y acción | 33 | 49 | 28 | 42 |
| Lista de nombres | 41 | 15 | 41 | 15 |
| Dos tarjetas de métricas | 58 | 114 | 56 | 89 |

El formulario ahorra 16 tokens y las tarjetas ahorran 56 con el formato mostrado. La lista requiere 26 más. La llamada a `List` sola cuesta 17, pero `Row` y `Key` también hay que escribirlos. La lista de Fluent proporciona altura de fila y clave explícita. El `ListView` usa su presentación predeterminada. Si cambian los requisitos de identidad o la plantilla, hay que repetir el ensayo.

<details>
<summary>Fragmentos exactos y método de recuento</summary>

**Método.** Se contó el código con la segmentación de [o200k_base](https://github.com/openai/tiktoken/blob/main/tiktoken_ext/openai_public.py) y las [199.998 entradas BPE](https://github.com/niieani/gpt-tokenizer/blob/main/src/bpeRanks/o200k_base.js). Se usó una implementación local en JavaScript con texto UTF-8, LF, sin salto final ni delimitadores Markdown. Para reproducir un recuento, aplicar `len(tiktoken.get_encoding("o200k_base").encode(fragmento))` al texto exacto de cada bloque. La entrada de la lista en C# concatena la expresión y los dos métodos con un salto de línea. Se compilaron en sus posiciones correspondientes.

Se excluyen proyecto, página, imports, declaración compartida de `Names` e implementación de `Save` en ambos lados. Los tres imports C# del ejemplo inicial cuestan 24 tokens si hay que escribirlos una vez más. La variante compacta quita la sangría y los saltos entre etiquetas XAML y dentro de cada expresión C#. Conserva los auxiliares. La cifra mide el texto de los fragmentos. Quedan fuera instrucciones, razonamiento, reintentos, herramientas, precio y consumo real de una sesión de IA.

**Formulario**

```csharp
VStack(
    Text("Perfil"),
    TextBox("name", "Nombre").Placeholder("Nombre"),
    Button("Guardar", Save)
).Gap(12)
```

```xml
<StackPanel Spacing="12">
    <TextBlock Text="Perfil" />
    <TextBox AutomationProperties.Name="Nombre" PlaceholderText="Nombre" />
    <Button Content="Guardar" Click="Save" />
</StackPanel>
```

**Lista**

```csharp
List("names", Names, Row, 36, Key).Height(144)
static FluentElement Row(string name) { return Text(name); }
static string Key(string name) { return name; }
```

```xml
<ListView ItemsSource="{x:Bind Names}" Height="144" />
```

**Tarjetas**

```csharp
HStack(
    VStack(Text("CPU"), Text("34%")).Padding(16).Background("#172032").BorderRadius(12),
    VStack(Text("RAM"), Text("62%")).Padding(16).Background("#172032").BorderRadius(12)
).Gap(12)
```

```xml
<StackPanel Orientation="Horizontal" Spacing="12">
    <Border Padding="16" Background="#172032" CornerRadius="12">
        <StackPanel>
            <TextBlock Text="CPU" />
            <TextBlock Text="34%" />
        </StackPanel>
    </Border>
    <Border Padding="16" Background="#172032" CornerRadius="12">
        <StackPanel>
            <TextBlock Text="RAM" />
            <TextBlock Text="62%" />
        </StackPanel>
    </Border>
</StackPanel>
```

</details>

**Siguiente comparación.** Usar los mismos datos, estilos, validación, estados, semántica de teclado y diálogos de error. Fijar modelo y tokenizador. Alternar el orden de los ensayos y repetir con y sin los imports ya presentes. Registrar entrada, código, correcciones, pruebas que pasan al primer intento y tokens totales hasta alcanzar el mismo resultado. Separar esta medición del rendimiento de ejecución de [M9](RENDIMIENTO.md).

## 3. Nombres, sobrecargas y compatibilidad

Por reflexión, `FluentElement` declara 199 métodos públicos ordinarios y 127 nombres distintos contando métodos estáticos y de instancia. Se excluyen accesores, miembros heredados y extensiones. Una guía con una sola forma preferida por operación reduce las decisiones que debe tomar el lector. Las variantes existentes se mantienen mientras haya consumidores.

| Expresión actual | Tokens | Alternativa que ya existe | Tokens | Decisión para la guía |
| --- | ---: | --- | ---: | --- |
| `.Background("#212121")` | 5 | `.Bg("#212121")` | 6 | Preferir `Background`. La abreviatura aumenta el costo aquí. |
| `.BorderRadius(12)` | 5 | `.Round(12)` | 4 | Mantener `BorderRadius` por claridad. `Radius.Card` ya nombra una constante de diseño. |
| `.TextColor("#FFFFFF")` | 5 | `.Color("#FFFFFF")` | 4 | Usar `Color` para texto y `Background` para fondo. |
| `.FontSize(16)` | 5 | `.Font(16)` | 4 | Usar `Font` para tamaño y peso. |
| `.FlowGrow(2)` | 5 | `.Grow(2)` | 5 | `Grow` explica mejor su uso también en pilas. |
| `.WrapText()` | 3 | `.Wrap()` | 2 | `Wrap` conserva el control tipado en la prueba. |
| `.TextEllipsis()` | 4 | `.Ellipsis()` | 4 | `Ellipsis` también conserva el control. |
| `.UseButtonTheme(FluentButtonVariant.Accent)` | 11 | `.Accent()` | 3 | Usar el estilo por nombre. |
| `.Width(40).Height(40)` | 8 | `.Size(40)` | 4 | Una sola dimensión para cuadrados. |
| `.OnClickAsync(SaveAsync)` | 7 | `.OnClick(SaveAsync)` | 6 | Solo para `Func<Task>`. Conservar el token y el observador en la otra sobrecarga. |
| `.OnChange(value => ChangeAlerts(value))` | 8 | `.OnChange(ChangeAlerts)` | 5 | Referencia directa si coinciden las firmas. |

Los importes son de cada fragmento aislado. El tokenizador puede unir signos y espacios al cambiar el contexto. La mayor mejora de esta tabla sale de expresar una intención frecuente en una llamada, como `Accent()`.

### Cuatro candidatos para prototipar, todavía inexistentes

| Propuesta | Contrato que hay que verificar | Costo del fragmento actual → propuesta |
| --- | --- | --- |
| `.ShowFrom(640)` | Visible desde 640 DIPs inclusive del contenido del padre. Equivale a comprobar el ancho disponible con `ShowAtWidth`. | 10 → 5 para `.ShowAtWidth(w => w >= 640)` |
| `.ShowBelow(640)` | Complemento estricto. Al cruzar el límite no deben coexistir dos versiones ni desaparecer ambas. | Medir en una pantalla adaptable. |
| `.StackBelow(640)` | Cambiar a pila vertical cuando el ancho sea inferior al límite. Restaurar las columnas originales al crecer. | 15 → 5 para `.AtWidth(w => w < 640, layout => layout.VStack())` |
| `TextRows("names", Names, 36).Height(144)` | Texto sencillo con altura uniforme y posición estable. Reutilizar la virtualización. Mantener `List` con claves si hay estado o reordenación. | 41 → 14 si evita ambos auxiliares de la sección 2. |

Las cifras propuestas son recuentos del texto hipotético. Por reflexión estos cuatro nombres no coincidieron con nombres públicos exportados de Core y Skia. Antes de publicarlos hay que compilar con ambos imports estáticos, calificación explícita, argumentos con nombre, tipos anulables, inferencia, extensiones y un consumidor limpio. Repetir con los espacios de nombres del host. La ausencia de coincidencias exactas por sí sola no garantiza compatibilidad.

### Dos ambigüedades que cuestan más que un nombre largo

- **Etiqueta frente a identidad.** [UI.cs](../../FluentWinUI.Core/UI.cs) y [FluentElement.Controls.cs](../../FluentWinUI.Core/FluentElement.Controls.cs) exponen distintas formas de `Checkbox`. Con ambos imports, `Checkbox("Acepto")` muestra texto, mientras `Checkbox("Acepto", isChecked: true)` resuelve la ruta histórica de ID. `Button("Guardar", Save)` y `Button("Guardar").OnClick(Save)` tampoco muestran el mismo texto. Conservar la ruta anterior para botones de icono. Probar primero una fachada opcional con un solo import que exponga etiquetas y permita ID explícito. No numerar automáticamente elementos reordenables.
- **Pérdida de tipo.** Se compilaron 15 variantes de `Toggle("m").Modificador(...).OnChange(Handle)` con Roslyn. Pasaron `Padding`, `BorderRadius`, `Wrap`, `Background`, `Glow`, `Ellipsis` y `Border`. Las llamadas a `Cursor`, `Gap`, `Rotate`, `Gradient`, `Italic`, `WrapText`, `Scale` y `TextEllipsis` produjeron `CS1061` en `OnChange`. [TypedControls.cs](../../FluentWinUI.Core/TypedControls.cs) reenvía las firmas manualmente. Probar primero generación de reenviadores a partir de una lista revisada. Comparar firmas públicas y compilación antes y después. Una extensión genérica con el mismo nombre compite con el método de instancia, que tiene prioridad.

## 4. Diagnóstico por componente del proyecto

| Área | Hallazgo y acción recomendada | Prueba de aceptación |
| --- | --- | --- |
| [Galería](../../FluentWinUI/HomePage.cs) | El archivo contiene 35 llamadas a `Apply`, 3 a `Child` y 20 lambdas según Roslyn. Separar controles, materiales y herramientas de diagnóstico en funciones que devuelvan un árbol. Mostrar primero una vista de uso cotidiano. | Mismo orden de foco, activación y contenido. Comparar con textos largos, ancho reducido y escalas de 100 %, 125 %, 150 % y 200 %. |
| [Cantera](../../FluentWinUI/Launcher/LauncherLayout.cs) | El árbol está bien agrupado. Las cuatro lambdas del archivo resuelven visibilidad y disposición. Es el mejor piloto de `ShowFrom` y `StackBelow`. | Probar 413, 414 y 415 DIPs para el estado, y 693, 694 y 695 para el perfil. Medir el interior del padre. |
| [Composición](../../FluentWinUI.Core/FluentElement.cs) y [recomposición](../../FluentWinUI.Core/RenderScene.Recomposition.cs) | `Child` y `Apply` capturan nodos. Cambiar el constructor después puede dejar la pantalla igual. La recomposición conserva estado por identidad compatible entre hermanos. | Probar cambios tardíos, traducción, botones de icono, IDs duplicados, foco y reordenación. Añadir diagnóstico solo si se demuestra la secuencia. |
| [Estado](../../FluentWinUI.Core/State.cs) y [host](../../FluentWinUI/Hosting/FluentSurface.Rendering.cs) | La ruta de sondeo usa 33 ms cuando procede. Priorizar estado directo y propiedades derivadas simples. Si se añade seguimiento automático, renovar dependencias condicionales y desconectar las antiguas. | Estado puro sin sondeo, campos ordinarios actualizados, cero suscripciones residuales tras desmontar. |
| [Acciones](../../FluentWinUI.Core/FluentAction.cs) | Una acción sin observador local puede quedar solo en `Trace`. Dar al host un punto de notificación por fallo. Conservar la protección de doble clic y la cancelación. | Error visible una vez, cancelación sin alerta y ninguna notificación a una vista desmontada. |
| [Listas](../../FluentWinUI.Core/FluentElement.VirtualList.cs) | `List` copia los datos y comprueba claves al construir. Virtualizar filas no elimina ese costo. `TextList` y `VirtualTextList` ya resuelven parte del trabajo. | Comparar construcción, memoria retenida y scroll por separado. Conservar claves en filas editables y evitar reconstruir la colección por fotograma. |
| [Pintura](../../FluentWinUI.Skia/SkiaRenderer.cs) | Separar comandos de decoración de los nodos que participan en layout y accesibilidad. Mantener el recorte y reutilizar recursos de dibujo. | Comparar píxeles y cajas junto con bytes por construcción y redibujo. Ver la muestra de la sección 6. |
| [Texto nativo](../../FluentWinUI/Hosting/FluentSurface.TextBoxes.cs) y [accesibilidad](../../FluentWinUI/Hosting/FluentSurface.Accessibility.cs) | Mantener el editor WinUI para selección, cursor e IME. Conservar un solo control accesible cuando cambie su aspecto. | Teclado, Narrador, IME, escala, contraste, nombre accesible y patrones de invocación o selección. |
| [Movimiento](../../FluentWinUI.Core/RenderScene.PaintMotion.cs) y [energía](../../FluentWinUI/Hosting/FluentSurface.Power.cs) | El reloj de pintura ya comprueba visibilidad. Integrar en él efectos y transiciones nuevos. Evitar temporizadores por componente. | Detener cuadros al ocultar la vista o desactivar animaciones. Un cambio de color no debería exigir recalcular posiciones. |
| [Analizador](../../FluentWinUI.Analyzers/FluentAnalyzer.cs) y [correcciones](../../FluentWinUI.CodeFixes/FluentCodeFix.cs) | Aprovechar el banco de `FW0002` para detectar resultados olvidados, errores de color y plantillas de Grid. Proponer una solución local que compile. | Un positivo y un control por regla. Verificar intervalo exacto, volver a compilar la corrección y comprobar comportamiento. |
| [Distribución](../../FluentWinUI/FluentWinUI.csproj) | El host vive con la aplicación y la corrección se carga para diseño. Separar host, ejemplos y analizador de distribución después de estabilizar la API. | Consumidor nuevo con una página, editor, clic asíncrono y diagnóstico verificable sin copiar archivos de la galería. |


## 5. Qué hace falta para diseñar al estilo de Uiverse

Se usó [Uiverse](https://uiverse.io/) como catálogo de problemas de diseño. La tarjeta de este repositorio es una composición original. El objetivo técnico es poder combinar geometría, relleno, estado, animación y entrada en C#. Cada fila aporta un caso verificable. Una biblioteca de componentes finita no puede garantizar equivalencia con cualquier CSS futuro.

| Referencia | Qué permite hoy el proyecto | Próxima capacidad y criterio visual |
| --- | --- | --- |
| [Botón de luz · lucasfelixdev](https://uiverse.io/lucasfelixdev/hot-quail-23) | `ConicGradient`, `Motion.Loop`, `Overlay`, sombras y un botón interior. La muestra demuestra la composición del borde. | Borde cónico animado en un solo nodo. Comparar cuatro ángulos y comprobar que los 2 DIPs exteriores también reciben clic y foco como parte del botón. |
| [Interruptor día y noche · uiverse-astronaut](https://uiverse.io/uiverse-astronaut/calm-chipmunk-70) | `Toggle`, variantes, colores y tamaño del carril. | Decorar carril, indicador y fondo según el valor. Animar los adornos con el progreso del propio control. Un solo patrón de accesibilidad Toggle. |
| [Carga por puntos · raunak_2064](https://uiverse.io/raunak_2064/rotten-falcon-14) | `Motion.Delay`, `PingPong`, escala y opacidad ya permiten un pulso escalonado. | Receta de puntos con fase compartida. Validar pausa al ocultarse y alternativa estática con movimiento reducido. |
| [Casilla con trazo · PriyanshuGupta28](https://uiverse.io/PriyanshuGupta28/massive-ape-73) | `Checkbox`, formas y dibujo Skia personalizado. | Trazado vectorial normalizado y fracción visible de la línea. Probar desmarcada, marcada e indeterminada sin perder teclado. |
| [Campo con brillo · pablofernz](https://uiverse.io/pablofernz/yellow-fox-100) | Editor nativo, contenedor, borde y `Glow`. | Exponer el foco del editor al contenedor. Verificar selección, cursor, IME, validación y contraste en ambos temas. |
| [Patrón radial · Yaya12085](https://uiverse.io/Yaya12085/perfect-skunk-19) | Gradiente radial, imágenes y dibujo personalizado. | Relleno repetible con origen y escala. Verificar uniones al cambiar DPI y presupuesto de caché al redimensionar. |
| [Tarjeta con giro · vamsidevendrakumar](https://uiverse.io/vamsidevendrakumar/soft-shrimp-94) | Giro en el plano, escala, traslación y pivote. | Aplazar perspectiva hasta resolver proyección, cara oculta, hit testing inverso y navegación. Ofrecer transición 2D cuando se reduzca el movimiento. |

### La primera pieza gráfica que construiría

[FluentElement.Effects.cs](../../FluentWinUI.Core/FluentElement.Effects.cs) ya admite rellenos cónicos y un `GradientBorder` lineal de ángulo fijo. [SkiaRenderer.Gradients.cs](../../FluentWinUI.Skia/SkiaRenderer.Gradients.cs) reutiliza sombreadores y aplica el ángulo en el lienzo. Conviene reutilizar estas dos capacidades para un borde cónico. Hoy el anillo es otro panel y el área de la acción empieza dos DIPs más adentro.

**Boceto de contrato, aún sin implementar.** El nombre `ConicBorder` sigue el vocabulario de `ConicGradient`. Validarlo contra todos los proyectos antes de adoptarlo.

```csharp
Button("Guardar mezcla", Save, id: "save")
    .Size(184, 52).BorderRadius(26)
    .Background("#121A30").Color("#F3F6FF")
    .ConicBorder(2, Motion.Loop(0, 360, 3),
        ("#64F9D5", 0), ("#9982FF", .5), ("#64F9D5", 1))
    .Hover("#233553").Pressed("#2C4267").Animate()
```

- **Core.** Representar el borde como contorno y pintura. Validar espesor, ángulos y paradas al construir. Conservar `Border` y `GradientBorder`. Evitar cargar datos de efectos en cada nodo de texto.
- **Skia.** Dibujar la diferencia entre contornos respetando los cuatro radios, el grosor y la escala. Reutilizar la geometría y las paradas. El ángulo animado debe quedar fuera de la clave de caché.
- **Reloj.** [RenderScene.PaintMotion.cs](../../FluentWinUI.Core/RenderScene.PaintMotion.cs) detecta movimiento de pintura y del relleno. Incluir el borde cuando sea la única propiedad animada. Verificar que el host abandone la solicitud de cuadros al ocultarlo.
- **Interacción.** Mantener un único propietario de foco y clic. El anillo de foco debe distinguirse del adorno. Probar teclado, puntero, botón deshabilitado y movimiento reducido.

Después, añadir decoraciones de fondo y primer plano sin crear controles falsos. [VisualTemplate](../../FluentWinUI.Skia/VisualTemplate.cs) ya permite grabar capas, editarlas y reutilizarlas con propiedad y liberación explícitas. Aprovecharlo para contenido estático. Una decoración por estado necesita además acceso a foco, pulsación, selección y valor del control. Definir el orden de pintura y la precedencia de estados antes de diseñar la sintaxis. Para casos singulares, `DrawShapes(DrawWave)` y `Draw(DrawCustom)` aceptan referencias a métodos.

## 6. Experimento reproducible con la tarjeta

Desde la raíz del repositorio en Windows, con el SDK que admite aplicaciones C# de un solo archivo y las dependencias del proyecto:

```powershell
dotnet run --file samples/CanteraStudio.cs -c Release -- --measure
```

La muestra escribe `artifacts/ui-review/CanteraStudio.png`. El parámetro `--measure` compara el árbol de paneles con `DrawShapes(DrawWave)`. Sin él solo se genera la versión compacta y se verifica la acción. La clase `Studio` no usa lambdas, ni siquiera para el botón o el dibujo.

| Medición de la misma escena | 72 paneles decorativos | Un dibujo |
| --- | ---: | ---: |
| Cajas de layout totales | 94 | 22 |
| Bytes administrados en 32 construcciones de la tarjeta | 6.717.456 | 1.540.352 |
| Bytes administrados en 128 dibujos tras calentar | 0 | 0 |
| Píxeles diferentes en la comparación a 280 ms | 0 de 1.492.224 | 0 de 1.492.224 |

**Protocolo.** Tres ejecuciones en Windows, SDK 11.0.101, Release, raster fuera de pantalla, escena de 804 × 464 DIPs y bitmap de 1.608 × 928 al 200 %. Las tres dieron las cifras de la tabla. Se prepararon las alturas y los colores una vez para ambas variantes. Se calentaron 16 construcciones antes de medir 32 y 32 dibujos antes de medir 128 con avances de 16 ms. El contador fue `GC.GetAllocatedBytesForCurrentThread`. Se verificaron la igualdad de los buffers en un instante, el cambio de texto al activar el botón, el movimiento activo y la ausencia de sondeo.

**Interpretación.** Se redujeron las asignaciones de construcción en ese escenario. Los dos dibujos calientes registraron cero bytes administrados en el hilo observado. No se midieron RAM total, memoria nativa de Skia, GPU, tiempo de presentación, consumo energético ni latencia con ventana. Una barra que deba recibir foco o tener descripción propia requiere conservar semántica individual. La tarjeta tiene dimensiones fijas. Adaptarla a 320 DIPs y comprobar textos largos sigue pendiente.

## 7. Orden de trabajo recomendado

Cada Goal agrupa dos objetivos consecutivos. El registro al final distingue los resultados medidos de las propuestas originales.

| Turno | Entrega | Evidencia para cerrarla |
| --- | --- | --- |
| ✓ 1 · Paso 2 | Matriz de etiqueta e ID para `Button` y `Checkbox` antes de modificar sobrecargas. | Ambos imports, argumentos con nombre, iconos, duplicados, traducción y reordenación. Comparar texto, ID, foco y acción. |
| ✓ 2 · Paso 3 | Notificación de fallos de acciones a nivel de página. | Una notificación por fallo y cancelación silenciosa. |
| ✓ 3 · Paso 4 | Ruta de estado directo y dependencias condicionales. | Mostrar, ocultar y desmontar sin sondeo residual. Conservar campos normales y `Bind`. |
| ✓ 4 · Paso 5 | Ensayo controlado XAML/C# con generación por IA. | Publicar intentos, tokens hasta que compile, semántica y capturas. Usar la sección 2 como referencia de sintaxis. |
| ✓ 5 · Paso 7a, piloto | Conservar el tipo tras los modificadores que fallaron. | Compilar las 15 cadenas en el mismo orden y extender el banco a casillas, selección, editor y deslizador. |
| ✓ 6 · API básica | Probar `ShowFrom`, `ShowBelow` y `StackBelow` en Cantera. | Vista adaptable sin lambdas en los puntos de quiebre, sin cambios de geometría. |
| ✓ 7 · Listas | `TextRows` sobre virtualización existente. | Altura, desplazamiento, accesibilidad, bytes y tokens comparados con `List` y `TextList`. |
| ✓ 8 · Pintura | Borde cónico animado. | Un botón, cuatro escalas, clic en el borde y reloj detenido fuera de pantalla. |
| ✓ 9 · Estados visuales | Interruptor día/noche con partes personalizables. | Un único control, mismos eventos y ninguna capa decorativa en el orden de tabulación. |
| ✓ 10 · Paso 8a | Guía corta y ejemplos progresivos. | Cinco vistas compiladas y montadas sin lambdas. |

Las tareas 6a–6f de análisis estático se pueden intercalar cuando cada contrato sea estable. Mantener las pruebas del host y el trabajo de rendimiento en su itinerario independiente. Antes de distribuir, probar la aplicación desde un consumidor limpio.

**Límites de la revisión.** Se revisaron la superficie pública, el código de composición, estado, entrada, renderizado, host, documentación, analizador y pruebas relevantes. Las comprobaciones originales del analizador figuran en el registro anterior. En esta revisión se usaron paquetes locales, sin auditoría en línea de NuGet. No se abrió una ventana de WinUI ni se automatizó Narrador, IME o hardware gráfico. El trabajo local previo de raster y GPU queda fuera de estas entregas.

## Registro de ejecución · 30 de diciembre de 2026

### Goal 1 · Etiquetas e identidad y errores de página

Se probó primero el contrato heredado con ambos imports estáticos. Se conservan los IDs posicionales de `Button` y las casillas heredadas. Para indicar una etiqueta sin acción ya funcionan `Button(text: "Guardar")` y `UI.Button("Guardar", id: "save")`. Los IDs explícitos conservan el foco al traducir y reordenar. Los duplicados siguen siendo errores. Para `Checkbox` con estado inicial se probó `text:`.

`FluentPage.ActionFailed` comunica el nodo y la excepción de una activación sin observador local. Las pruebas de escena comprobaron prioridad local, cancelación y fallo tras desmontar. Pasaron Smoke, la guía, las 35 ubicaciones de FW0002, 23 controles válidos, cuatro correcciones y la compilación x64 (0 errores y 0 advertencias).

### Goal 2 · Estado condicional y comparación de generación

Las lecturas de `State.Value` durante texto, visibilidad y carrusel registran dependencias por propiedad y por pasada de layout. Smoke comprobó cambio de rama, desconexión, visibilidad, `Bind` y campos ordinarios. Si la misma expresión combina campos normales y estados, usar `.PollBindings()` para observar también esos campos.

[Ensayo](../../benchmarks/UI-GENERATION.md) con tres enunciados, seis fragmentos generados, 149 tokens de código C# y 230 XAML con o200k_base. Ambos proyectos compilaron al primer intento. Se comprobó la semántica en Core y se compiló WinUI sin abrir su ventana. Es un piloto en una sola sesión.

### Goal 3 · Encadenamiento tipado y diseño adaptable

Se conservaron las firmas del motor y se añadieron reenviadores tipados para todas las sobrecargas de los ocho modificadores afectados. El método de instancia sigue teniendo prioridad frente a una extensión. Se mantuvo el patrón actual en este piloto, sin añadir un generador. Roslyn compiló 75 cadenas (15 estilos × 5 controles) y se repitieron todas las pruebas de la guía y Smoke.

Cantera usa `ShowFrom` y `StackBelow` en lugar de las cuatro lambdas. `ShowBelow` complementa `ShowFrom` sin solapamiento. Se comprobaron los anchos interiores 413/414/415 y 693/694/695 DIPs, vuelta al ancho compacto, geometría, identidad y foco.

### Goal 4 · Listas y borde cónico

[Smoke](../../tests/FluentWinUI.Smoke/Program.FluentDesign.cs) en Release, 10.000 cadenas ya creadas, 36 DIPs por fila y 144 de alto. Las tres variantes mantienen cuatro filas completas visibles y el foco del contenedor al saltar al centro, al final y de vuelta. Las etiquetas virtuales de lectura exponen su texto no vacío a la automatización salvo que tengan nombre explícito. Se comprobaron duplicados, captura de los datos, rechazo de nulos y vaciado.

| Variante | Tokens | 16 construcciones (B) | Retención estimada de los 16 árboles (B) | 128 pasos de una fila (B) |
| --- | ---: | ---: | ---: | ---: |
| List | 41 | 7.111.168 | 7.064.864 | 316.632 |
| TextList | 32 | 58.256 | 34.120 | 48.128 |
| TextRows | 14 | 1.339.024 | 1.314.480 | 47.104 |

Se midieron asignaciones del hilo con `GC.GetAllocatedBytesForCurrentThread` y la diferencia del montón administrado tras dos llamadas a `GC.GetTotalMemory(true)` manteniendo vivos los árboles. La retención es aproximada. El desplazamiento incluye `Arrange` tras 32 pasos de calentamiento. Se excluyen memoria nativa, GPU y RAM total. `TextList` consulta por índice y evita la copia de datos. `TextRows` copia referencias una vez y conserva posiciones. Para seguir la identidad al reordenar, usar `List` y claves estables.

Recuento con `o200k_base`, LF sin salto final, datos e imports compartidos. Se usaron el bloque de lista de la sección 2, la expresión de `TextRows` de la sección 3 y estas dos líneas juntas para `TextList`.

```csharp
TextList("names", Names.Length, 36, Label, Text("")).Height(144)
static string Label(int i) { return Names[i]; }
```

[Prueba del borde](../../tests/FluentWinUI.Smoke/Program.Gradients.cs) con `-- --capture` al final del comando de Smoke. `artifacts/ui-review/ConicBorder.png` agrupa 0°, 90°, 180°, 270° y foco por columnas y 100, 125, 150 y 200 % por filas. Se revisaron los píxeles y la captura. El foco se dibuja hacia dentro porque antes cubría el gradiente. Se comprobó un único botón nombrado, clic a 1 DIP del extremo, deshabilitación, radios distintos, recorte, movimiento reducido y salida del viewport. En la escena, la liberación del puntero, Intro y Espacio notificaron `ActionFailed` una vez por fallo. Se comprobó también la repetición de tecla, el observador local, la cancelación y el desmontaje. Se ejercitaron las rutas del motor sin inyectar eventos del sistema ni ejecutar Narrador.

### Goal 5 · Interruptor día y noche y guía

`Toggle("night").Text("Modo nocturno").DayNight()` usa el patrón Toggle del host. El valor activo representa la noche. `ToggleColors(on, off)` define los cielos, `ToggleSize` ajusta la geometría y `DayNight(sun, moon, clouds, stars)` permite personalizar cada adorno por nombre. Un color de indicador compartido en `ToggleColors` tiene prioridad sobre ambos discos. [Skia](../../FluentWinUI.Skia/SkiaRenderer.DayNight.cs) pinta fondo, halos, estrellas, nubes, indicador y contorno dentro de un único control. El foco se dibuja al final. Toda la transición usa el progreso del interruptor existente.

Smoke verificó una caja, un nombre, una parada de tabulación, cambio por puntero, Espacio e Intro, inversión sin salto, un evento por cambio, deshabilitación y reposo. Se reprodujo y corrigió el reinicio de la onda y del indicador al activar con movimiento reducido. Se revisó `artifacts/ui-review/DayNight.png` generado con `-- --capture` en día, transición con foco y noche. Con cada una de las dos paletas se midieron 0 B administrados en el hilo en 200 fotogramas raster al 200 % tras 40 de calentamiento, avanzando 15 ms por cuadro y alternando cada diez. No se midieron recursos nativos, consumo en GPU ni Narrador.

La [guía](../archive/LEGACY-CHEATSHEET.md) pasó de 1.831 a 1.143 tokens con `o200k_base`, LF sin salto final. [Check-FluentApi](../../tests/Check-FluentApi.ps1) compiló las cinco clases juntas y montó cada vista por separado. Comprobó texto, guardado, cambio de modo con teclado, diseño compacto, desplazamiento de la lista, carrusel, visibilidad y ausencia de sondeo. [AGENTS.md](../../AGENTS.md) remite a las cinco reglas iniciales.

