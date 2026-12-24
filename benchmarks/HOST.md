# M7 · Host y accesibilidad

**Al recolocar 50 campos sin cambiar su geometría, la media por paso mejoró 45,47× en Raster y 36,91× en GPU frente al host anterior.** En las 512 operaciones calientes se pasó de más de 1,31 MB de asignaciones por lote a 0 bytes dentro de los pasos. Las continuaciones del despachador aún asignaron 3240 bytes por lote en la mediana.

En uso completo los resultados fueron mixtos. No se alcanzó 10× frente a XAML.

- **Edición.** En CPU, XAML/Fluent fue 1,06× en Raster y 1,13× en GPU. Frente al host previo, la CPU de Raster subió de 890,625 a 1046,875 ms. Los tiempos medios de los tres motores quedaron cerca de 8,5 ms por cambio y XAML asignó menos.
- **Foco.** La CPU final fue similar a XAML en Raster y menor en GPU. En GPU, el P95 hasta Rendering bajó de 41,78 a 33,33 ms, aún por encima de 10,57 ms en XAML.
- **Scroll.** Los bytes UI bajaron un 53,1 % en Raster y un 72,7 % en GPU. XAML gastó menos CPU que ambos. GPU pasó de 765,625 a 828,125 ms de CPU por 120 pasos. El tiempo medio de los tres motores se mantuvo próximo a 8,3 ms.
- **UI Automation.** La media por enumeración mejoró 1,51× en Raster y 1,29× en GPU frente a la versión previa. En GPU los bytes de pasos subieron de 374688 a 440432. En estos lotes breves la CPU del proceso incluye más actividad que las consultas. El propio control XAML varió de 234,375 a 46,875 ms.
- **Apertura y retirada.** La apertura de GPU tardó 2083,17 ms frente a 218,11 ms en XAML. Retirar diez campos requirió menos bytes UI en ambos modos de Fluent que en la base. Las diferencias de CPU del lote corto son de pocos saltos del contador.

## Cambios del host

[Editores nativos](../FluentWinUI/Hosting/FluentSurface.TextBoxes.cs). Se mantiene el recorrido de las cajas de layout y se cuentan los editores distintos de la pasada. Si todos siguen en la escena, se evita la copia del diccionario. Cuando hay bajas se recopilan solo las claves que salen antes de llamar a WinUI. Se desconectan GotFocus y los dos sentidos de TextChanged.

Cada editor conserva posición, tamaño, recorte local, visibilidad, habilitación y opacidad. Se escriben únicamente los cambios y se reutiliza la geometría de recorte. El repintado y el refresco de habilitación actualizan los mismos valores. El coste es estado adicional por editor. Mover el campo no reasigna su texto ni reemplaza el control. Un GotFocus diferido se comprueba contra el foco nativo vigente.

[Accesibilidad](../FluentWinUI/Hosting/FluentSurface.Accessibility.cs). Se omite la consulta nativa de los editores fuera de vista. WinUI crea y conserva sus peers. La escena sigue resolviendo los demás con PeerFor. Se eliminan del diccionario los nodos que dejan de estar expuestos sin copiar todas las claves. Los eventos de foco de edición corresponden a WinUI. Se olvida el último foco de la escena al entrar en un editor para poder anunciar el retorno al mismo botón. Las notificaciones que pueden ejecutar callbacks mantienen sus instantáneas.

## Qué se midió

Base `88ac033` con los cambios locales hasta M6. Release x64 sin empaquetar en el mismo escritorio al 125 %, perfil Performance, ANGLE D3D11 en GTX 1650 con controlador 32.0.16.2140. XAML elige su adaptador. La [sonda del formulario](../tests/FluentWinUI.WinUI.Smoke/HostScenario.cs) se compila solo con `FluentWinUITestHost=true`. Se midió primero una copia temporal con el host de M6 y la sonda actual. Después se ejecutó el host de M7 en el repositorio. Tres procesos por modo y versión con orden rotativo XAML, Raster, GPU. Se toma la mediana de cada estadístico entre procesos. La referencia de CPU es XAML de la misma serie.

