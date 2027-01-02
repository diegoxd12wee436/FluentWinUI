# FluentWinUI · Guía para la próxima sesión

El [análisis externo completo](ANALISIS-FLUENTWINUI.md) corresponde a `main` en `04c526d`. Sus ocho apartados incluyen propuestas y resultados comunicados por el autor. Valida cada hallazgo sobre la versión actual antes de cambiar código. Conserva el análisis original y registra aquí el progreso.

## Prompt para abrir una nueva ventana

> En modo Goal, lee `docs/plan/GOAL-FLUENTWINUI.md` y el apartado correspondiente del análisis enlazado. Completa solo la primera tarea pendiente. Reproduce el problema, corrígelo si se confirma, ejecuta las pruebas y actualiza el progreso.

## Primera sesión · Eventos asíncronos en Roslyn

**Objetivo** — Detectar los manejadores que pueden convertirse en `async void` y las tareas que se descartan dentro de una acción. Los manejadores que devuelven una tarea observada deben seguir compilando sin avisos incorrectos.

1. Lee `AGENTS.md` y [la skill Fluent](../../skills/fluent-ui/SKILL.md). Comprueba la rama, el commit y los cambios locales. Preserva el trabajo pendiente y lista los archivos antes de editarlos.
2. Revisa el apartado 1 del análisis, [FluentAnalyzer.cs](../../FluentWinUI.Analyzers/FluentAnalyzer.cs), [FluentCodeFix.cs](../../FluentWinUI.CodeFixes/FluentCodeFix.cs) y [Check-FluentApi.ps1](../../tests/Check-FluentApi.ps1). Comprueba cómo resuelve C# las sobrecargas y cómo se identifican los tipos derivados de `FluentControl<T>`.
3. Añade pruebas que reproduzcan cada omisión antes de corregirla. Incluye casos válidos de control para cada diagnóstico.
4. Corrige los casos confirmados. Haz que el mensaje indique una solución válida para ese evento. Comprueba que las correcciones automáticas ofrecidas compilan y conservan el comportamiento.
5. Ejecuta las comprobaciones de abajo. Documenta qué fallaba, qué se corrigió y qué quedó sin verificar. Si el problema ya estaba resuelto, registra la evidencia y evita cambios innecesarios.

### Criterios de aceptación

- [x] Se comprueban `OnChange`, `OnSelect` y `OnKey` con lambdas asíncronas y referencias a métodos `async void` en los tipos aplicables.
- [x] Se detecta una tarea descartada dentro de un `if` sin atribuir al manejador las operaciones de otra función anidada.
- [x] Los manejadores síncronos válidos y las tareas observadas de `Button`, `OnClick` y `OnClickAsync` pasan sin falsos positivos.
- [x] Se comprueban el diagnóstico esperado y su ubicación. La guía sigue compilando y se ejecutan las pruebas de regresión.

Desde la raíz del repositorio, en Windows, ejecuta las comprobaciones pertinentes y registra sus resultados reales.

```powershell
pwsh -NoProfile -File tests/Check-FluentApi.ps1
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release
dotnet build FluentWinUI/FluentWinUI.csproj -p:Platform=x64 -v:minimal
```

## Progreso · Una tarea por sesión

La numeración de pasos sigue el orden recomendado al final del análisis. Las tareas de documentación y distribución completan el apartado 8. Marca una tarea cuando tengas evidencia de su resultado.

