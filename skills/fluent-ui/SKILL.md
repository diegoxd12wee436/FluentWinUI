---
name: fluent-ui
description: Crea interfaces Windows en C# con FluentWinUI. Usa la API compacta para layout, controles, estado, gráficos y efectos; consulta sólo los temas necesarios y verifica los cambios.
---

# FluentWinUI

Importa sólo las fábricas compactas. Un árbol describe la UI; el motor pinta con Skia. Ejemplo completo de una vista reutilizable:

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

sealed class Perfil
{
    readonly State<string> estado = new("Pendiente");
    public FluentElement Build() => VStack(gap: 12,
        Title("Perfil"),
        TextBox("name", "Nombre").Placeholder("Tu nombre"),
        Text(estado, id: "status"),
        Button("Guardar", Guardar, id: "save").Accent().BorderRadius(12)
    ).Pad(16);

    void Guardar() => estado.Value = "Guardado";
}
```

En una Window existente de WinUI, agrega `using FluentWinUI.Hosting;`, conserva la instancia de Perfil y usa `perfil.Build().Apply(this)` después de InitializeComponent. Si la ventana ya tiene contenido, apunta a un Grid vacío. Para una prueba portable, monta en RenderScene y Arrange(ancho, alto).

- Configura hijos antes de Child o Apply; ambos capturan el árbol. No mezcles imports estáticos anteriores.
- Botón: el texto es visible. Define id estable si la etiqueta cambia, se repite o necesitas buscarla. En Toggle y TextBox el primer argumento es id.
- Prefiere State<T> en el hilo UI y métodos con nombre: OnClick admite Task; OnChange es síncrono. Un State montado rechaza escrituras desde otro hilo; usa el dispatcher de UI.
- Usa VStack/HStack, gap entre hijos y Pad dentro. Grow reparte espacio. Center() centra ambos ejes. Place sólo dentro de Overlay. Medidas en DIP; la raíz sin tamaño fijo llena el área cliente.
- Text mide su fuente; no le impongas Height salvo necesidad. Usa Wrap o Ellipsis para textos largos.
- Usa colores de tema o #RRGGBB/#AARRGGBB. Bg y Color fijan fondo/texto; BorderRadius redondea.
- Lista de texto: `TextRows("rows", nombres, 36).Height(180)`. Lista con estado por elemento: List(id, datos, Row, alto, Key), claves únicas.
- Gráfico: `Chart(30,50,43,70).Bars().Height(130)`. Los datos no son coordenadas.
- No inventes métodos ni sobrecargas. Revisa [el índice de temas](../../llms.txt) y el manifiesto [compact-api.json](../../docs/api/compact-api.json) sólo para el miembro que necesitas. Verifica compilación, estado, interacciones y diseño a varios tamaños.

Para nuevas capacidades, mantén el ejemplo y las firmas verificados, no cargues dependencias avanzadas por defecto. No declares equivalencia GPU o WinUI física basándote sólo en el raster portable.

## Comprueba tu pantalla

Para C# de confianza, crea Screen.cs con una clase pública estática Preview y un método público estático FluentElement Build(). Compila DevTools una vez: `dotnet build tools/FluentWinUI.DevTools -c Release`. Luego:

`dotnet run --project tools/FluentWinUI.DevTools -c Release --no-build -- preview Screen.cs --output screen.png`

Lee el JSON de diagnóstico, corrige y revisa el PNG. Usa check en lugar de preview y omite --output para validar sin archivo. [Opciones](../../tools/FluentWinUI.DevTools/README.md). Sólo raster; la interacción nativa requiere Windows.