- Una ventana auxiliar oculta mantiene vivo el despachador. Apertura va desde la construcción de la ventana del formulario hasta el primer Rendering con tamaño y, en Fluent, un cuadro dibujado. Incluye inicialización tardía. No mide el arranque del proceso.
- Cada formulario tiene 50 TextBox nativos con cabecera, 432 × 64 DIPs por campo y un área de 432 × 384. XAML usa StackPanel y ScrollViewer. Fluent usa una columna desplazable con una capa de editores. No se busca identidad de estilos.
- 120 cambios de texto Unicode y selección en el campo 0, 120 Tab y Shift+Tab entre los campos 0 a 4, 120 desplazamientos de ida y vuelta en incrementos de 45 DIPs hasta 2655. Se valida el destino de cada paso, incluidos el recorte superior y el campo anterior oculto en Fluent. Se recupera el foco del campo 0 y se retiran los campos 1 a 10, uno por cuadro. En Fluent se colapsa cada nodo y se elimina su editor. En XAML se quita el hijo. Se comprueban el campo superviviente, la ausencia de los retirados en UIA y la desconexión del modelo.
- En las fases con cuadros se devuelve el control al despachador entre operaciones. El reloj individual termina al recibir la continuación de Rendering con el estado esperado. Las validaciones posteriores cuentan para el total de la fase. No mide Present, latencia de teclado físico ni tiempo de GPU. El dibujo de Fluent cuenta únicamente el intervalo de pintura que instrumenta el host. La edición nativa puede cambiar la pantalla sin dibujar en Skia.
- UIA y colocación son lotes separados de 512 pasos tras 32 de calentamiento. Se cede al alcanzar 24 ms o cada 32 pasos, también al calentar. Un paso puede rebasar el umbral. El reloj por paso y los bytes de pasos excluyen las pausas. Los totales incluyen continuaciones y trabajo intercalado. El máximo de tanda es el mayor de las tres rondas calientes, sin incluir apertura ni trabajo posterior del despachador.
- UIA pide los hijos del peer raíz, comprueba tipo, orden e identidad de los editores y ejercita la ruta de PeerFor en el contenedor Fluent. XAML expone los 50 y Fluent los seis visibles al inicio. Los tiempos de enumeración no equivalen a consultar el mismo número de peers. Colocación repite ArrangeTextBoxes con geometría estable y comprueba selección y recorte. Es un diagnóstico exclusivo de Fluent. La fase de foco incluye las notificaciones y el repintado, sin aislar el coste de cada evento.
- CPU suma todos los hilos. El P95 de cada proceso usa el rango superior más próximo y coincide con la única muestra en apertura y cierre. En cierre la latencia individual corresponde a cerrar y soltar las referencias del formulario. Los totales incluyen tres ciclos de espera, recolección y finalizadores, más una espera final. No se compara la CPU de cierre como latencia.

## Resultados por fase

Antes → después. Tiempos en ms. CPU y bytes administrados del hilo UI por fase completa. Media y P95 por operación. La última columna divide la CPU de XAML por la del motor en la serie final. Un valor inferior a 1 indica más CPU en Fluent.

