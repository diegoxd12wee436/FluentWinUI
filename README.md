# FluentWinUI

Interfaz declarativa en C# para Windows: Core modela la escena, Skia pinta y el host WinUI integra la ventana, entradas y accesibilidad. No requiere XAML para describir una vista del motor.

**Empieza por [CHEATSHEET.md](CHEATSHEET.md).** Allí están las cinco reglas, las fábricas de UI y cinco ejemplos cuya compilación se comprueba. Conserva `BorderRadius`, los IDs explícitos cuando cambie el orden y los manejadores con nombre.

## Desarrollo

- .NET 10 y PowerShell 7 para las comprobaciones; Windows y el SDK de Windows indicado en el proyecto para ejecutar WinUI.
- En una ventana o página, crea un árbol nuevo por composición; comparte `State<T>`, `ScrollPosition` y referencias de editores únicamente cuando quieras compartir esos datos.
- Para un recurso local que cambia, usa `InvalidateImage(path)` en el host montado. No se consulta el archivo en cada fotograma.
- Los ejemplos usan colores de tema, tamaños en DIPs y métodos con nombre.

## Puertas de comprobación (Windows)

```powershell
pwsh -NoProfile -File tests/Run-FluentChecks.ps1 -BuildWinUI
```

Ejecuta los ejemplos de la guía, las pruebas de analizadores y code fixes, un consumidor local del paquete Core y el motor Smoke. `-BuildWinUI` agrega la compilación x64 del host. Estas comprobaciones no sustituyen las pruebas interactivas de GPU, DPI, Narrador o Hot Reload de Visual Studio.

Consulta [el plan vigente](docs/plan/PLAN.md), [el estado](docs/plan/ESTADO.md) y [la frontera de distribución](docs/plan/DISTRIBUCION.md). Core, Skia y Hosting.WinUI se pueden empaquetar y consumir localmente; la publicación pública de NuGet todavía es una puerta independiente.

## Nuevas galerías y verificación

Abre [Atlas / Motion Lab](samples/PresetGallery/Atlas.slnx) para probar las transiciones y menús, o continúa con la [guía de integración y pruebas](docs/plan/INTEGRACION-2027-01-01.md), que enlaza los ejemplos de geometría y animación.


## UI avanzada y juegos (opt-in)

El motor incluye transferencia de datos entre controles ([Drag & Drop](docs/DRAG-DROP.md)), recortes y marcos de textura ([Atlas y NineSlice](docs/api/image-atlas.md)), [indicadores avanzados](CHEATSHEET.md#hud-carga-y-cooldown) y efectos procedurales ([partículas GPU](docs/PARTICULAS-GPU.md)). Son capacidades de UI, no física o render 3D de videojuegos. El controlador de juegos se instala por separado ([Gamepad](docs/guides/GAMEPAD.md)); el host normal no lo referencia ni necesita inicializarlo. Los efectos GPU tienen límites explícitos y se omiten sin GPU compatible o con ahorro de batería. Los resultados de pruebas portables no sustituyen las mediciones físicas del hardware.

Consulta [Lagrange](samples/LagrangeProof/README.md) para un HUD e inventario de juego funcional.


## UI compacta: estilos, layout, movimiento y texto

- [Estilos reutilizables y temas por ventana](docs/api/theme-styles.md), sin repetir colores ni configuraciones.
- [AutoGrid y GridItems/VirtualGrid](docs/ADAPTIVE-GRIDS.md), columnas adaptables y realización de los elementos visibles.
- [Animaciones de entrada y por estado](CHEATSHEET.md#7-voltear-y-animar), sobre el mismo reloj; sin temporizadores por control.
- [Máscaras alfa y efectos GPU](docs/ALPHA-Y-EFECTOS-GPU.md), capacidades optativas con recursos acotados.
- [RichText](docs/guides/RICH-TEXT.md), párrafo de lectura con estilos, iconos y enlaces. No sustituye un editor de texto ni implementa bidi automático completo.

Las pruebas portables y compilaciones con referencias reales no certifican el hardware físico ni el consumo de RAM/VRAM de una aplicación completa.
