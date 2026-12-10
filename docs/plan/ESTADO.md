# Estado de FluentWinUI

## Base publicada

- `FluentWinUI.Core` define la API fluida, el árbol, layout adaptable, puntero, animación y tipografía.
- `FluentWinUI.Skia` dibuja texto, imágenes y materiales, con caché de píxeles de 32 MiB.
- `FluentWinUI` aloja la escena en WinUI y selecciona raster o GPU. Incluye el laboratorio de materiales.
- `tests/FluentWinUI.Smoke` verifica sin ventana el dibujo, la interacción y el layout.
- El scroll virtualizado y la galería están en desarrollo local.

## Mediciones registradas

| WinUI x64 en Intel UHD | RAM privada | Caché GPU de Skia |
| --- | ---: | ---: |
| Debug Auto/GPU | 74.8 MiB | 9.09 MiB |
| Debug Raster | 48.7 MiB | 0 MiB |
| Release Auto/GPU, 3 arranques | 71.1 MiB (69.9–71.9) | 9.09 MiB |
| Release Raster, 3 arranques | 44.6 MiB (44.5–61.8) | 0 MiB |

Ambos modos dibujaron cero cuadros en 500 ms de reposo. El renderer raster registró cero bytes administrados por cuadro caliente para gradiente y borde, blur y acrylic a 480 × 300. Release emitió el aviso de trimming `IL2104` en la proyección WinUI de SkiaSharp.

## Pendientes

1. Fijar las versiones de paquetes restauradas.
2. Documentar los patrones aprovechables de FluentWinForms.
3. Medir la línea base de RAM con una ventana WinUI vacía.
4. Revisar el scroll y la galería cuando se retome ese trabajo.

## Compilar y probar

```powershell
dotnet build FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -v q --nologo
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark
```
