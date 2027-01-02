# Lagrange: observatorio solar / consola de carga

Ejemplo funcional y ficticio de UI tipo videojuego, no simulación espacial. El árbol de interfaz
se escribe en **Lagrange.cs** exclusivamente usando la API Fluent pública. **Atlas.cs** dibuja
un único atlas original de 224×96 al iniciar (96×96 de marco, cuatro sprites de 32×32).
El motor muestra los sprites con Atlas y conserva el grosor de las esquinas con NineSlice.

- Arrastra Prism-07 al puesto incompatible: el preview indica rechazo sin resaltar el destino y no cambia el inventario.
- Arrástralo a Spectral: se instala una vez, se retira la tarjeta de cargo, Charge cambia a 92%,
  Energy a 48% y el rastro dorado de daño/consumo desaparece al terminar.
- Relay-12 únicamente entra a Auxiliary; el Sample no tiene destino compatible.
- Calibrate es un botón real que actualiza la reserva; el campo de partículas es decorativo.
- En raster, el HUD y la interacción permanecen funcionales sin calcular partículas en CPU.

Runner reproducible, 900×560 DIP: crea RenderScene y SkiaRenderer, dispara el mismo Press/Move/Release
que usan los hosts, escucha LayoutInvalidated de los State y captura superficies reales. No abre
una ventana ni mide GPU física. El backend GL de la evidencia usa Mesa llvmpipe en Linux,
activado deliberadamente para prueba de SkSL; no afirma hardware, FPS o VRAM en Windows.

Desde la raíz del repositorio, ejecuta el proyecto de muestra:

```sh
dotnet run -c Release --project samples/LagrangeProof -- ./evidence
# Linux con EGL/GLES Mesa:
dotnet run -c Release --project samples/LagrangeProof -- --gl ./evidence
```

Si el paquete se ejecuta fuera del repo:
```sh
dotnet run -c Release --project LagrangeProof.csproj -p:R16Source=/ruta/FluentWinUI -- ./evidence
```

No subir PNGs, bin, obj ni checkout duplicado a Git. Los PNG se generan con el runner.
