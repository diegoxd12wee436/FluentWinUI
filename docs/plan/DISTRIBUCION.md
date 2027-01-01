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


## Host WinUI separado (candidato local, no publicado)

El ejecutable de galería utiliza ahora la biblioteca `FluentWinUI.Hosting.WinUI`.
La fuente de Hosting se compila una sola vez (incluida mediante Link en el host).
El espacio de nombres y firmas se conservan. El proyecto del host es de código
C# puro: no genera recursos PRI propios. La configuración, recursos, identidad
y arranque WinUI/MSIX permanecen en el ejecutable consumidor.

El paquete candidato lleva dependencias transitivas `FluentWinUI.Skia` y
`FluentWinUI.Core` (incluye el analizador), Windows App SDK 2.7.2 y
SkiaSharp.Views.WinUI 4.158.1. El paquete nativo de Skia trae librerías EGL/GLES
para RID win-x86, win-x64 y win-arm64; su presencia en el grafo no certifica el
funcionamiento físico de GPU.

La puerta `tests/Check-HostPackage.ps1` empaqueta las tres bibliotecas en un
feed local, restaura un consumidor sin referencias a proyectos, compila la API
normal Window/Page/Grid/UserControl y exige FW0010 en el caso negativo.
No ejecuta una ventana; el runtime físico, XAML/MSIX, GPU/Raster, UIA y trimming
requieren validación independiente en Windows.
El paquete Release no conserva las suscripciones de Hot Reload del build Debug;
para ello usa la solución fuente Debug. El ejecutable fuente incluye un puente
de MetadataUpdateHandler hacia el host, pendiente de comprobación física con VS.

La metadata del paquete señala el repositorio y autor; no se ha decidido una
licencia de distribución. No se publicó en NuGet.org ni se definió release pública.

## Revisión global sobre el candidato de host

Se mantienen las firmas públicas de Core y Skia. HarfBuzzSharp 14.4 (ya dependencia transitiva del render SVG) pasa a ser dependencia directa de Skia para shaping de etiquetas homogéneas, sin incrementar su versión. No existe una promesa de soporte bidi completo ni de cero asignaciones en preparación de texto no cacheado.

Las comprobaciones portátiles, restore/pack y consumidor Windows-target se ejecutan sin publicar a NuGet.org. La prueba física debe usar una aplicación independiente con PackageReference, validar Raster/GPU reales y separar clic físico, UI Automation Invoke y Enter enfocado. Una espera temporal no certifica ningún input; la sonda anuncia su preparación antes de cada modalidad. Repetir Debug/Release, packaged/unpackaged y Hot Reload en Visual Studio sobre una copia aislada; mantener sin cambio el proyecto principal y no registrar una identidad MSIX que sustituya a una app existente.