| Fase · motor | CPU | Media | P95 | Bytes UI | XAML/Fluent |
| --- | ---: | ---: | ---: | ---: | ---: |
| Apertura · XAML | 218,750 → 218,750 | 215,07 → 218,11 | 215,07 → 218,11 | 138496 → 138496 | — |
| Apertura · Raster | 281,250 → 296,875 | 286,39 → 292,98 | 286,39 → 292,98 | 809912 → 786464 | 0,74× |
| Apertura · GPU | 734,375 → 703,125 | 2110,65 → 2083,17 | 2110,65 → 2083,17 | 793720 → 795504 | 0,31× |
| Edición · XAML | 1109,375 → 1109,375 | 8,53 → 8,42 | 9,09 → 9,09 | 264808 → 265096 | — |
| Edición · Raster | 890,625 → 1046,875 | 8,50 → 8,49 | 8,82 → 9,03 | 483776 → 498448 | 1,06× |
| Edición · GPU | 1031,250 → 984,375 | 8,53 → 8,52 | 8,87 → 8,90 | 481592 → 505080 | 1,13× |
| Foco · XAML | 1062,500 → 1171,875 | 8,30 → 8,46 | 10,50 → 10,57 | 242152 → 242152 | — |
| Foco · Raster | 1187,500 → 1156,250 | 8,29 → 8,34 | 10,16 → 10,29 | 1370464 → 1339616 | 1,01× |
| Foco · GPU | 1109,375 → 984,375 | 24,61 → 20,57 | 41,78 → 33,33 | 706512 → 645872 | 1,19× |
| Scroll · XAML | 375,000 → 328,125 | 8,24 → 8,29 | 8,97 → 8,61 | 364128 → 364656 | — |
| Scroll · Raster | 781,250 → 750,000 | 8,27 → 8,28 | 10,38 → 10,42 | 1104952 → 518576 | 0,44× |
| Scroll · GPU | 765,625 → 828,125 | 8,28 → 8,33 | 10,25 → 10,51 | 806152 → 219864 | 0,40× |
| UIA · XAML | 234,375 → 46,875 | 0,1139 → 0,1229 | 0,1874 → 0,2047 | 590016 → 590016 | — |
| UIA · Raster | 31,250 → 31,250 | 0,0264 → 0,0174 | 0,0611 → 0,0314 | 378280 → 361544 | — |
| UIA · GPU | 93,750 → 15,625 | 0,0230 → 0,0179 | 0,0415 → 0,0350 | 377928 → 444024 | — |
| Colocación · Raster | 250,000 → 31,250 | 0,1945 → 0,0043 | 0,3352 → 0,0056 | 1322736 → 3240 | — |
| Colocación · GPU | 281,250 → 31,250 | 0,1907 → 0,0052 | 0,2972 → 0,0065 | 1319064 → 3240 | — |
| Retirada · XAML | 46,875 → 93,750 | 7,60 → 7,61 | 9,65 → 8,67 | 17200 → 17200 | — |
| Retirada · Raster | 93,750 → 62,500 | 7,68 → 7,87 | 8,79 → 8,59 | 98392 → 76552 | 1,50× |
| Retirada · GPU | 15,625 → 62,500 | 7,92 → 8,17 | 8,93 → 8,87 | 91688 → 69848 | 1,50× |
| Cierre · XAML | 78,125 → 78,125 | 17,88 → 17,60 | 17,88 → 17,60 | 1352 → 1352 | — |
| Cierre · Raster | 93,750 → 78,125 | 13,94 → 14,60 | 13,94 → 14,60 | 14600 → 18120 | — |
| Cierre · GPU | 125,000 → 125,000 | 13,18 → 15,35 | 13,18 → 15,35 | 14800 → 18320 | — |

### Trabajo sin esperar un cuadro entre pasos

| Lote · motor | Bytes de 512 pasos | Cesiones | Máxima tanda (ms) | Media anterior/final |
| --- | ---: | ---: | ---: | ---: |
| UIA · XAML | 586776 → 586776 | 15 → 15 | 6,51 → 6,82 | 0,93× |
| UIA · Raster | 374688 → 358304 | 15 → 15 | 1,51 → 1,18 | 1,51× |
| UIA · GPU | 374688 → 440432 | 15 → 15 | 1,64 → 1,05 | 1,29× |
| Colocación · Raster | 1319496 → 0 | 15 → 15 | 19,53 → 0,29 | 45,47× |
| Colocación · GPU | 1315824 → 0 | 15 → 15 | 18,54 → 0,38 | 36,91× |

### Memoria privada en MiB

| Motor | Antes de montar | Abierto | Tras editar | Tras retirar diez | Tras cerrar y recoger |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 30,35 → 30,39 | 41,67 → 41,73 | 69,71 → 69,76 | 73,82 → 73,70 | 71,61 → 68,46 |
| Raster | 30,30 → 30,24 | 39,65 → 39,34 | 60,39 → 64,50 | 77,84 → 74,90 | 72,70 → 69,85 |
| GPU | 30,28 → 30,25 | 102,52 → 101,17 | 127,65 → 123,29 | 139,19 → 135,11 | 87,30 → 59,12 |

Son muestras puntuales de proceso. Incluyen la ventana auxiliar y recursos residentes. No miden el pico ni la VRAM. Las referencias débiles se consultan por Target porque una proyección administrada de WinRT puede volver a materializarse. Solo se cuentan los peers de edición obtenidos en la inspección inicial. Un campo colapsado puede carecer de peer.

### Variación entre procesos

