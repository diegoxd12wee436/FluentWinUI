# Partículas decorativas sin simulación (C#)

Una pequeña capa de luces sobre el fondo de una tarjeta, sin crear controles, texturas,
listas de partículas ni callbacks de animación:

```csharp
Panel("aurora")
    .Size(300, 180).Round(18).Bg("#19374B")
    .Particles("#D5C7E8FF", spacing: 24, speed: 16)
    .Child(Text("AURORA", 24, TextWeight.Bold, "#EFF9FF"));
```

`spacing`: tamaño de la celda en DIPs (16–128). `speed`: velocidad vertical en DIPs/s (0–128).
Velocidad cero conserva el efecto estático en GPU. El canal alfa regula intensidad.
Se dibuja por encima del fondo y debajo de texto y descendientes; no añade hit targets.
Un color completamente transparente desactiva el efecto.

El host WinUI Auto/Performance intenta su ruta de hardware existente para regiones visibles
dentro del presupuesto. Ahorro, raster, software GL, alto contraste, movimiento reducido,
o falta del contexto/shader: se conserva el fondo authored sin partículas. No se emula con CPU.
Los hosts personalizados sólo activan `SkiaRenderer.AllowGpuParticles` si comprobaron que su
contexto Ganesh corre en hardware. En Linux, la suite usa explícitamente Mesa de software sólo
para comprobar que compila y renderiza la misma ruta de shader.

SkSL calcula la contribución de una celda por fragmento; no hay bucle de partículas (GPU ni CPU).
Un shader por tonalidad, máximo cuatro tonalidades en caché; sin cambios de uniformes/shaders
cada cuadro, sólo fase/transformación. Máximo cuatro capas, 1.048.576 píxeles por capa y 2.097.152
píxeles conservadores por cuadro completo. La medición de visibilidad usa clip/layout y ocultación
certificada por el motor; no es una detección general por píxel de toda oclusión o máscara.

La caché se libera al desactivar/ocultar el renderer, desmontar la vista y dibujar la siguiente
escena, o disponer el renderer. El host comparte los límites entre fondo y contenido.
El efecto no se ejecuta en las capturas de transición compartida. En este caso se navega directamente.

Prueba portable:
`dotnet run -c Release --project tests/FluentWinUI.Particles.Tests -- --gl ./evidence`.
En Windows/Raster, omite `--gl`. La prueba Linux GL requiere EGL Mesa existente.
No demuestra GPU física WinUI, consumo real de VRAM ni FPS de Windows.
