# Máscaras y composición de grupo

Un contenedor puede recortar de una vez su fondo, sus hijos y sus textos. No tienes que dibujar la figura ni programar cómo se comprueba el clic.

```csharp
using FluentWinUI.Core;
using static FluentWinUI.Core.FluentElement;

var portada = Panel("portada").Size(220, 140).Overlay()
    .Mask(GroupMask.Ellipse)
    .Child(Panel("color").Size(220, 140).Background("#6747E8"),
           UI.Text("Eclipse").Color("#FFFFFF").Center());
```

- **Forma:** `GroupMask.Rectangle`, `Ellipse`, `Diamond` o un polígono. Ejemplo: `GroupMask.Polygon((0,0), (1,0), (1,.45f), (.45f,.45f), (.45f,1), (0,1))` recorta la esquina inferior derecha. Cada par equivale a una fracción (0–1) de la anchura y la altura. Reutiliza la misma forma. Con `.Mask(null)` se quita la máscara explícita.
- **Mezcla:** `.Blend(GroupBlend.Multiply)` mezcla el resultado de todos los hijos con lo que hay debajo. También hay `Screen`, `Overlay`, `Darken`, `Lighten` y `Difference`. `Normal` es el valor inicial. Para grupos con efectos se utiliza el rectángulo del elemento si no hay forma explícita.
- **Desenfoque del contenido:** `.GroupBlur(3)` suaviza los píxeles del grupo (sigma en DIP, entre 0 y 32). No desenfoca lo que hay detrás; para eso ya existe `.Glass(...)`. El efecto no sale de los límites del grupo.
- **Interacción:** un clic en una esquina transparente no pulsa el hijo. Los controles totalmente fuera de una máscara no se enfocan con el teclado. Las máscaras pueden anidarse y seguir planos proyectados 2.5D. Un efecto únicamente de pintura (`.Translate`, por ejemplo) mueve ese dibujo dentro del recorte; no mueve el layout ni la zona interactiva.
- **Coste:** el recorte geométrico no pide una superficie al motor. Mezclar/desenfocar sí usa una capa aislada, presupuestada por su zona visible en píxeles físicos, no por el tamaño completo del documento. El tamaño de la caché de polígonos y filtros es limitado. Si no cabe, se conserva el recorte, pero se usa pintura normal; consulta `renderer.GroupEffectFallbacks` después de dibujar. Los grupos con máscara se repintan completos en vez de reutilizar una región potencialmente desactualizada.
- **Límites:** si un grupo contiene un editor de texto nativo montado, se omite la composición del grupo completo para que la ventana del editor, su caret y sus clics sigan coincidiendo. Consulta `scene.FlattenedEditorCompositions` tras el layout. Los popups viven en su propia capa, no son píxeles físicos del elemento que los abre. No se implementan máscaras de opacidad a partir de una imagen, curvas Bézier arbitrarias, ni todos los modos de mezcla de otros editores.
