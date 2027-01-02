# Una portada que viaja entre pantallas (C#)

En ambas páginas, dale a la portada el mismo **ID explícito y único**, por ejemplo `Panel("portada")`. El contenedor, posición, tamaño, color y contenido pueden ser distintos. Para abrir la ficha:

```csharp
stage.Show(Album);
stage.TransitionShared(Ficha, "portada"); // 380 ms; la duración es opcional
```

Ejemplo completo: **Atlas → Ver los 20 menús → Ver portada compartida → Abrir portada**. Solo se anima la pareja indicada. El resto de la ficha aparece de inmediato; no es un morph de todos los nodos ni interpolación semántica de fuentes o rutas SVG. La portada se dibuja sobre la ficha mientras viaja. Al aterrizar se monta la ficha real y vuelve a aceptar clics y foco.

El host WinUI usa el estado ya dispuesto (scroll/valores actuales). Si montas tu propio host con `RenderScene`, indica `stage.SharedSourceScene = () => scene;` después de disponerla. Sin esta opción se calcula el origen desde el árbol declarativo guardado; no se vuelve a ejecutar la fábrica original.

Las dos imágenes RGBA son **recortes del elemento y sus hijos**. El fondo de destino queda como comandos de dibujo, no como captura a pantalla completa. Si el origen/destino supera un megapíxel, el compuesto intermedio excedería ese presupuesto, falta el ID, hay un ID ambiguo, proyección compleja, un editor nativo visible, una máscara de composición no transportable o un desenfoque que necesita leer el fondo de la página, se usa navegación directa. `LastFallback` explica la razón; `SharedPixelBytes` mide únicamente los dos recortes, no memoria total. Cambio de DPI, tamaño, tema, navegación o movimiento reducido libera la transición.
