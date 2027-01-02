# Análisis de FluentWinUI: qué cambiar y por qué

> **Registro histórico.** Varias propuestas de esta auditoría ya se implementaron o se descartaron. La API canónica vigente usa [la skill Fluent](../../skills/fluent-ui/SKILL.md), incluido BorderRadius; no aplicar como instrucciones los nombres retirados o los problemas ya resueltos de este registro.

**Versión revisada:** `main`, commit `04c526d` (29 de diciembre de 2026).

**Tu meta:** que una IA y una persona hagan buena interfaz en WinUI con pocas líneas, pocos tokens y poca memoria.

**Cómo lo comprobé:** compilé `FluentWinUI.Core` y el analizador en Linux y les pasé casos de prueba.
**Lo que no comprobé:** no ejecuté la app en Windows, no medí la RAM total ni comparé tokens contra XAML.

## Resumen

La base es buena. Lo que más te frena son **errores que compilan sin aviso**: cada uno obliga a la IA a probar, fallar y reescribir, y eso gasta tokens.

| # | Cambio | Importancia | Esfuerzo |
|---|---|---|---|
| 1 | El analizador no ve `async` en casi ningún evento | Urgente | Bajo |
| 2 | El primer texto cambia de significado (botones y casillas vacíos) | Alta | Bajo |
| 3 | Los errores de acciones asíncronas quedan ocultos | Alta | Medio |
| 4 | Lectura de estado cada 33 ms sin `.Bind()` | Alta | Medio |
| 5 | Reglas nuevas en el analizador | Alta | Medio |
| 6 | Métodos que pierden el tipo del control | Media | Alto |
| 7 | Varias formas de hacer lo mismo | Media | Bajo |
| 8 | Preparar el repositorio para la IA y para otros | Media | Medio |

## Lo que está bien (no lo cambies)

- `VStack(...)` y `HStack(...)` con hijos dentro: se lee como un árbol y ahorra líneas.
- `Width(min:, max:)`, `Padding(x:, y:)` y `Grow()`: cortos y claros.
- Los controles tipados: cada `OnChange` recibe el dato correcto.
- Las acciones asíncronas evitan el doble clic y se cancelan al salir de la vista.
- Al descargar la vista, se desconectan las acciones y los estados (`OnSurfaceUnloaded`).
- En mi prueba, recalcular la disposición casi no pidió memoria aparte de los textos nuevos.

---

## 1. El analizador no ve `async` en la mayoría de eventos

**Qué pasa.** Esto compila y no muestra ningún aviso:

```csharp
Toggle("t").OnChange(async v => await GuardarAsync(v));
```

Es un `async void`: si `GuardarAsync` falla, nadie puede atrapar el error y la app puede cerrarse. Lo mismo ocurre con `OnSelect` y `OnKey`.

**Causa** (`FluentAnalyzer.cs`):

- Línea 68: la regla solo mira `OnClick` y `Button`.
- Línea 67: el filtro `type.BaseType == element` deja fuera a `FluentToggle`, `FluentSelection` y los demás, porque heredan de `FluentControl<T>`.
- Línea 75: solo mira las instrucciones del primer nivel. Un `Task` ignorado dentro de un `if` no se detecta (probado).

**Qué cambiar:**

1. Para saber si un método es tuyo, recorre **toda la cadena** de clases base, no solo la inmediata.
2. No preguntes por el nombre del método. Pregunta: "¿se está pasando código `async` a un parámetro que no devuelve nada?".
3. Para buscar tareas ignoradas, revisa todo el cuerpo. Ya tienes `IsDirect` para no mezclar funciones internas.

**Además, el arreglo automático quedó sin uso.** `FluentCodeFix.cs` (línea 29) solo corrige lambdas `async`. Como ahora existe `OnClick(Func<Task>)`, C# elige esa versión y la regla ya no se dispara con una lambda `async` (salvo que se fuerce el tipo). El mensaje también debe actualizarse: hoy manda a usar `OnClickAsync`.

**Listo cuando:** hay una prueba para `OnChange`, `OnSelect`, `OnKey` y el `if`.

## 2. El primer texto cambia de significado

**Probado:**