CPU por ronda en el orden de ejecución de cada motor. Reloj total y dibujo del host en ms como medianas por fase. El reloj incluye el trabajo de la sonda y las cesiones. Una muestra de CPU puede cambiar en saltos de 15,625 ms.

| Fase · motor | CPU previa (ms) | CPU final (ms) | Reloj | Dibujo |
| --- | --- | --- | ---: | ---: |
| Apertura · XAML | 218,750 / 437,500 / 218,750 | 203,125 / 218,750 / 234,375 | 215,84 → 218,74 | — |
| Apertura · Raster | 312,500 / 281,250 / 281,250 | 296,875 / 296,875 / 328,125 | 287,02 → 293,60 | 17,10 → 16,41 |
| Apertura · GPU | 734,375 / 765,625 / 687,500 | 687,500 / 703,125 / 812,500 | 2111,29 → 2083,83 | 15,00 → 18,47 |
| Edición · XAML | 1109,375 / 1312,500 / 1062,500 | 1109,375 / 1187,500 / 1046,875 | 1027,98 → 1014,25 | — |
| Edición · Raster | 890,625 / 890,625 / 796,875 | 937,500 / 1046,875 / 1062,500 | 1023,90 → 1022,85 | 0,00 → 0,00 |
| Edición · GPU | 1015,625 / 1046,875 / 1031,250 | 937,500 / 984,375 / 1000,000 | 1026,65 → 1026,32 | 0,00 → 0,00 |
| Foco · XAML | 1062,500 / 1062,500 / 1140,625 | 1109,375 / 1218,750 / 1171,875 | 997,72 → 1016,95 | — |
| Foco · Raster | 1234,375 / 1187,500 / 1156,250 | 1156,250 / 1093,750 / 1281,250 | 996,86 → 1003,03 | 65,66 → 57,62 |
| Foco · GPU | 1093,750 / 1109,375 / 1125,000 | 1234,375 / 984,375 / 984,375 | 2953,92 → 2469,42 | 40,25 → 29,18 |
| Scroll · XAML | 421,875 / 375,000 / 375,000 | 359,375 / 328,125 / 312,500 | 990,39 → 995,69 | — |
| Scroll · Raster | 718,750 / 781,250 / 843,750 | 765,625 / 750,000 / 703,125 | 994,86 → 995,81 | 20,80 → 23,34 |
| Scroll · GPU | 640,625 / 765,625 / 812,500 | 828,125 / 687,500 / 828,125 | 996,31 → 1002,88 | 9,60 → 9,39 |
| UIA · XAML | 46,875 / 234,375 / 234,375 | 31,250 / 46,875 / 171,875 | 216,80 → 217,86 | — |
| UIA · Raster | 31,250 / 0,000 / 93,750 | 15,625 / 31,250 / 46,875 | 221,29 → 229,41 | 0,00 → 0,00 |
| UIA · GPU | 0,000 / 93,750 / 109,375 | 15,625 / 78,125 / 15,625 | 199,60 → 229,86 | 0,00 → 0,00 |
| Colocación · Raster | 250,000 / 62,500 / 296,875 | 31,250 / 140,625 / 31,250 | 223,20 → 230,97 | 0,00 → 0,00 |
| Colocación · GPU | 93,750 / 281,250 / 312,500 | 31,250 / 78,125 / 31,250 | 236,72 → 231,03 | 0,00 → 0,00 |
| Retirada · XAML | 46,875 / 46,875 / 46,875 | 93,750 / 93,750 / 15,625 | 76,37 → 76,40 | — |
| Retirada · Raster | 109,375 / 46,875 / 93,750 | 62,500 / 46,875 / 78,125 | 77,28 → 79,25 | 1,87 → 1,46 |
| Retirada · GPU | 46,875 / 15,625 / 15,625 | 15,625 / 78,125 / 62,500 | 79,61 → 82,18 | 0,78 → 0,74 |
| Cierre · XAML | 62,500 / 78,125 / 125,000 | 78,125 / 93,750 / 78,125 | 618,70 → 608,18 | — |
| Cierre · Raster | 93,750 / 125,000 / 93,750 | 93,750 / 78,125 / 78,125 | 613,90 → 605,22 | — |
| Cierre · GPU | 125,000 / 140,625 / 109,375 | 125,000 / 125,000 / 140,625 | 617,43 → 605,14 | — |

## Liberación y límites del ensayo

