# Referencia de FluentWinForms

Revisión de cuatro archivos en el commit `b80b5d2`. [Código original](https://github.com/diegoxd12wee436/FluentWinForms/tree/b80b5d2924176fe18deef2117ca1fe7120b94abf)

| Archivo | Patrón a conservar | Adaptación en FluentWinUI | Cómo verificar |
| --- | --- | --- | --- |
| `README.md` | Crear controles y efectos mediante C# encadenado. | Usar `Design(id)` y `Apply(padre)` para escenas Skia. Limitar el blur al área del elemento. | Montar Guardar y comparar píxeles dentro y fuera del blur. |
| `RenderNode.cs` | Separar árbol, estilo, composición y layout adaptable. | Usar IDs únicos entre hermanos y coordenadas lógicas en Core. | Cambiar de ancho y comprobar reflujo, recorte y clic en la nueva posición. |
| `ControlBuilder.cs` | Presets y operaciones pequeñas como fuente, estados, sombra y glow. | Compartir el mismo modelo de estilos entre `Design`, `Button` y `Panel`. Usar una sola llamada `Animate(curva, duración)`. | Componer el mismo control por ambas entradas y contrastar geometría, apariencia y evento. |
| `AnimationManager.cs` | Reloj monotónico e invalidación al necesitar un cuadro. | Avanzar las transiciones con `TimeProvider` y conectar el reloj del host mientras haya actividad. | Invertir hover a mitad del trayecto con reloj simulado y medir los cuadros nuevos en reposo. |
