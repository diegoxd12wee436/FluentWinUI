# Movimiento, dibujo y HUD

Usa las fábricas de [Fluent](../../skills/fluent-ui/SKILL.md) y añade sólo los efectos que necesites. Ejemplos compilados por Check-FluentApi.

```csharp
using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;

sealed class MotionPaintExample
{
    readonly State<bool> selected = new(false);
    readonly State<double> angle = new(0);
    void Select() => selected.Value = !selected.Value;
    void Turn(double value) => angle.Value = value;

    public FluentElement Build() => VStack(gap: 12,
        Button("Seleccionar", Select),
        Card("active").Size(140, 90).Enter(Entrance.Pop)
            .AnimateOnChange(selected, MotionProperty.Scale, whenTrue: 1.08, whenFalse: 1),
        Card("tilted").Size(160, 120).Perspective(400)
            .AnimateOnChange(angle, MotionProperty.RotateY, ms: 320)
            .Child(Text("Aurora", size: 24).Center().Depth(20)),
        ValueSlider("angle", 0, min: -45, max: 45).OnChange(Turn),
        Card("product").Child(Text("Frente")).Back(Text("Reverso")).FlipOnClick(),
        Cube(72).Rotate(x: 18).Rotate(y: Motion.Loop(0, 360, 6)),
        Panel("keyframes").Size(80, 32).Opacity(Motion.Keyframes((0, 0), (200, 1))),
        Panel("insignia").Size(160, 100).Animate(seconds: 2).Shapes(d =>
            d.Gradient(0, 0, d.Width, d.Height, "#154666", "#097C75", radius: 12)
             .Circle(d.X(50), d.Y(50), d.Radius(18), "#FFFFFF")
             .Arc(d.X(50), d.Y(50), 24, -90, 360 * d.Progress, "#81F4ED", 3)),
        HStack(gap: 12,
            ProgressBar("health", .85).Size(150, 12)
                .Segments(10, gap: 3).ProgressColors("#76DAB4", "#263B42"),
            ProgressRing("cooldown", .4).Size(56)
                .Arc(start: -130, sweep: 260, thickness: 6).Segments(8, gap: 2)));
}
```

## Reglas de movimiento

- Rotate(45), Scale y Translate pintan en 2D sin cambiar el área de entrada. Rotate(x: 20), Rotate(y: 30) y MotionProperty.RotateX/RotateY proyectan el plano en 2.5D con hit testing. No son un motor 3D de modelos; los planos de hermanos comparten cámara. Depth usa DIP; Pivot usa proporciones [0,1]. Perspective fija distancia en DIP.
- RotateOnHover sigue el puntero; el giro fijo usa RotateOnHover(x: 12, y: -18). Back define la cara posterior; FlipOnClick/FlipOnHover requiere que exista. Un Scroll independiente por cara.
- Motion.Loop, Motion.PingPong y Motion.Delay expresan segundos. Motion.Keyframes usa milisegundos ordenados desde 0, valor y curva opcional del tramo. Una secuencia finita libera la demanda de cuadros y conserva su última pose aun al desactivar y reactivar el movimiento. Una secuencia interrumpida o repetitiva conserva su política de reinicio.
- AnimateOnChange usa State<double> o State<bool>, ms en milisegundos: traslación en DIP, ángulos en grados, escala positiva, opacidad 0–1. Al retarget parte del valor alcanzado; la curva predeterminada es Spring. Enter(Fade/Pop/Rise/Bounce) se ejecuta al pintar tras montar, sin reloj privado. Movimiento reducido detiene la animación en su estado seguro.
- Animar Opacity a cero no cambia visibilidad ni hit. Usa Visible o recomposición para quitar controles. No existe desmontaje diferido automático. No combines RichText con enlaces con animaciones geométricas de sólo pintura; las opacidades y proyecciones reales sí están permitidas.

## Dibujo y HUD

- Shapes recibe el espacio local; Width/Height son DIP y X/Y/Radius usan porcentajes. Animate sólo para ilustraciones que cambian: un dibujo estático no necesita reloj. Draw ofrece el lienzo Skia. Reúsalos para decoración no interactiva.
- Image(path, ImageFit.Contain) admite una imagen local, y Shapes permite Svg(...) y Path(...) para trazados. Si reemplazas un recurso, invalídalo mediante el host/renderer.
- ProgressBar y ProgressRing usan progreso 0–1 o null para indeterminado. Pueden usar State<double> y State<double?>, dirección, segmentos, colores, pista/Trail y Arc; consulta la firma concreta antes de usarla.

Consulta [las transiciones y menús](../presets/PRESETS.md) y [presets de texto](../text-presets/GUIA.md) para efectos ya implementados.
