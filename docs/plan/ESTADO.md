# Estado de FluentWinUI

## Base publicada

- `FluentWinUI.Core` define la API fluida, el árbol, layout adaptable, puntero, animación y tipografía.
- `FluentWinUI.Skia` dibuja texto, imágenes y materiales, con caché de píxeles de 32 MiB.
- `FluentWinUI` aloja la escena en WinUI y selecciona raster o GPU. Incluye el laboratorio de materiales.
- `tests/FluentWinUI.Smoke` verifica sin ventana el dibujo, la interacción y el layout.
- La galería local tiene tres botones, blur, acrylic y una lista virtualizada de 100 000 filas.

## Mediciones registradas

| WinUI x64 en Intel UHD | RAM privada | Caché GPU de Skia |
| --- | ---: | ---: |
| Debug Auto/GPU | 74.8 MiB | 9.09 MiB |
| Debug Raster | 48.7 MiB | 0 MiB |
| Release Auto/GPU, 3 arranques | 71.1 MiB (69.9–71.9) | 9.09 MiB |
| Release Raster, 3 arranques | 44.6 MiB (44.5–61.8) | 0 MiB |

Ambos modos dibujaron cero cuadros en 500 ms de reposo. El renderer raster registró cero bytes administrados por cuadro caliente para gradiente y borde, blur y acrylic a 480 × 300. Release emitió el aviso de trimming `IL2104` en la proyección WinUI de SkiaSharp.

## Línea base · cinco arranques por modo

Release x64 autocontenido, laboratorio publicado en `e97b6e2`, Intel UHD Graphics `0x9BC4`, ANGLE/D3D11 31.0.101.2115. Windows SDK BuildTools 10.0.28000.3231, Windows App SDK 2.7.2, WinApp 0.8.0 y SkiaSharp 4.158.1.

| Escena | Mediana de RAM privada | Rango |
| --- | ---: | ---: |
| Ventana WinUI vacía | 32.1 MiB | 30.6–32.9 MiB |
| Laboratorio Raster | 44.4 MiB | 42.3–46.5 MiB |
| Laboratorio GPU | 71.0 MiB | 70.2–71.2 MiB |

Procesos nuevos y alternados con `--report-render`, en una copia aislada. Para la ventana vacía se conservó la misma ventana y se omitió la creación de `HomePage` y su superficie. La variante Win32 quedó fuera de esta medición.

## Pendientes

1. Medir CPU, GPU y memoria durante scroll en una escena grande.
2. Validar teclado, accesibilidad y pantallas objetivo.

## Compilar y probar

```powershell
dotnet build FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -v q --nologo
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark
```
