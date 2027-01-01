# Integrar sin pisar el trabajo local

Base obligatoria: candidato global con árbol Git `628ed84d09b9d061570bc177d16ecf54ef4f7f32`, ZIP fuente SHA-256 `7d1379e60e655fb83186f17884719a1d9aec3a847affab6eb51e980349242f76`. Deriva del commit `9f012c6babf57b2909df8fca2d15a1c9582f9dd2` en `review/fluent-stabilization-nuget`; ese commit por sí solo NO contiene el candidato completo.

1. Extrae el delta FUERA del checkout. No cambies de rama, limpies ni hagas reset en un directorio que otro agente está usando. Usa un worktree/rama de integración local sobre el candidato correcto.
2. Desde la carpeta del delta: `python aplicar_delta.py RUTA_CHECKOUT`. Solo comprueba hashes. Si coincide: `python aplicar_delta.py RUTA_CHECKOUT --apply`. Verifica la base completa y cada payload; solo crea archivos ausentes. No elimina ni reemplaza archivos diferentes, aunque exista --apply. Si Astra local modificó algún archivo base, se detiene: compara ese cambio entre los dos responsables y prepara una nueva integración aislada; no lo fuerces. Las adiciones de otra rama que no colisionen son admisibles.
3. Referencia FluentWinUI.Presets.WinUI (o Presets en portable), sin modificar el .slnx compartido. Las cinco rutas del manifiesto son nuevas; no hay cambios al contrato binario existente de Core/Skia. Asignar cualquier futura modificación de solución a un único integrador.
4. `dotnet run --project tests/FluentWinUI.Presets.Tests -c Release`; opcional: `-- carpeta-evidencia` para PNG y cuadros del video. `dotnet run --project tests/FluentWinUI.Smoke -c Release` para regresiones.
5. En Visual Studio 18: probar esta galería, dos backends, consumidor packaged/unpackaged, mouse/touch, interrupciones, resize/DPI, cierre a mitad de animación, Ctrl+K/editor, menú contextual, Narrador y reducción de movimiento. Anotar tiempos del primer frame, p50/p95 y memoria. Solo entonces considerar merge. Nada publicado en GitHub/NuGet en esta entrega.

Prueba cruzada opcional cuando el módulo hermano FluentWinUI.TextPresets esté presente en este mismo checkout:
~~~powershell
dotnet run --project tests/FluentWinUI.Presets.Tests/CrossStage -c Release
~~~
Verifica la misma etiqueta animada «hero» dentro de dos páginas, sin ejecutar la fábrica saliente de nuevo. Si tu integración usa un reloj común, avanza los dos stages con el mismo delta y para cuando los dos estén inactivos.

Los adaptadores WinUI de página, menú y texto usan el mismo reloj de animación de su `FluentHost`: Performance sigue las oportunidades del compositor; BatterySaver apunta a 30 FPS. No hay un temporizador fijo de 16 ms por adaptador. La entrada, la resolución, las preferencias de movimiento reducido y la duración real activa se conservan. Para validar el reloj compartido, ejecutar `dotnet run --project tests/FluentWinUI.AnimationTicks.Tests -c Release`.
