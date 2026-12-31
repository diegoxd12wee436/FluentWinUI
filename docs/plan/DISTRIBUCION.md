# FluentWinUI.Core · paquete local y separación de WinUI

La biblioteca portátil contiene la API fluida y las escenas. Al instalar
`FluentWinUI.Core` mediante `PackageReference`, el compilador también carga sus
diagnósticos C# desde `analyzers/dotnet/cs/`. No hace falta instalar otro paquete
ni referenciar manualmente el analizador. Este paquete de prueba **no** incluye
el host WinUI, SkiaSharp ni las correcciones de editor.

## Prueba reproducible

Desde la raíz, con .NET 10 y PowerShell:

```powershell
pwsh -NoProfile -File tests/Check-FluentPackage.ps1
```

La prueba crea un feed y caché temporales. Inspecciona el paquete, restaura un
consumidor .NET 10 que solo usa el feed local, ejecuta un botón y exige que otra
compilación falle **únicamente** por FW0010 al declarar dos IDs hermanos iguales.
`-KeepArtifacts` conserva el paquete y el consumidor para inspección. Restaurar
el propio repositorio puede necesitar sus fuentes NuGet habituales; el
consumidor no las usa. No se publica nada externamente.

## Límite para separar el host WinUI

**Candidato:** `FluentWinUI.Hosting.WinUI` consumirá `Skia` y `Core`. La app
conservará `App`, `MainWindow`, `HomePage`, `MotionWindow`, `Launcher` y sus
recursos/identidad MSIX. El host ya tiene el espacio de nombres
`FluentWinUI.Hosting`; mantenerlo conserva el código fuente de los consumidores,
pero no garantiza compatibilidad binaria al cambiar de ensamblado.

| Frontera localizada | Requisito al extraer |
| --- | --- |
| `MainWindow` llama a `FluentPage.EnsureInitialKeyboardFocus`; `App` llama a `FluentNotification.RouteActivation`, ambos internos. | Conservar el acceso con una relación de ensamblados interna y acotada o diseñar dos entradas públicas deliberadas; no exponer `FluentSurface` completo. |
| Los probes condicionales extienden la clase parcial `FluentSurface` e inspeccionan `AngleGpuSurface`; hoy se compilan en el ejecutable. | Separar las partes que deben compilar en el ensamblado del host bajo `FluentWinUITestHost` de los escenarios que lanza la app. No incluir probes en un paquete normal. |
| Hot Reload y accesibilidad declaran atributos de ensamblado, con código WinRT generado. | Validar ambos en sus nuevos ensamblados y configuraciones; comprobar de dónde llegan las notificaciones de Hot Reload al editar la app consumidora. Si se necesitan callbacks en ese ensamblado, el host debe exponer solo el punto de reenvío. |
| La app copia `libEGL.dll` y `libGLESv2.dll` para el RID seleccionado; el host usa sus propias superficies GPU y Raster. | Conservar la copia y publicación de nativos por cada RID; comprobar los dos backends y el fallback antes de mover esa responsabilidad al paquete. |
| App SDK, manifest, WinApp y notificaciones necesitan la configuración adecuada del ejecutable. | Separar los requisitos de la biblioteca del arranque/empaquetado de la app. Probar otro ejecutable limpio, no solo la galería con referencias de proyecto. |

No se mueven archivos del host ni se cambian versiones en esta fase. Primero
validar el paquete portátil en Windows. Para una futura extracción del host,
probar desde un consumidor WinUI limpio una página y una ventana con el mismo
host público; ejecutarlas empaquetadas y sin empaquetar. Repetir Raster, GPU
(incluido fallback), escalado, Hot Reload, foco, accesibilidad, carga de nativos,
notificaciones y sonda de vida de escenas. Verificar publicación y trimming
antes de cambiar la solución de la galería. Publicar externamente queda fuera.
