# Goal 11A · Apply en WinUI normal

No se requiere heredar de FluentWindow ni implementar una interfaz. Después de
InitializeComponent, un Window normal, Page o UserControl cuya zona de contenido
esté libre acepta la Fluent API directamente:

```csharp
using FluentWinUI.Hosting;
using static FluentWinUI.Core.FluentElement;
using static FluentWinUI.Core.UI;

Button("Guardar", Guardar, id: "save").Apply(this);
Text("Estado: listo").Apply(this);
```

Apply captura y **agrega**. Una sola superficie por destino conserva los elementos
anteriores y su estado. Un destino Window/Page/UserControl con Content null recibe
un FluentHost; si tiene un Grid vacío sin definiciones de fila/columna, se conserva
ese Grid y se añade un FluentHost dentro. Si tiene contenido XAML real, Apply
lanza un InvalidOperationException sin borrarlo.

Se pueden integrar zonas nativas con Fluent sin reemplazar el resto:

```xml
<Grid xmlns:hosting="using:FluentWinUI.Hosting">
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto"/>
        <RowDefinition Height="*"/>
    </Grid.RowDefinitions>
    <Button Content="Control nativo"/>
    <hosting:FluentHost x:Name="AreaFluent" Grid.Row="1"/>
</Grid>
```

En su code-behind, `Text("Hola").Apply(AreaFluent);`. También sirve un Grid
explícitamente elegido como slot vacío sin definiciones propias. El árbol nativo
es su propia autoridad de asociación: no hay CurrentWindow, mapa estático de
ventanas, un renderer por botón, ni dispatcher implícito.

## API avanzada opcional

```csharp
var guardar = Button("Guardar", Guardar, id: "save").Apply(window);
if (guardar.Host is FluentHost host)
{
    host.Theme = FluentTheme.Dark;
    host.PaletteOverride = FluentPalette.Dark; // null restaura el tema
    host.UpdateText("save", "Guardado");
}
guardar.TryFocus(); // sólo si el snapshot actual sigue montado y visible
```

AppliedElement es un handle readonly a una captura, no un control XAML vivo ni
el builder anterior. Tiene ID, referencia débil al host y al nodo, y TryFocus()
acotado a ese nodo y generación. Mount/Unmount/Compose invalidan handles
anteriores; no retiene la ventana ni sus callbacks. El código nuevo puede
ignorar el retorno. En FluentWindow/FluentPage la instancia original
`void Apply(IFluentParent)` sigue ganando; sus firmas y uso no cambian.
No se promete IsAttached fuera del layout, Remove, Move ni actualización
de propiedades arbitrarias a través del handle.

Para sustituir **sólo Fluent** use `host.Mount(root)`, o `host.Unmount()`.
Para sustituir deliberadamente contenido XAML de Window/Page/UserControl,
use `target.SetFluentContent(root)`, que retorna el FluentHost. Se construye
el nuevo snapshot antes de modificar un destino nativo. No usa SetFluentContent
para un Grid complejo ni para una ventana FluentWindow legacy (use Mount).

`host.Compose(Build)` toma un método que retorna FluentElement y registra
recomposición Debug por el mismo mecanismo de Hot Reload de FluentSurface.
Apply de snapshot no reejecuta el constructor; un Apply/Mount/Unmount explícito
cancela el registro de Compose para que un Hot Reload posterior no borre lo
que se agregó a mano. Una Compose fallida conserva el registro anterior.

FluentHost expone Theme, PaletteOverride, Palette efectiva, backend, perfil,
métricas, eventos, foco, UpdateText, invalidación, imágenes y popup. La paleta
de alto contraste del sistema tiene precedencia sobre cualquier override.
Los cambios se realizan únicamente desde el hilo UI del destino. Un FluentHost
embebido no fuerza el foco inicial en Loaded; el foco sigue el orden nativo de
Tab, los clics o una petición explícita. Loaded/Unloaded del FluentSurface
existente son responsables de liberar renderer y suscripciones, cancelar
acciones, limpiar captura/editores y volver a conectar al cargar. No duplica
render ni lógica de escenas. El host posee su propiedad Content; no debe
asignársele contenido XAML directamente.

## Evidencia (nube) y gate físico (pendiente)

- Core/Skia Release compilados con SDK 10.0.100, 0 errores y 0 warnings.
- Restore de proyecto WinUI real usando cache NuGet existente, sin cambios
  de paquetes/TFM/identidad; Roslyn semantic compile contra refs de assets
  de Windows: Release, Debug, Debug+FLUENT_WINUI_TEST_HOST sin errores.
  Los warnings CS1701/CS1702 son los mismos desajustes de versiones de
  ensamblados WinRT preexistentes al compilar fuera de Windows.
- Consumer C# externo compilado con ambas importaciones static reales: Window,
  Page, UserControl, Grid, FluentHost, AppliedElement y método legacy void.
- Negativos: asignar el retorno legacy produce CS0815; un Button nativo no es
  destino y produce CS1503.
- La prueba Windows nueva es `--compare-apply-host --raster` y
  `--compare-apply-host --gpu`, compilando con FluentWinUITestHost=true.
  Definir `FLUENT_APPLY_HOST_REPORT` a un path JSON de uso exclusivo del test;
  el runner debe exigir `pass: true` y backend solicitado. Prueba montaje normal,
  ID duplicado/automático, foco exacto, append y scroll, hilo equivocado,
  reemplazo, Compose/HotReload (Debug), Unmount, paleta, cancelación async,
  mezcla XAML/Grid sin robo de foco, dos ventanas, navegación Frame/Page cacheada,
  UserControl y sustitución explícita. Ejecutar en Windows x64 packaged y
  unpackaged según gates habituales.
- **No ejecutado físicamente en Windows por este agente.** Los tests de
  HostScenario/Lifecycle y la compilación del XAML real siguen siendo gates
  de integración; la compilación semántica en Linux no equivale a probar WinUI.

Sin cambios en Core, Skia, paquetes, identidad, código de la galería ni rama;
sólo Hosting y entrada/fuente gated del probe.


### Validación física posterior (candidato combinado)
Debug y Release unpackaged x64, Raster y GPU: 4/4 procesos exit 0 y JSON pass:true (7 grupos). Hot Reload en Debug. El fixture Page XAML-backed corregido conserva Navigate/GoBack y cache. Control nativo WinUI sin FluentHost: Page de plantilla XAML navega y retorna; Page C#-only termina con 0xC0000005 antes de retornar Frame.Navigate. Coincide con el reporte [Microsoft WinUI #6605](https://github.com/microsoft/microsoft-ui-xaml/issues/6605); no es defecto del adapter Apply. La corrección está limitada a los dos XAML y fixture/entrada condicionados por FluentWinUITestHost.


Debug y Release **packaged de desarrollo loose** también pasaron Raster y GPU (4/4 adicionales). Se comprobó identidad real del proceso, con registro temporal único en D y posterior retiro. No MSIX firmado de distribución ni cambio de Developer Mode/certificados. Total físico 8/8 exit 0 + JSON pass:true, siete grupos por ejecución. Run-FluentChecks portable PASS, paso self-contained interrumpido por seguridad de almacenamiento; builds framework-dependent Visual Studio separados PASS.