- [x] **1. Analizador de eventos asíncronos.** Aplicar los criterios de la primera sesión.
- [x] **2. Etiquetas e identidad.** Validar `Button` y `Checkbox` con ambos imports, argumentos con nombre, botones de icono, etiquetas repetidas y listas reordenables. Evaluar compatibilidad antes de cambiar el significado de una cadena.
- [x] **3. Errores asíncronos.** Probar la propagación de fallos sin observador local, evitando avisos duplicados y distinguiendo la cancelación.
- [x] **4. Estado reactivo.** Probar el seguimiento de lecturas de `State.Value`, dependencias condicionales y desconexión. Verificar `NeedsBindingPoll` y la compatibilidad con `Bind` y campos normales.
- [x] **5. Medición inicial.** Comparar formulario, lista y panel de tarjetas en XAML y FluentWinUI con el mismo modelo y enunciado. Registrar tokens, intentos y errores solo cuando se hayan medido.
- [x] **6a. Analizador.** Detectar resultados de fábricas descartados con [FW0006](#tarea-6a--resultados-de-fábricas-descartados).
- [x] **6b. Analizador.** Comprobar cambios posteriores a `Apply` o `Child` en el mismo bloque con [FW0007](#tarea-6b--cambios-posteriores-a-apply-o-child).
- [x] **6c. Analizador.** Validar colores literales según el formato admitido con [FW0008](#tarea-6c--colores-literales).
- [x] **6d. Analizador.** Validar plantillas de `Grid` con [FW0009](#tarea-6d--plantillas-de-grid).
- [x] **6e. Analizador.** Comprobar límites de tamaño contradictorios con [FW0005](#tarea-6e--límites-de-tamaño-contradictorios).
- [x] **6f. Identidad.** [FW0010 implementado y comprobado en nube](#tarea-6f--ids-explícitos-duplicados).
- [x] **7a. Encadenamiento tipado.** [Transformaciones y tipografía en los controles tipados](#tarea-7a--encadenamiento-tipado).
- [x] **7b. Nombres.** [Nombres preferidos, sin retirar firmas](#tarea-7b--nombres-y-compatibilidad).
- [x] **8a. Guía y agentes.** Revisar la referencia a la guía en `AGENTS.md` y priorizar las cinco reglas más útiles en la guía.
- [x] **8b. Ejemplos.** [Galería migrada, comparación Skia en nube](#tarea-8b--galería-de-ejemplo).
- [x] **8c. Distribución.** [Paquete Core probado con consumidor limpio; separación del host evaluada](#tarea-8c--distribución).

## Registro de sesiones

### 29 de diciembre de 2026 · Tarea 1 · `main` en `04c526d`

**Reproducción.** La primera ejecución de las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) contra el analizador original dejó 31 comprobaciones fallidas. Faltaban avisos en `OnChange`, `OnSelect`, `OnKey` y dentro de un `if`. Guardar la tarea en una variable para pasarla a otra función producía un falso positivo. Al precisar la ubicación del diagnóstico, la corrección anterior dejaba el cast a `Action` al renombrar `OnClick` y provocaba `CS1503`.

**Corrección.** `FW0002` recorre la jerarquía de `FluentElement` y comprueba cada parámetro delegado que devuelve `void` en la sobrecarga elegida por C#. Señala el manejador `async void` o la expresión que descarta la tarea, excluyendo lambdas y funciones locales anidadas. Recomienda un manejador síncrono en eventos sin sobrecarga asíncrona. Para `Button` y `OnClick`, el editor puede quitar el cast a `Action` de una lambda asíncrona o devolver la única llamada del bloque si Roslyn confirma la sobrecarga que observa la tarea. Las referencias a métodos y los bloques con ramas requieren revisión manual.

| Comprobación en Windows | Resultado |
| --- | --- |
| `Check-FluentApi.ps1` | Pasaron los 5 bloques de la guía y los 11 diagnósticos existentes. La nueva batería verificó 35 errores `FW0002` con mensaje y ubicación exacta y 23 casos válidos sin avisos. |
| Correcciones aplicadas con Roslyn | Las 4 variantes compilaron sin diagnósticos del analizador. Al montar cada botón, la segunda activación no duplicó la llamada pendiente y la primera terminó con éxito al completar la tarea. |
| `FluentWinUI.Smoke` en Release | Pasaron todas las comprobaciones. |
| Compilación de `FluentWinUI.csproj` en x64 | 0 errores y 0 advertencias. |

Se usaron las dependencias locales y la compilación en serie. NuGet no pudo consultar el índice de vulnerabilidades (`NU1900`), por lo que se desactivó su auditoría solo en los procesos de prueba. Las correcciones se validaron con Roslyn en memoria. Queda sin verificar su presentación en la interfaz de Visual Studio.

**Goal 1 · Etiquetas e identidad y errores de página.** [Evidencia y alcance](PLAN-UI-CSharp.md#registro-de-ejecución--30-de-diciembre-de-2026).

**Goal 2 · Estado condicional y comparación de generación.** [Evidencia y alcance](PLAN-UI-CSharp.md#registro-de-ejecución--30-de-diciembre-de-2026).

**Goal 4 · Objetivos 7 y 8.** [Comparación de listas, borde y entrada](PLAN-UI-CSharp.md#goal-4--listas-y-borde-cónico). Pasaron Smoke Release con capturas, Check-FluentApi y la compilación x64 sin advertencias ni errores. Se revisaron las capturas de Skia. CanteraStudio con borde de un nodo al 200 % dio 93 y 21 cajas, 6.621.200 y 1.444.096 B en 32 construcciones, 0 B administrados en 128 dibujos calientes por variante e igualdad de los 1.492.224 píxeles.

**Goal 5 · Objetivos 9 y 10.** [Interruptor y guía](PLAN-UI-CSharp.md#goal-5--interruptor-día-y-noche-y-guía). Pasaron Smoke Release, cinco vistas, 11 diagnósticos, 75 cadenas tipadas, 35 ubicaciones de FW0002, 23 casos válidos y cuatro correcciones. Compilación x64 con 0 advertencias y 0 errores. La repetición de CanteraStudio dio 6.621.728 y 1.444.608 B en 32 construcciones (512 B más en la versión compacta frente al Goal 4). Se conservaron las 93 y 21 cajas, los 0 B administrados en 128 dibujos por variante y la igualdad de los 1.492.224 píxeles.

### Tarea 6a · Resultados de fábricas descartados

**Reproducción.** Las diez expresiones iniciales compilaron sin avisos. Al ampliar el ensayo, la primera implementación detectó 11 de 12 casos. Faltaba el acceso condicional de `Panel()?.Padding(8)`.

**FW0006** es una advertencia de [FluentAnalyzer](../../FluentWinUI.Analyzers/FluentAnalyzer.cs). Roslyn sigue el receptor de la cadena hasta una fábrica estática de `UI` o `FluentElement` que devuelve un elemento. Si se descarta el resultado, incluso mediante `_ =`, subraya la expresión una vez. Por ejemplo, cambia `Button("save").Padding(8);` por `parent.Child(Button("save").Padding(8));`, usa `.Apply(parent)` o devuelve el elemento.

Se admiten modificadores sobre variables existentes, argumentos, asignaciones a variables y valores devueltos. La regla distingue los símbolos de los métodos homónimos externos. No rastrea el uso posterior de variables ni elige automáticamente un padre.

**Validación.** Las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) verificaron 12 ubicaciones exactas, gravedad y consejo de corrección, sin avisos adicionales en los controles válidos. [Check-FluentApi](../../tests/Check-FluentApi.ps1) pasó con cinco vistas y 13 diagnósticos esperados, incluidos dos FW0006 elevados a error por el proyecto de prueba. También pasaron 75 cadenas tipadas, 35 ubicaciones de FW0002, 23 manejadores válidos, cuatro correcciones y Smoke en Release. La aplicación compiló en x64 con 0 advertencias y 0 errores.

### Tarea 6b · Cambios posteriores a Apply o Child

**Reproducción.** En una escena real, el texto que se cambió después de `Child` o `Apply` conservó el valor anterior en el nodo montado. El editor nativo sí reflejó el nuevo valor de `TextBox.Text`. El analizador inicial dejó pasar los 12 cambios tardíos de la primera batería.

**FW0007** avisa en el primer modificador tardío de cada cadena e incluye como ubicación secundaria la llamada que capturó el elemento. Por ejemplo, mueve `titulo.Font(20)` antes de `panel.Child(titulo)` o escribe `panel.Child(titulo.Font(20))`. Configurar el propio panel sigue siendo válido hasta que se capture. Agregar un hijo a un panel ya capturado también cambia solo las copias futuras.

**Alcance.** El [analizador](../../FluentWinUI.Analyzers/FluentAnalyzer.Captures.cs) sigue variables locales, parámetros por valor y alias directos en tramos lineales del mismo bloque. Reconoce varios hijos, colecciones y matrices en línea. No rastrea campos ni el contenido de colecciones guardadas en variables. Analiza cada bloque por separado y descarta el seguimiento ante bifurcaciones o llamadas a cierres que podrían sustituir la referencia. Permite reasignaciones, cambios de estado y eventos propios del editor nativo.

**Validación.** Al ampliar las [pruebas](../../tests/FluentWinUI.AnalyzerTests/Program.cs) se corrigieron dos falsos positivos tras sustituir un elemento desde una función local y un delegado. Pasaron 13 avisos FW0007 con gravedad, mensaje y ubicaciones del cambio y la captura comprobados, sin diagnósticos adicionales. [Check-FluentApi](../../tests/Check-FluentApi.ps1) validó cinco vistas y 15 diagnósticos, incluidos dos FW0007 elevados a error en el proyecto de prueba. Pasaron las regresiones de FW0006 y FW0002, las 75 cadenas tipadas y Smoke Release. La compilación x64 terminó con 0 advertencias y 0 errores.

### Tarea 6c · Colores literales

**Reproducción.** Antes del cambio, Roslyn compiló la batería sin señalar ninguno de los 49 colores inválidos. Las pruebas comparan 21 cadenas con [UiColor.Parse](../../FluentWinUI.Core/ElementStyle.cs) y comprueban los canales RGB y el alfa inicial.

**FW0008** es un error de compilación para argumentos de color constantes que el motor rechazaría. Usa `#RRGGBB` o `#AARRGGBB` con dígitos hexadecimales en mayúsculas o minúsculas. Por ejemplo, cambia `Background("#FFF")` por `Background("#FFFFFF")`. En `#80FF0000`, el primer par indica el alfa y el segundo el rojo.

El [analizador](../../FluentWinUI.Analyzers/FluentAnalyzer.Colors.cs) identifica el método y el parámetro que resolvió Roslyn. Cubre estilos, efectos, controles tipados, interruptores, formas de Skia, `UiColor.Parse` y paradas de degradado construidas directamente o por conversión de tuplas. Comprueba literales y expresiones constantes. Los valores dinámicos se siguen validando al ejecutar. Los textos, identificadores, colores de tema, argumentos opcionales nulos y métodos homónimos externos no generan FW0008.

**Validación.** Las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) verificaron 49 diagnósticos con ubicación exacta, gravedad y ambos formatos en el mensaje, sin diagnósticos adicionales. [Check-FluentApi](../../tests/Check-FluentApi.ps1) pasó con cinco vistas y 18 diagnósticos esperados, incluidos tres FW0008. Pasaron las regresiones de FW0002, FW0006 y FW0007, las 75 cadenas tipadas y Smoke en Release. La compilación x64 terminó con 0 advertencias y 0 errores.

### Tarea 6d · Plantillas de Grid

**Reproducción.** Se probaron 7 plantillas válidas y 21 inválidas en ambos ejes con el motor original. El analizador anterior dejó pasar los 47 casos inválidos de la batería de Roslyn.

**FW0009** señala cada argumento constante inválido de `Grid` en `FluentElement` y `ResponsiveLayout`. El error indica `columns` o `rows` y el primer tramo incorrecto, numerado desde 1. Para repartir el espacio restante junto a una columna fija, cambia `Grid("1fr, 200")` por `Grid("*, 200")`.

El motor y el analizador comparten la [validación de tramos](../../FluentWinUI.Core/GridTrackSyntax.cs). Se admiten tamaños no negativos en DIPs, `Auto` sin distinguir mayúsculas, `*` y pesos positivos como `2*`, separados por comas. Se rechazan los tramos vacíos, los valores no finitos o fuera de rango y los pesos nulos. Se pueden omitir las filas o pasar `rows: null`. Las plantillas dinámicas se validan en ejecución.

**Validación.** Las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) verificaron 47 errores FW0009 con ubicación exacta y sin diagnósticos adicionales. Se comprobó el eje y el índice con argumentos en orden inverso. [Check-FluentApi](../../tests/Check-FluentApi.ps1) pasó con cinco vistas y 20 diagnósticos esperados, incluidos dos FW0009. Pasaron Smoke Release y la compilación x64 con 0 advertencias y 0 errores. En CanteraStudio coincidieron los 1.492.224 píxeles al 200 % y ambas variantes registraron 0 B administrados en 128 dibujos calientes.

### Tarea 6e — Límites de tamaño contradictorios

**Reproducción.** La primera prueba detectó solo 2 de 15 contradicciones: las dos llamadas con un intervalo en una sola operación. El motor también rechaza límites separados incompatibles, por ejemplo, `Panel().MinWidth(200).MaxWidth(100)`. Reprodujimos un falso positivo adicional con un alias: si un método recibe el elemento por `ref` y reduce el mínimo, el máximo posterior sobre el alias puede ser válido.

**FW0005** detecta límites constantes invertidos en ambos ejes y en ambos órdenes, tanto en la misma cadena como entre llamadas lineales sobre la misma variable o sus alias directos. Para el ejemplo anterior, subraya `100`: cambia ese máximo a un valor de al menos 200 o reduce el mínimo. Las llamadas `Width(min, max)` y `Height(min, max)` sustituyen los dos límites del eje; `Width(valor)`, `Height(valor)` y `Size` no los sustituyen. Se conserva la precisión del motor: cada límite separado compara el nuevo `double` con el valor previo almacenado como `float`.

El [analizador de límites](../../FluentWinUI.Analyzers/FluentAnalyzer.Limits.cs) deja de inferir los límites ante configuración dinámica o código que puede cambiar el elemento, como bifurcaciones, `Style` o una llamada externa que lo recibe. Cuando se pasa por `ref`, invalida también los límites compartidos por los alias. Los casos que no se pueden demostrar estáticamente se siguen validando en ejecución.

**Validación.** Las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) pasaron con 15 errores FW0005 en las ubicaciones exactas, sin falsos positivos en los casos válidos, incluido el alias tras la llamada por `ref`. [Check-FluentApi](../../tests/Check-FluentApi.ps1) verificó 5 bloques de C# y 22 diagnósticos, 4 de ellos FW0005. Smoke Release pasó y la compilación x64 terminó con 0 advertencias y 0 errores. CanteraStudio mantuvo 93 y 21 cajas, 0 B administrados en 128 dibujos calientes por variante e igualdad de 1.492.224 píxeles al 200 %.

### Tarea 6f · IDs explícitos duplicados

**Reproducción.** El motor rechaza dos hijos con el mismo ID mediante comparación ordinal. La prueba ejecuta la colisión y comprueba que distintas mayúsculas o minúsculas se admiten.

**FW0010** señala el ID explícito duplicado y enlaza la primera aparición mediante una ubicación adicional. Por ejemplo: `Panel("parent").Child(Button("save"), TextBox("save", "Name"))`. Se reconocen argumentos nombrados, constantes de cadena, colecciones inline y llamadas consecutivas a `Child`, incluidas las pilas de `UI`. El análisis es deliberadamente conservador: no adivina IDs implícitos, valores dinámicos, alias, ramas ni montajes en sentencias separadas. No cambia la validación del motor ni introduce un cambio de nombre automático.

**Validación en la nube (Linux).** AnalyzerTests verificó 8 errores FW0010 con ubicación exacta y sus primeras apariciones, sin diagnósticos adicionales. Check-FluentApi compiló y ejecutó 5 bloques y verificó 24 diagnósticos (2 FW0010). Smoke Release pasó; la comprobación de un archivo de fuente Consolas se omitió porque no está disponible en Linux. En CanteraStudio, con la biblioteca nativa Linux de SkiaSharp de la misma versión, coincidieron 1.492.224 píxeles al 200 %, con 93/21 cajas y 48/0 B administrados en 128 dibujos calientes en esta ejecución. No son mediciones de Windows. No cambiaron el motor, GPU/Raster, paquetes ni frameworks.

Validación completada en Windows. Véase el registro final.

### Tarea 7a · Encadenamiento tipado

**Reproducción.** En el snapshot heredado, `Cursor`, `Gap`, `Rotate`, `Italic`, `WrapText` y `Gradient` ya conservaban el tipo; no se reemplazaron. La nueva [prueba de consumo](../../tests/FluentWinUI.Smoke/Program.FluentApi.cs) sí reprodujo seis CS1061 al encadenar otros modificadores antes de `OnChange`, `OnSelect` o `Placeholder`.

**Decisión.** Una extensión genérica del mismo nombre no gana contra el método de instancia; quitar este último rompería los consumidores ya compilados. Un generador evitaría olvidos, pero exigiría reproducir firmas y valores predeterminados y distribuir o mantener el generador. Para estas dos familias se completó el patrón existente `FluentControl<T>`: siete reenvíos a la implementación base y devolución de la misma instancia, sin envoltorios ni nuevas dependencias. Son `Translate(x,y)`, `Translate(offset)`, `Pivot`, `FontFile`, `LineHeight`, `LetterSpacing` y `TextAlign`. Mantener los reenvíos al añadir sobrecargas es el coste de esta decisión. No se tocaron métodos base, alias ni la API específica de cada control.

La prueba usa las fábricas públicas con métodos nombrados y seis tipos concretos. Monta las cadenas, comprueba la traslación, el pivote, el estilo de texto y que al activar el interruptor se llama una sola vez a su manejador. La cobertura declarada es de transformaciones y tipografía, no de todos los modificadores de `FluentElement`.

**Validación en nube (Linux).** AnalyzerTests pasó las 75 cadenas heredadas y sus pruebas de diagnósticos. Check-FluentApi compiló y ejercitó los 5 bloques y validó 24 diagnósticos. Smoke Release pasó con los seis controles nuevos y sin advertencias de compilación; la prueba de archivo Consolas se omitió en Linux. CanteraStudio `--measure`: 93/21 cajas, 48/0 B administrados por variante en 128 dibujos calientes y 1.492.224 píxeles iguales al 200 %. Se usó compilación serial de proyectos (`-m:1`) en el entorno Linux.

Validación completada en Windows. Véase el registro final.


### Tarea 7b · Nombres y compatibilidad

**Decisión.** La guía prioriza una escritura por intención: `Panel`, `Background`, `Color`, `BorderRadius`, `Font`, `Wrap` y `Ellipsis`. Se mantienen las firmas públicas: deprecar nombres ahora añade advertencias a consumidores (y puede romper sus builds con advertencias como errores), sin medir aún un beneficio adicional. Las alternativas documentadas permiten leer el código existente, no son nuevas formas obligatorias de escribirlo. Se conserva `UseButtonTheme(variant)` para selección dinámica. `FlowGrow` no es equivalente a `Grow`: el primero no escribe el peso de stack. Tampoco se elimina la sobrecarga de `OnClickAsync` con token y observador.

**Validación en nube (Linux).** La prueba monta el estilo con ambos vocabularios y compara sus propiedades. Comprueba que los dos nombres de clic con `Task` ejecutan y observan el mismo método nombrado, y que la alternativa cancelable entrega el token, avisa que está ejecutándose y termina con estado cancelado. Smoke Release pasó, incluida la regresión de `Grow` frente a `FlowGrow`. Check-FluentApi ejercitó 5 bloques y 24 diagnósticos, y pasaron las regresiones de Roslyn. Sin cambios en las firmas ni en el motor.


### Tarea 8b · Galería de ejemplo

**Cambios.** `HomePage.cs` y su dibujo parcial pasan de 38 llamadas a `Apply` a una sola. Las secciones devuelven elementos configurados y `Child` los agrega en orden; se mantienen IDs, textos, estilos, materiales y tamaños. El único `Apply(this)` deliberado conecta la raíz: el host captura `Add` durante Hot Reload local, mientras que `Mount` está conectado directamente a la escena activa. No se modifican el host, los perfiles ni los backends. Los manejadores de la galería tienen nombre; las dos acciones de diagnóstico que esperaban tareas pasan por `OnClick` con retorno `Task` observado. Sigue intacto el evento nativo de cierre de cada ventana.

**Validación en nube (Linux).** Compilaron el antes y el después con Roslyn y el analizador, sin errores ni advertencias. Se usó un adaptador de prueba solo para la frontera WinUI y el mismo motor Core/Skia real en ambos casos. Coincidieron el orden, geometría y recorte de las 79 cajas y el hash del framebuffer en 18 comparaciones: 3 ventanas al 100/125/200 %, tema claro y oscuro, antes y después de interactuar. Se probaron guardado, habilitación, deslizador/progreso, menú y cambios de backend/perfil, arrastre del rombo y la URI de configuración con adaptadores de prueba. No se ejecutó ninguna operación del sistema Windows desde Linux.

Validación completada en Windows. Véase el registro final.


### Tarea 8c · Distribución

**Paquete portátil.** `FluentWinUI.Core` incluye `FluentWinUI.Analyzers.dll` como analizador C# al empaquetar. No hay referencia de runtime al analizador ni paquete de análisis separado obligatorio. Se conserva la separación entre diagnósticos y correcciones de Visual Studio. [Check-FluentPackage](../../tests/Check-FluentPackage.ps1) verifica el contenido del paquete, usa un consumidor nuevo con solo `PackageReference` y una caché vacía, y restaura exclusivamente desde el feed local temporal. En Linux, la variante válida compiló con 0 advertencias y 0 errores y ejecutó el botón una vez; la variante con IDs hermanos repetidos no compiló por FW0010, sin otros códigos de error. No se publicó ningún paquete.

**Host WinUI.** [Distribución](DISTRIBUCION.md) enumera los accesos internos desde la galería y el arranque, sondas parciales, atributos de ensamblado, recursos nativos por RID y pruebas previas a extraer `FluentWinUI.Hosting.WinUI`. No se mueve el host en este cambio: la evaluación identificó qué debe conservarse y qué exige pruebas reales de WinUI/GPU, MSIX y aplicaciones sin empaquetar. Sin cambios de versiones ni frameworks.


### Verificación acumulada del candidato de nube

Pasaron Check-FluentApi (5 ejemplos y 24 diagnósticos), AnalyzerTests (incluidos
8 FW0010 exactos), Smoke Release y Check-FluentPackage. Se repitió CanteraStudio:
93/21 cajas, 48/0 B administrados en 128 dibujos calientes y coincidencia de
1.492.224 píxeles al 200 %. Son resultados del entorno Linux; solo se omitió en
Smoke el archivo de fuente Consolas no disponible allí.

### Validación en Windows · 31 de diciembre de 2026

**16/16 tareas verificadas.** Se contrastaron los 224 archivos de la base 6e y los 14 del candidato (11 reemplazos y 3 altas). La revisión se hizo fuera del árbol de trabajo, con los cambios locales de GPU y Raster intactos.

- Check-FluentApi ejecutó 5 bloques y verificó 24 diagnósticos. AnalyzerTests confirmó las 8 ubicaciones de FW0010 y las 15 de FW0005 sin diagnósticos adicionales en esos casos. Pasaron Smoke Release y la compilación WinUI x64 con 0 errores y 0 advertencias.
- CanteraStudio midió 6.621.728 y 1.444.608 B administrados en 32 construcciones, 93 y 21 cajas, y 0 B administrados en 128 dibujos calientes por variante. Coincidieron 1.492.224 píxeles al 200 %.
- Check-FluentPackage ejecutó el consumidor válido desde un feed local y rechazó el inválido únicamente con FW0010. No se publicó ningún paquete. La separación del host queda como evaluación.
- WinUI al 125 % confirmó Raster y GPU efectivos y 0 cuadros nuevos en 500 ms de reposo. Pasaron el launcher y la animación con ambos motores, con suspensión al minimizar u ocultar y 15 cuadros en unos 0,51 s en ahorro. Entrada completó 512 pasos por caso (Tab, retroceso, flechas y puntero) y 120 de pintura en cada motor. Una ejecución Raster excedió el tiempo y registró un fallo de foco en el paso 288 al solaparse las pruebas. No se reprodujo en tres ejecuciones completas con informes conservados.
- Capturas de la galería en tema oscuro a 1139 × 574. Se revisaron la alternativa Raster al acrílico y el acrílico en GPU, el menú, la lista de 100.000 filas, el arrastre del rombo, el diálogo de diagnóstico y la apertura de Configuración. Se pulsó Notificación sin error visible. No se verificó la entrega del aviso ni su reactivación.
- Una sonda temporal invocó el manejador de Hot Reload en Debug en ambos motores. La raíz cambió sin duplicarse y se conservaron el interruptor activado, el valor 70 y el foco del deslizador. No se probó la edición desde Visual Studio ni otra escala del escritorio.
