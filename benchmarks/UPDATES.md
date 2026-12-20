# M3 · Actualización localizada frente a WinUI XAML

**Fluent en GPU consumió un 75,6 % menos de CPU que XAML con el indicador de ancho variable.** El factor fue 4,10× frente a XAML y 4,50× frente a la versión anterior de Fluent. Con el indicador fijo alcanzó 1,22× frente a XAML. La prueba no demuestra 10× en CPU ni en FPS.

## Resultados del host

Medianas de tres procesos por motor antes y otros tres después, con 120 cambios por caso y proceso. Se usó la misma GeForce GTX 1650 mediante ANGLE D3D11, controlador 32.0.16.2140, con escala de pantalla del 125 %. La CPU se expresa en milisegundos por los 120 cambios. El P95 final mide milisegundos por cambio hasta el callback de la aplicación. La comparación con XAML divide la CPU del control final por la CPU del motor final en el mismo caso.

| Caso | CPU antes | CPU después | Mejora propia | Frente a XAML | P95 final |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML · fijo | 593,750 | 609,375 | control | 1,00× | 8,584 |
| XAML · variable | 718,750 | 640,625 | control | 1,00× | 8,570 |
| Raster · fijo | 765,625 | 531,250 | 1,44× | 1,15× | 8,510 |
| Raster · variable | 921,875 | 390,625 | 2,36× | 1,64× | 8,521 |
| GPU · fijo | 1093,750 | 500,000 | 2,19× | 1,22× | 8,481 |
| GPU · variable | 703,125 | 156,250 | 4,50× | 4,10× | 8,465 |

**Distancia a 10×.** Para el indicador variable, la mediana de XAML de 640,625 ms da un presupuesto de 64,063 ms por 120 cambios. Fluent en GPU necesita reducir otro 59 % su CPU desde 156,250 ms. Para el fijo, la meta es 60,938 ms frente a los 500 ms medidos, un 87,8 % adicional. Las medianas de reloj para los 120 cambios quedaron entre 998 y 1 006 ms. El callback sincronizado limita la comparación de velocidad visible.

### Dónde se ahorró trabajo

| Fluent | Dibujo en host, ms antes → después | Cajas distribuidas por cambio | Cajas repintadas antes → después por cambio | Bytes del hilo UI antes → después en 120 cambios |
| --- | ---: | ---: | ---: | ---: |
| Raster · fijo | 256,573 → 16,658 | 1 | 13 → 13 | 318664 → 68472 |
| Raster · variable | 286,236 → 18,899 | 52 | 155 → 83 | 325456 → 85216 |
| GPU · fijo | 647,879 → 19,980 | 1 | 2042 → 13 | 79472 → 79280 |
| GPU · variable | 505,047 → 24,101 | 52 | 2042 → 83 | 78168 → 78168 |

El contador de dibujo cubre la llamada de pintura del host, incluida la copia si se usa. Excluye presentación y trabajo asíncrono de la GPU. Las cajas contadas incluyen contenedores. La prueba aislada de la fila afectada contó una llamada a MeasureText para el indicador fijo y 50 para el variable. Estas llamadas pueden acertar en la caché de Skia. Se contabilizaron fuera del host para evitar instrumentar el tramo cronometrado.

- La fila de ancho variable conserva el prefijo intacto y une los límites anteriores y nuevos de los elementos desplazados. El motor vuelve a distribuir la fila de 52 cajas.
- Raster conserva un WriteableBitmap y pinta en su memoria mientras la superficie está montada. Si el búfer carece de acceso directo, se usa SKXamlCanvas. Los destinos que no garantizan persistencia reciben una copia completa.
- GPU conserva una superficie en el contexto activo y copia el resultado al destino de presentación. Se invalida al cambiar de contexto, tamaño, layout, escala, foco, fondo o paleta.
- En las hojas con traslación, escala, giro, opacidad o hover se incluyen las huellas anterior y actual. Se amplía la región al tocar esquinas redondeadas para evitar diferencias de antialiasing. Los grupos con opacidad, sombras, blur, editores, tarjetas, popups, scroll y dibujo personalizado mantienen el repintado completo.

### CPU por ronda

| Caso | Antes, ms | Después, ms |
| --- | ---: | ---: |
| Xaml · fijo | 640,625 / 593,750 / 562,500 | 609,375 / 671,875 / 593,750 |
| Xaml · variable | 812,500 / 718,750 / 703,125 | 765,625 / 640,625 / 562,500 |
| Raster · fijo | 671,875 / 765,625 / 828,125 | 546,875 / 531,250 / 515,625 |
| Raster · variable | 875,000 / 921,875 / 1078,125 | 406,250 / 390,625 / 390,625 |
| Gpu · fijo | 984,375 / 1140,625 / 1093,750 | 484,375 / 500,000 / 593,750 |
| Gpu · variable | 703,125 / 625,000 / 765,625 | 171,875 / 156,250 / 156,250 |