| Código | Resultado |
|---|---|
| `Button("Guardar", guardar)` | Texto "Guardar" |
| `Button("Guardar").OnClick(guardar)` | **Botón vacío** |
| `Checkbox("Acepto")` | Texto "Acepto" |
| `Checkbox("Acepto", isChecked: true)` | **Casilla sin texto** |

El último es el peor: agregar `isChecked` hace que C# elija otra versión del método (`Controls.cs:34` en vez de `UI.cs`), y el texto desaparece.

**Qué cambiar.** Una sola regla para los controles: **el primer texto es la etiqueta y también el ID por defecto**.

- En `Button(string)` y `Checkbox(string, ...)` de `FluentElement`, asigna ese valor también como texto.
- El código viejo como `Button("save").Text("Actualizar")` sigue igual: `.Text()` reemplaza la etiqueta y el ID sigue siendo `save`.
- Revisa los botones que solo llevan icono, porque mostrarían su ID.
- Después, evalúa si `UI.Checkbox` todavía hace falta.

Esto es más barato de lo que te dije antes: casi no rompe código.

**IDs repetidos.** Dos `Button("Eliminar", ...)` hermanos lanzan `InvalidOperationException`. Puedes numerar solos los repetidos (`Eliminar`, `Eliminar#2`) cuando el ID no se escribió a mano. Si la lista cambia de orden, se sigue necesitando un ID o usar `List` con `key`.

## 3. Los errores asíncronos quedan ocultos

**Qué pasa** (`FluentAction.cs`). Si la tarea falla y no hay observador, solo se escribe en `Trace.TraceError`. La persona pulsa "Guardar" y no ve nada. `OnClick(Func<Task>)`, que es la forma corta, no permite pasar un observador.

**Qué cambiar:** agrega un evento único en la página, por ejemplo `ActionFailed`, que reciba el error cuando nadie más lo atienda. Así se puede mostrar un aviso sin repetir `try/catch` en cada botón.

**Listo cuando:** un botón que lanza una excepción muestra algo sin código extra en ese botón.

## 4. El estado se revisa 30 veces por segundo

**Qué pasa.** `Text(() => $"{n.Value}")` sin `.Bind(n)` activa un temporizador de **33 ms** (`FluentSurface.Rendering.cs:430`) mientras la vista se pinta. Una IA olvidará `.Bind()` muy seguido, porque todo parece funcionar.

**Medición** (solo el núcleo, textos con `$"..."`):

| Textos sin `.Bind` | Memoria pedida por revisión | Estimado a 30 revisiones/s |
|---|---|---|
| 100 | 4 720 bytes | unos 139 KB/s |
| 1 000 | 47 920 bytes | unos 1,4 MB/s |

Esa memoria se libera después, pero obliga a trabajar al recolector de basura aunque nada cambie.

**Qué cambiar: que el estado registre solo quién lo lee.**

1. Antes de ejecutar la función de un texto, la escena anota "estoy leyendo para este elemento".
2. El `get` de `State<T>.Value` se apunta en esa lista.
3. Al terminar, la escena se suscribe solo a esos estados.
4. Repite el registro en cada lectura, porque un `if` puede cambiar qué estados se leen.

Con esto, los estados ya no necesitan `.Bind()` ni temporizador. Las variables normales (como `_progress` en `HomePage`) seguirían usando revisión o un aviso manual. Mantén `.Bind()` para no romper código.

**Listo cuando:** con solo estados, `NeedsBindingPoll` es `false` y el texto se actualiza.

## 5. Reglas nuevas del analizador

Todo esto compila hoy sin aviso. En orden de valor:

| Caso | Qué debe decir el mensaje |
|---|---|
| Se crea un elemento y no se agrega | "Pásalo como hijo o usa `.Apply(padre)`" |
| Se cambia después de `Apply` o `Child` (se ignora) | "Mueve este cambio antes de agregarlo" |
| `Background("#FFF")` | "Usa `#RRGGBB` o `#AARRGGBB`" |
| `Grid("1fr, 200")` | "Usa números, `Auto` o `*`" |
| `MinWidth(200).MaxWidth(100)` | "El máximo debe ser mayor o igual al mínimo" |

Consejos:

- Para "no se agrega", avisa solo cuando la cadena **empieza en una fábrica** (`Button(...)`, `Text(...)`) y el resultado se descarta. Así `panel.Width(10);` no da un falso aviso.
- La de "cambio después de `Apply`" es la más difícil. Empieza solo con casos dentro del mismo bloque.
- Cada mensaje debe decir **cómo corregir**. La IA lo lee y arregla en un intento.
- Hoy `tests/Check-FluentApi.ps1` solo cuenta avisos de `FW0001`, `FW0002` y `FW0005`. Agrega por cada regla un caso que **sí** avisa y otro que **no**.

## 6. Métodos que pierden el tipo

```csharp
Toggle("t").Cursor(CursorKind.Hand).OnChange(v => { }); // no compila (CS1061)
```

`Cursor` devuelve `FluentElement`, que no tiene `OnChange`. Pasa igual con `Gap`, `Rotate`, `Italic`, `WrapText`, `Gradient` y varios más.

**Causa:** en `TypedControls.cs` cada método se repite a mano para devolver el tipo correcto, y faltan muchos.

**Qué cambiar:** escribir los modificadores comunes una sola vez como métodos de extensión genéricos:

```csharp
public static T Cursor<T>(this T el, CursorKind? kind) where T : FluentElement
```

- Hay que quitar el método de instancia del mismo nombre, porque tiene prioridad sobre la extensión.
- Hazlo por grupos (diseño, colores, texto) y ejecuta las pruebas entre cada uno.
- Es un cambio grande: hazlo después de los puntos 1 a 4.

## 7. Una sola forma de hacer cada cosa

`FluentElement` declara 199 métodos públicos (127 nombres distintos). Algunos pares:

| Deja | Retira |
|---|---|
| `Bg` | `Background` |
| `Round` | `BorderRadius` |
| `Color` | `TextColor` |
| `Panel` | `Design` |
| `Grow` | `FlowGrow` |
| `OnClick` (simple) | `OnClickAsync(Func<Task>)` |

Es una propuesta: elige tú los nombres. Márcalos primero con `[Obsolete("Usa X")]`, así el compilador enseña a la IA sin romper nada. `OnClickAsync` con token de cancelación sí aporta algo distinto y se queda.

## 8. Preparar el repositorio para la IA y para otros

- **`AGENTS.md` no menciona `CHEATSHEET.md`.** Agrega una línea: "Antes de escribir interfaz, lee `CHEATSHEET.md`".
- **La guía mide 7 355 caracteres** (unos 2 000 tokens, estimado). Al inicio pon las 5 reglas que más se rompen.
- **`HomePage.cs` usa `.Apply` 35 veces y `.Child` solo 3.** La IA copia los ejemplos, así que pásalo al estilo nuevo.
- **`FluentPage` y `FluentSurface` viven en el proyecto de la app de ejemplo.** Muévelos a una librería aparte para que otro proyecto pueda usarlos.
- **El analizador tiene `IsPackable=false`.** Cuando publiques el paquete, inclúyelo dentro; si no, los usuarios no verán avisos.

### Cómo demostrar que ahorra tokens

1. Elige 3 pantallas: formulario, lista y panel con tarjetas.
2. Pide cada una a la misma IA, en XAML y en FluentWinUI, con el mismo enunciado.
3. Anota tokens generados, errores e intentos hasta que se vea bien.
4. Repite después de cada mejora.

Sin esto, "usa menos tokens" es una expectativa, no un resultado.

---

## Orden recomendado

- [ ] **Paso 1.** Regla de `async` y sus pruebas (punto 1).
- [ ] **Paso 2.** Etiquetas de `Button` y `Checkbox` (punto 2).
- [ ] **Paso 3.** Aviso global de errores (punto 3).
- [ ] **Paso 4.** Registro automático de `State` (punto 4).
- [ ] **Paso 5.** Primera medición de tokens (punto 8).
- [ ] **Paso 6.** Reglas nuevas, una por una (punto 5).
- [ ] **Paso 7.** Extensiones genéricas y limpieza de nombres (puntos 6 y 7).

Haz un paso por sesión, con su prueba, antes de pasar al siguiente.