En las dos series, las nueve ventanas de cada versión pasaron de 50 editores montados a 40. Antes de recoger basura aún se podían consultar las 50 referencias de editor y las de los peers observados al montar, 50 en XAML y 6 en Fluent. Tras cerrar y recoger, las 18 ventanas dieron **0 editores y 0 peers** en esa muestra. El primer control fue tras tres esperas de 150 ms con recolección y una espera de 100 ms. Si quedan referencias se vuelve a comprobar tras 2 s, otra recolección y 150 ms más, fuera de los tiempos de cierre.

**Incidencia intermitente.** En una ejecución anterior a la pausa, con el mismo código final, los cinco campos que habían recibido foco y sus peers seguían accesibles en Raster incluso en la segunda comprobación. También aparecieron en ensayos intermedios con y sin una referencia adicional al peer. Se descartó la caché explícita. Las rondas principales no reprodujeron el síntoma. No se ha aislado la causa ni demostrado una fuga acumulativa. En M8 comprobar los identificadores supervivientes y el crecimiento por reapertura, sin deducir la liberación del cambio de memoria privada.

Durante el desarrollo se excluyeron series incompletas por pérdida de foco, diferencias transitorias entre el destino de WinUI y el de la escena o espera agotada. La sonda actual exige el mismo destino nativo y lógico y avance del contador de dibujo de Fluent. Espera con el despachador disponible, falla a los cinco segundos de callbacks sin convergencia y registra fase y paso. El script supervisa también la salida del proceso. Se repitió la base con la misma sonda de diagnóstico para no mezclar tiempos tomados bajo otra carga.

## Validación