Los JSON originales se escribieron en carpetas temporales locales. El bloque inicial usó `FluentUpdates-3bfd3d6b-caec-431b-b4a7-d82e6de6d9e1` y el bloque final `FluentUpdates-3626850b-8460-4faa-a4c3-94d2171f9295`.

## Cómo repetirlo

En una sesión dedicada de PowerShell desde la raíz, con el mismo equipo, monitor, escala y plan de energía, dejar las ventanas visibles y evitar el puntero sobre ellas.

```powershell
.\benchmarks\Run-Updates.ps1 -Rounds 3
```

[El script](Run-Updates.ps1) compila el host de pruebas en Release x64 sin empaquetar. Rota el orden de XAML, Raster y GPU para que cada motor abra la primera ventana una vez. Cada proceso crea 2 000 etiquetas de Segoe UI 10 en 40 filas de 50. El cliente solicitado mide 776 × 608 DIPs. WinUI usa StackPanel y TextBlock. Fluent usa VStack, HStack, etiquetas y un espaciador al final de la fila variable. Comparten texto y restricciones, con las diferencias de métricas y rasterización propias de cada motor.

En cada ventana se alterna primero «1» y «8» en 14 × 14 DIPs y después «1» y «8888» en una celda de ancho natural. El segundo caso mueve las etiquetas siguientes. Cada fase calienta 20 cambios y mide 120. El caso fijo siempre precede al variable, por lo que el arranque tardío y la compilación JIT pueden afectar más al primero. Comparar el mismo caso entre motores.

La [sonda](../tests/FluentWinUI.WinUI.Smoke/UpdateScenario.cs) solicita el siguiente cambio al observar el anterior en CompositionTarget.Rendering. En XAML comprueba el texto y el espacio asignado. En Fluent exige además que aumente el contador de cuadros dibujados. Mide CPU del proceso entre todos sus hilos, reloj monotónico y asignaciones administradas del hilo UI. La mediana de cada columna se calcula por separado entre tres procesos. Cada P95 se toma por rango más próximo dentro de su proceso.

La latencia hasta el callback incluye la espera del ritmo de Rendering. No se registraron eventos de presentación física de DXGI, tiempo de GPU, consumo energético ni costes internos de layout de XAML. La sonda tiene costes diferentes por backend. Las rondas de antes y después se ejecutaron en bloques separados. La variación del control XAML, las sesiones cortas y la granularidad de la CPU de Windows limitan la precisión de los cocientes.

## Verificación independiente

```powershell
$env:FLUENT_VERIFY_UPDATES = '1'
try { .\benchmarks\Run-Updates.ps1 -Rounds 1 }
finally { Remove-Item Env:FLUENT_VERIFY_UPDATES }
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release -- --benchmark
```

El host comparó cuatro cuadros por caso y backend de Fluent, 16 en total. Se leyó el destino y se comparó byte a byte con un dibujo completo en el mismo backend. Esta ronda independiente se excluyó de las tablas. XAML usa su propio rasterizador y se comprueba por estado y geometría.

[Smoke](../tests/FluentWinUI.Smoke/Program.Updates.cs) comparó 16 cuadros con movimiento, hover y opacidad a 100 %, 125 %, 150 % y 200 % en dos modalidades de búfer, 128 comparaciones de píxeles. También comprueba la invalidación por texto, el foco, la vuelta al dibujo completo con blur y los vecinos al crecer y encogerse el indicador.

En la microprueba Raster de 1 048 × 848 píxeles, 60 cuadros y 2 000 etiquetas se hizo una ejecución inicial y tres finales. La tabla muestra los tiempos en ms por cuadro. En el último cuadro dinámico se repintaron 7 de 2 042 cajas.

| Escenario | Antes | Después, tres ejecuciones | Mediana final |
| --- | ---: | ---: | ---: |
| Animación con destino descartable | 4,506 | 3,175 / 2,593 / 1,977 | 2,593 |
| Animación con destino persistente | sin ruta propia | 0,212 / 0,199 / 0,143 | 0,199 |
| Copia aislada | 1,082 | 2,074 / 1,815 / 1,343 | 1,815 |
| Indicador fijo con destino descartable | 1,190 | 2,286 / 1,257 / 1,530 | 1,530 |

La actualización fija en el destino descartable tardó más que en la muestra inicial. La copia aislada también varió mucho. Conviene repetir con más muestras antes de atribuir el cambio al motor. Estos tiempos aislados no permiten extrapolar una ventaja sobre XAML.

## Próxima comprobación

Separar el coste de arranque y del hilo de composición. Repetir con fases más largas, alternar qué indicador va primero y trazar la presentación física de 6A.3. Perfilar el proceso completo antes de cambiar de nuevo la pintura.
