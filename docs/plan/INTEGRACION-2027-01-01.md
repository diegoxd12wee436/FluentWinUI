# Integración del motor 2027-01-01

## Cómo abrir y probar

- Solución principal: `FluentWinUI.slnx` en Visual Studio 18, con .NET 10, Windows App SDK y carga de trabajo WinUI. Conserva el host habitual y los perfiles empaquetado/sin empaquetar.
- Galería de transiciones y menús: [Atlas.slnx](../../samples/PresetGallery/Atlas.slnx), x64, proyecto de inicio PresetGallery, perfil Atlas (unpackaged). [Instrucciones](../../samples/PresetGallery/README.md). La galería de texto independiente [TextPresetGallery](../../samples/TextPresetGallery) genera muestras sin abrir una ventana.
- [Guía de presets](../presets/INTEGRAR.md), [animaciones de texto](../text-presets/GUIA.md) y [DPI](../WINDOWS-DPI.md).
- Ejecuta desde la raíz: `pwsh -NoProfile -File tests/Run-FluentChecks.ps1`. Añade `-BuildWinUI` para compilación y consumidor del paquete de host en Windows. El runner incluye Smoke, propiedades deterministas, analizador, consumidores de paquetes, proyección 2.5D, 30 transiciones/menús, 20 animaciones de texto, cross-stage, reloj compartido, frame pacing y propiedad de imágenes de blur.

Órbita es un consumidor de paquetes, no una dependencia de la solución principal. Su archivo NuGet.Config apunta al feed local hermano del repositorio. Si no existe, desde la raíz crea el feed y construye los tres paquetes con una versión local NUEVA que no estés reutilizando (no publica en nuget.org):

```powershell
$feed = Join-Path (Split-Path (Get-Location).Path -Parent) 'geometry-feed'
$version = '0.0.0-local-' + [Guid]::NewGuid().ToString('N')
New-Item -ItemType Directory -Force -Path $feed | Out-Null
foreach ($name in 'FluentWinUI.Core','FluentWinUI.Skia','FluentWinUI.Hosting.WinUI') {
    dotnet pack "$name/$name.csproj" -c Release -o $feed "-p:Version=$version" "-p:PackageVersion=$version"
    if ($LASTEXITCODE -ne 0) { throw "$name no se pudo empaquetar" }
}
dotnet build samples/Orbita/Orbita.csproj -c Release "-p:FluentPackageVersion=$version"
```

## Procedencia

La integración avanza el historial de main a revisión estabilizada y añade checkpoints de 332, 337, 342 y 343 fuentes verificadas. Los hashes de cada paquete aprobado constan en los mensajes de esos commits. No se sustituyó el historial por una importación inicial; no se eliminaron rutas de la revisión precedente.

- Diagnóstico (96fb164) y estabilización (9f012c6) integrados por ascendencia.
- Traspaso de geometría local: 24 archivos aportados por el trabajo anterior de Codex; 22 conservados bit a bit y 2 actualizados posteriormente para recorte visible y DPI. La orientación interactiva de Cube, líneas, rectángulos, elipses, polígonos, curvas y flechas de Shape están dentro de la API de C#; no es un motor de mallas 3D, GLB o iluminación física.
- El reloj usa oportunidades reales de composición y coalescencia, con perfiles Rendimiento y Ahorro; no promete 120/240 FPS para cada escena ni un presupuesto universal de 60 MiB.
- Los experimentos de descarte M2 y lazy-init M4 se conservaron fuera de main al no superar sus puertas de rendimiento. Tampoco se incluye la ruta alternativa local e independiente RasterPresenter/D3D11 ni CSV de mediciones anteriores: esos cambios sin commit se preservaron en el checkout de trabajo original y no forman parte del candidato validado.
- No se publica un paquete NuGet, no se distribuyen binarios ni evidencia de dispositivos dentro del repositorio. Las pruebas físicas y el informe de memoria de cada ronda son evidencia separada; la actualización del runner no equivale a repetir toda la matriz F5. Hot Reload, Narrador, hardware ajeno y publicación final requieren validación específica.
