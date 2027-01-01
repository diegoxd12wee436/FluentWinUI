# Goal 13A — Chart V2 compacta: implementación aislada

## Contrato público

Usar el namespace normal `FluentWinUI.Core` (las operaciones de Chart son extensiones en él).
La fachada estática canónica del Goal 11B reenvía estas dos fábricas:

~~~csharp
ChartFactory.Chart(params ReadOnlySpan<double> values)
ChartFactory.Chart(string id, params ReadOnlySpan<double> values)
~~~

Con el import estático de la fachada:

~~~csharp
Chart(30,50,43,70).Bars()
Chart([30,50,43,70]).Line().Points()
Chart(30,50,43,70).Percent().Bars().Line().Axes("LUN","MAR","MIÉ","JUE")
~~~

- Los valores son números reales, no coordenadas. Se rechazan NaN/Infinity; la fábrica copia el span antes de que expire. Admite datos vacíos, una muestra, valores negativos, constantes, subnormales y extremos finitos.
- Visualización implícita inicial: línea. La primera selección `Bars/Line/Points` reemplaza el tipo inicial; siguientes selecciones agregan marcas del mismo dato, y repetir un tipo actualiza su estilo sin duplicarlo. Una muestra de línea se marca con el color de Line y diámetro igual a su ancho, incluso con Bars. Si se configuraron Points explícitos, solo se dibuja su marcador, con su propio estilo y sin duplicar el de Line.
- La escala automática de barras incluye cero; la escala automática de línea/puntos tiene margen cuando se puede representar. Sin conversión implícita de unidades. `Percent()` valida 0..100 y usa ejes con %. `Domain(min,max)` elige una escala numérica creciente explícita; valores fuera del dominio se dibujan en el borde. El dominio explícito sustituye el modo porcentaje.
- Ejes numéricos calculados. `Axes("A","B",...)` exige una etiqueta por dato; captura strings. Etiquetas muy largas tienen indicador de truncado a 128 caracteres y los candidatos a pintar están acotados a 32 por frame; se omiten labels que solapen. `Axes(false)` oculta labels sin desactivar grid.
- `GridLines(lines:4,color:"#2A3448",inset:6)` es el nombre deliberado: `.Grid()` ya existe para **layout** y se resolvería como método de instancia para un argumento numérico (rompe el sentido de gráfico). 0 oculta grid/ticks; 1..64 líneas admitidas.
- `PlotInsets(left,top,right,bottom)`, `Bars(width,color,radius)`, `Bars(width,from,to,angle,radius)`, `Bars(width,LinearGradient,radius)`, `Line(color,width)`, `Points(color,radius)`, y `Order(PlotOrder.ByPoint|BySeries)` para preservar control fino. Los argumentos de color son opcionales/literales y los defaults usan paleta actual. El alto inicial es 140 DIP, ajustable por Height.
- Chart es una única caja Fluent que reusa layout, clip, hit/transform 2.5D, retained/full y acciones ordinarias. Un nombre accesible acotado describe cantidad y primeras 12 muestras; no hay aún navegación/tooltip de dato individual.
- Las operaciones de Chart arrojan una excepción clara si se aplican a un elemento que no fue creado por Chart. Devuelven FluentElement para seguir usando la cadena normal de layout, color, geometría, Apply y Child sin duplicar firmas de todos los builders.

### Paridad específica con dashboard v5

~~~csharp
static readonly double[] ChartLevels = [.30,.50,.43,.70,.62,.84,.91];
Chart("graph", ChartLevels).Height(138).Domain(0,1)
    .PlotInsets(12,6,24,6).Axes(false).GridLines(4,"#2A3448",6)
    .Bars(16,"#62DABA","#235C62",angle:90,radius:5)
    .Line("#B1F6DE",2).Points("#D9FFF4",3).Order(PlotOrder.ByPoint);
~~~

La fórmula y orden de pintura reproducen el callback original; los rótulos de días externos de la galería quedan igual en ambos lados de la comparación. No se convierte la UI real en una receta.

## Implementación

- Core `ChartFactory.cs`: snapshot inmutable sin dependencia Skia, espec de escala y estilos validada al componer; un nuevo target versioned por cada cambio de builder. Capturar en Child/Apply no retiene datos de entrada mutables ni permite modificar snapshots anteriores.
- Skia `SkiaRenderer.Chart.cs`: pintado dentro del mismo clip/transforms de DrawCustom; barra con gradiente existente, stroke/point, grid, ejes y labels. Caché de medidas/blobs de texto acotada a 512 entradas, evicción/dispose de recursos nativos, misma fuente/fallback del texto UI.
- Skia `SkiaRenderer.cs`: mínimo dispatch de chart y liberación de caché; callbacks legacy siguen funcionando. No cambia TargetFramework, versión de paquetes ni backend.
- Smoke `Program.CompactChart.cs`: prueba real de API, paridad exacta, modalidades/theme, captura, datos adversariales, asignación y PNG opcional. El integrador debe invocar `CheckCompactChart()` antes del resto de Smoke y puede reconocer `--compact-chart`.

## Pendientes fuera de 13A

No añadir todavía Tooltip por dato, interacción/selección/foco/UIA item-level, datos dinámicos ligados a un buffer versionado, múltiples series con datos distintos, tipos fecha/categoría como datos independientes, LOD/downsampling extrema ni motor 3D. Las marcas se aplican al mismo conjunto de valores. Los 0 B medidos de render caliente son GC gestionado para los dos casos probados (no RAM total, ni construcción ni cold-cache, ni miles de labels distintos). La caché es acotada. Tomar resultados físicos WinUI/GPU/MSIX de los gates integrados, no de esta prueba headless Linux Raster.