- **Cliente externo de UI Automation.** En dos rondas independientes con `-InspectHost` pasaron XAML, Raster y GPU. Tras el regreso del scroll, se encontró `field0` en la ventana de la sonda con nombre «Campo 1», rol Edit, foco de teclado, patrón Value con «Edición 日 🧭 119» y selección «dic» con TextPattern. En ambos controles las tres ventanas dieron cero referencias observadas al cerrar. La prueba no escucha voz.
- **Recorte y escala.** En la segunda ronda de inspección, Raster y GPU comprobaron los bordes superior e inferior, selección y foco al desplazar un píxel expresado en DIPs para 100 %, 125 %, 150 % y 200 %, y al regresar al origen. Son desplazamientos fraccionarios con el escritorio al 125 %. Smoke comprobó además píxeles, puntero y scroll en superficies Raster a varias escalas. Queda el cambio real de DPI entre pantallas.
- **Sonda nativa de texto.** [TextBoxProbe](../tests/FluentWinUI.WinUI.Smoke/TextBoxProbe.cs) pasó en Raster → GPU y GPU → Raster. Comprueba Unicode, notificaciones, invocación, selección, redimensionado, reutilización del recorte, habilitación y retorno de foco desde Guardar. Los peers del botón y del editor conservaron su identidad.
- **Motor y host.** Pasaron Smoke general con `--benchmark`, las trazas de [M1 y M2](RESULTS.md#layout-m1-y-m2) y las huellas de [M4](IMAGES.md), [M5](TEXT.md) y [M6](INPUT.md). Pasaron los controles comparativos de [M3](UPDATES.md), M4, M5 y M6 en los tres motores. Las comprobaciones de píxeles contrastaron cuatro cuadros por caso en M3, M5 y M6 en ambos backends Fluent.
- **M6 con cesiones.** Los cuatro recorridos de 512 pasos por motor validaron los destinos. Las tandas máximas fueron 39,03 ms en XAML, 3,52 ms en Raster y 3,24 ms en GPU. En los 120 cambios con pintura, CPU de 2015,625 / 750,000 / 531,250 ms respectivamente. Es una ronda de regresión con verificación, separada de las series originales sin pausas.
- **Movimiento.** GPU pasó con 15 cuadros en 502 ms en BatterySaver. La primera sonda Raster falló con 0 en 515 ms. Se repitió en orden base/final, final/base y base/final. La versión final pasó las tres veces con 15 cuadros en 502, 513 y 514 ms, sin cuadros nuevos minimizada ni colapsada. La base pasó una vez y falló dos veces por cuadros con el indicador colapsado. Son fallos distintos. Revisar los cambios de visibilidad y de perfil en M8.
- **Scroll.** Las sondas nativas completaron 720 cuadros por backend. Una ronda de [comparación sincronizada](README.md) validó 720 posiciones con 6014,94 / 5997,78 / 5989,44 ms de reloj y 3109,375 / 2671,875 / 1609,375 ms de CPU en XAML, Raster y GPU. La espera de unos 12 s de GPU en M6 no se reprodujo. Una ronda no basta para explicar la diferencia.
- **Compilación normal.** `dotnet build FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64` terminó sin errores con una advertencia IL2104 de recorte en `SkiaSharp.Views.WinUI.Native.Projection`.

### Comprobación manual pendiente

Se mantuvieron los ajustes de accesibilidad y el teclado en-US del equipo. No se activó Narrador ni se instaló un IME. Escribir Unicode por programa no comprueba la composición sin confirmar. UI Automation tampoco certifica el anuncio hablado. En un equipo preparado para la prueba, ejecutar el host de pruebas con `--test-text-box --inspect-text-box --raster` y después con `--gpu`. Esta sonda cambia de backend una vez. Esperar a que termine la parte automática.

1. Con Narrador, recorrer Nombre, Notas de expedición y Guardar con Tab y Shift+Tab. Escuchar nombre, rol, contenido y un único anuncio por cambio. Volver desde el botón y comprobar la selección.
2. Con un IME activo, iniciar composición en Notas, mantener candidatos abiertos y cambiar el tamaño de la ventana. Verificar posición de candidatos y texto provisional, cancelar y repetir para confirmar una sola vez. Probar el retorno al campo y la salida con Tab.
3. Repetir a otras escalas de pantalla, revisar bordes y recortes y registrar dispositivo, escala, IME, backend y resultado. El ensayo nativo de esta sesión solo cubrió el 125 %.

## Reproducción

Ejecutar en sesiones PowerShell dedicadas desde la raíz, con escritorio activo y foco en la sonda. Usar la misma versión de la sonda en ambos lados de la comparación. Las carpetas temporales impresas por los scripts contienen los JSON por proceso. Separar la ejecución con cliente externo de la serie de tiempos.

```powershell
.\benchmarks\Run-Updates.ps1 -HostTest -Rounds 3
.\benchmarks\Run-Updates.ps1 -InspectHost -Rounds 1
```

Para las regresiones nativas, con `FluentWinUITestHost=true`, `Platform=x64`, `WindowsPackageType=None` y `EnableWinAppRunSupport=false` en el entorno, compilar `FluentWinUI/FluentWinUI.csproj` en Release. Ejecutar el host con `--test-text-box`, `--test-motion` y `--test-scroll`, cada una en `--raster` y `--gpu`. Comprobar el informe temporal de cada PID. Para los controles comparativos usar `Run-Updates.ps1 -Rounds 1` sin selector y con `-Images`, `-Text` y `-InputTest`, con `FLUENT_VERIFY_UPDATES=1` para las lecturas de píxeles compatibles. Ejecutar `Run-Comparison.ps1 -Rounds 1` aparte.

Para el motor aislado usar la [receta de M6](INPUT.md#reproducción) con `--benchmark` y después una ejecución por opción `--benchmark-layout`, `--benchmark-images`, `--benchmark-text` y `--benchmark-input` con compilación escalonada desactivada. Hacer la compilación normal desde una sesión sin las variables de prueba.

### Informes temporales

| Serie | Carpeta |
| --- | --- |
| Base M7 | `FluentHost-c3ec4ac9-5697-4c6c-8719-47081bcef3d2` |
| Final M7 | `FluentHost-25a022b7-6242-4643-8af0-288871f453c8` |
| Cliente UIA | `FluentHost-22f8639e-a96c-46e3-aee2-06079d59cc40` |
| Cliente UIA y recortes fraccionarios | `FluentHost-d9699194-8d7c-41d3-8fbf-0cdf0e2631d1` |
| Serie interrumpida con cinco referencias en 1-Raster | `FluentHost-5c0661d2-c814-4f67-8d07-338429ce6e62` |
| Regresión M6 | `FluentInput-a6558905-0bff-4297-9ddc-ab5c1fb37eb0` |
| Scroll | `FluentComparison-82f2aae2-a6b5-4ab4-96eb-077cd60719c9` |
