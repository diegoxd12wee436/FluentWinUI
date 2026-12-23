# M8 · Arranque y ciclo de vida

**La mayor muestra de memoria privada al abrir una ventana GPU bajó de 326,04 a 181,02 MiB.** En la serie sin recolección forzada quedaron 146,08 MiB tras el reposo, frente a 201,99 MiB en la base. La mediana de las 19 reaperturas pasó de 132,40 a 123,96 ms en GPU y de 79,12 a 101,97 ms en Raster. La de XAML fue de 200,01 a 210,51 ms. En la serie final XAML tardó 1,70× lo que GPU y 2,06× lo que Raster al reabrir. Los cocientes correspondientes de CPU fueron 1,63× y 2,17×.

**El coste de la primera ventana sigue alto.** En la serie final la primera apertura GPU tardó 2210,68 ms frente a 242,89 ms en XAML y 374,66 ms en Raster. El cambio beneficia las reaperturas cercanas. La primera apertura de cada proceso tiene una sola muestra y los procesos se ejecutaron de forma secuencial. El control XAML también varió. No se alcanzó el objetivo de 10× frente a XAML.

En el control con recolección forzada la mediana de reapertura GPU pasó de 1443,35 a 110,08 ms, una mejora propia de 13,11×. Mantener la conexión ocupó más memoria entre ciclos, de 57,57 a 130,36 MiB privados tras la recogida. Una vez en reposo quedaron 56,50 MiB frente a 58,10 MiB. Este control fuerza finalizadores y muestrea memoria de adaptador desde otro proceso. Para estimar el uso habitual se debe leer primero la serie normal.

## Cambios y límites

- [ANGLE](../FluentWinUI/Hosting/AngleGpuSurface.cs). Al descargar la última superficie Performance se mantiene una referencia al display EGL durante 750 ms en el despachador. Se liberan la cadena de presentación, la superficie, el contexto GL y los recursos de Skia de la ventana. La siguiente apertura registra su propio propietario antes de soltar la referencia temporal y vuelve a comprobar el LUID. El temporizador o el inicio del cierre del despachador liberan la reserva. El plazo depende de que el despachador atienda el evento. Se evita una segunda llamada a MakeCurrent al recrear la superficie.
- [Energía](../FluentWinUI/Hosting/FluentSurface.Power.cs). El host observa los cambios de ahorro de energía del sistema solo en Auto, si el renderer está cargado. Cambiar el perfil de un backend Raster explícito conserva el destino de dibujo.
- [Foco](../FluentWinUI/Hosting/FluentSurface.cs) y [restauración](../FluentWinUI/Hosting/FluentSurface.Motion.cs). Cuando se pierde temporalmente el destino o vuelve a mostrarse la ventana, se consulta de forma diferida el editor que WinUI mantiene enfocado. Se sincroniza la escena si no tiene otro destino y el control sigue visible y pertenece a esa superficie. No se fuerza el foco de teclado.
- En la base normal, 19 restauraciones de Raster y 16 de GPU todavía esperaban el foco lógico al recibir el primer cuadro con foco nativo. En la versión final fueron cero en los dos motores. El tiempo al primer cuadro de restauración subió en los tres motores. No se puede aislar la causa con estas series.

## Protocolo

Base local posterior a [M7](HOST.md) sobre `88ac033`. Release x64 sin empaquetar, un proceso nuevo por motor y serie, orden GPU, Raster y XAML. Un solo monitor disponible y escala real de 1,25 en todos los puntos de control. El perfil de Fluent fue Performance. Se comprobó ANGLE D3D11 sobre NVIDIA GeForce GTX 1650 y controlador 32.0.16.2140, sin cambio de adaptador ni fallback. XAML elige su dispositivo.

La [sonda de ciclo de vida](../tests/FluentWinUI.WinUI.Smoke/LifecycleScenario.cs) reutiliza la [ventana y los 50 campos de M7](../tests/FluentWinUI.WinUI.Smoke/HostScenario.cs). Las mediciones se hicieron en procesos separados para evitar que las consultas de memoria o la observación del compositor alterasen la serie principal.

1. **Proceso.** Desde StartTime hasta preparar una ventana auxiliar oculta. Incluye la inicialización de WinUI. La ventana auxiliar mantiene vivo el despachador. Se esperan 200 ms antes del formulario. El tiempo de proceso se calcula con la hora del sistema. El resto usa Stopwatch.
2. **Primera apertura y 19 reaperturas.** Desde crear la ventana del formulario hasta Rendering con dimensiones válidas. Fluent exige también que el host haya dibujado. Se comprueban los 50 editores, el área visible de 432 × 384 DIPs y las identidades. Los ciclos pares consultan explícitamente los peers de UI Automation. Los impares omiten esas consultas, aunque Windows puede realizar otras.
3. **Interacción y recuperación.** Recorrer los campos 0 a 4, editar texto Unicode y seleccionar tres caracteres. El campo 4 queda en solo lectura durante la transición para aislarla de pulsaciones externas. Se minimiza, restaura y cambia el tamaño alternando 8 y 16 DIPs adicionales. Tras restaurar se mide el primer callback con el foco nativo y el cuadro de Fluent. Se comprueba también la escena en un callback posterior, tras 250 ms y después del cambio de tamaño. Se exige la conservación de texto, selección, foco, recorte y backend. La ruta de cambio de pantalla solo se ejecuta con varios monitores. Falta validar un cambio real de DPI.
4. **Reposo.** En visible y minimizado se esperan 100 ms y se observa una ventana de 120 ms solicitados. El contador de cuadros del host mide dibujos de Fluent. Los callbacks Rendered de WinUI se cuentan en una serie aparte, también durante los 120 ms posteriores a Close. Ninguno de los dos contadores prueba presentación física.
5. **Cierre.** Se sueltan referencias fuertes de la sonda y se muestrea después de 120 ms. El control con GC ejecuta tres recolecciones con espera de finalizadores fuera del hilo UI y pausas de 60 ms. Tras la última ventana se esperan 2200 ms y se repite la recolección únicamente en el control. Se cuentan referencias débiles a ventanas, raíces, editores y peers observados. Sus proyecciones WinRT pueden volver a materializarse. La serie normal deja actuar a la GC del proceso.
6. **Disponibilidad.** En construcción e inspección del formulario se cede el hilo cada 32 pasos o al alcanzar 24 ms, según [M6](INPUT.md). Cada transición espera de forma asíncrona su destino. La tanda más larga se refiere a los bucles instrumentados. Una operación individual puede superar 24 ms. La creación de recursos nativos y el trabajo interno de WinUI no son divisibles por la sonda.

## Cómo leer los resultados

Las [series históricas por ciclo](#calcular-y-comprobar-las-tablas) cubren 240 aperturas válidas en doce procesos. Cada celda compara **antes → después**. El inicio de proceso y la primera ventana tienen una muestra cada uno. El resto son medianas de los ciclos 2 a 20, salvo las excepciones indicadas. El P95 de reapertura por rango más próximo es el mayor de los 19 valores. El foco verificado incluye la espera hasta otro callback desde el inicio de la restauración, incluso si el foco ya coincidía en el primero.

- **CPU y tandas en ms.** La CPU con ventana incluye la apertura y llega hasta la comprobación del cambio de tamaño. La CPU de cierre incluye la espera de 120 ms y las consultas previas a la recolección. La mediana de cero en reposo es compatible con actividad esporádica dada la resolución observada de 15,625 ms. El tiempo de cierre mide la llamada de desmontaje. La tanda máxima y el recuento de restauraciones con foco lógico pendiente en el primer cuadro abarcan los 20 ciclos.
- **Memoria privada en MiB.** Se muestra la primera lectura antes del montaje, el máximo entre las 20 aperturas y la lectura única tras el reposo final. Tras cerrar se usa `settled`, que incluye la recogida solo en el control. Los bytes UI son asignaciones administradas en el hilo de la ventana. En los JSON las memorias y cachés se expresan en bytes. Las lecturas de inicio y reposo final son únicas por proceso. Los cuadros de XAML sin instrumento se dejan vacíos.
- **Referencias.** Las cuatro primeras columnas cuentan los objetos observables de todas las ventanas al final del proceso, antes de salir. Las dos últimas cuentan en cuántos de los diez ciclos de cada grupo seguían accesibles los cinco editores que recibieron foco en esa ventana al muestrear tras cerrar. Los grupos se distinguen por la consulta explícita a UIA.

## Serie normal

| Motor | Inicio ms | CPU inicio ms | Privada al iniciar MiB | Primera ventana ms | CPU primera ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 370,79 → 304,92 | 421,88 → 312,50 | 29,20 → 29,42 | 303,04 → 242,89 | 265,63 → 171,88 |
| Raster | 332,21 → 334,16 | 375,00 → 406,25 | 29,31 → 29,54 | 363,07 → 374,66 | 359,38 → 375,00 |
| GPU | 302,75 → 532,86 | 390,63 → 406,25 | 29,63 → 29,33 | 2058,56 → 2210,68 | 671,88 → 875,00 |

| Motor | Reapertura ms | P95 ms | CPU al abrir ms | Bytes UI al abrir | Restauración ms | Foco verificado ms | Cierre ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 200,01 → 210,51 | 385,14 → 363,30 | 187,50 → 203,13 | 58784 → 58784 | 20,10 → 29,33 | 40,47 → 47,36 | 25,75 → 25,68 |
| Raster | 79,12 → 101,97 | 118,17 → 161,89 | 93,75 → 93,75 | 470008 → 468592 | 18,08 → 30,03 | 36,25 → 47,44 | 11,35 → 11,46 |
| GPU | 132,40 → 123,96 | 156,00 → 166,66 | 140,63 → 125,00 | 446600 → 456576 | 18,71 → 31,15 | 36,79 → 49,73 | 10,86 → 12,80 |

| Motor | CPU con ventana | CPU cierre | CPU reposo | CPU minimizada | Tanda máxima | Foco pendiente |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 375,00 → 437,50 | 31,25 → 46,88 | 0,00 → 0,00 | 0,00 → 0,00 | 135,17 → 24,85 | 0 → 0 |
| Raster | 265,63 → 281,25 | 15,63 → 15,63 | 0,00 → 0,00 | 0,00 → 0,00 | 5,67 → 4,93 | 19 → 0 |
| GPU | 328,13 → 359,38 | 15,63 → 15,63 | 0,00 → 0,00 | 0,00 → 0,00 | 4,66 → 5,12 | 16 → 0 |

| Motor | Antes de montar | Al abrir | Máxima al abrir | Minimizada | Tras cerrar | Reposo final |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 30,21 → 30,18 | 108,37 → 109,32 | 142,70 → 140,41 | 105,93 → 111,73 | 107,90 → 111,64 | 116,87 → 122,18 |
| Raster | 30,15 → 30,38 | 74,76 → 74,71 | 82,84 → 88,64 | 72,55 → 71,84 | 72,87 → 73,17 | 67,75 → 68,16 |
| GPU | 30,27 → 30,21 | 269,79 → 165,16 | 326,04 → 181,02 | 259,16 → 164,80 | 268,25 → 164,73 | 201,99 → 146,08 |

| Motor | Ventanas finales | Raíces finales | Editores finales | Peers finales | Cinco sin UIA | Cinco con UIA |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 5 → 5 | 5 → 6 | 250 → 300 | 150 → 150 | 10 → 10 | 10 → 10 |
| Raster | 2 → 2 | 7 → 7 | 100 → 100 | 6 → 6 | 10 → 10 | 10 → 10 |
| GPU | 2 → 2 | 7 → 7 | 100 → 100 | 6 → 6 | 10 → 10 | 10 → 10 |

## Control con recolección forzada

| Motor | Inicio ms | CPU inicio ms | Privada al iniciar MiB | Primera ventana ms | CPU primera ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 284,94 → 278,89 | 359,38 → 406,25 | 29,38 → 29,15 | 238,02 → 239,67 | 218,75 → 218,75 |
| Raster | 300,29 → 296,90 | 437,50 → 406,25 | 29,38 → 29,55 | 337,88 → 334,45 | 343,75 → 312,50 |
| GPU | 311,31 → 319,58 | 359,38 → 406,25 | 29,49 → 29,64 | 1711,67 → 2115,77 | 718,75 → 828,13 |

| Motor | Reapertura ms | P95 ms | CPU al abrir ms | Bytes UI al abrir | Restauración ms | Foco verificado ms | Cierre ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 183,47 → 186,54 | 214,43 → 244,24 | 171,88 → 187,50 | 66968 → 61968 | 19,25 → 19,18 | 35,53 → 39,22 | 23,10 → 25,97 |
| Raster | 78,78 → 88,77 | 91,26 → 165,09 | 78,13 → 93,75 | 456360 → 454240 | 19,29 → 19,53 | 36,86 → 41,17 | 11,43 → 10,71 |
| GPU | 1443,35 → 110,08 | 1478,89 → 143,12 | 328,13 → 109,38 | 463368 → 462344 | 19,18 → 19,61 | 38,17 → 41,96 | 10,95 → 11,51 |

| Motor | CPU con ventana | CPU cierre | CPU reposo | CPU minimizada | Tanda máxima | Foco pendiente |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 375,00 → 390,63 | 15,63 → 46,88 | 0,00 → 0,00 | 0,00 → 0,00 | 24,02 → 24,01 | 0 → 0 |
| Raster | 218,75 → 281,25 | 15,63 → 15,63 | 0,00 → 0,00 | 0,00 → 0,00 | 5,40 → 4,62 | 19 → 0 |
| GPU | 500,00 → 296,88 | 31,25 → 15,63 | 0,00 → 0,00 | 0,00 → 0,00 | 4,78 → 5,01 | 17 → 0 |

| Motor | Antes de montar | Al abrir | Máxima al abrir | Minimizada | Tras cerrar | Reposo final |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 30,20 → 30,23 | 57,21 → 60,25 | 68,58 → 68,53 | 59,01 → 60,98 | 57,13 → 60,56 | 60,20 → 62,59 |
| Raster | 30,18 → 30,41 | 53,39 → 52,04 | 67,26 → 61,58 | 53,28 → 52,07 | 54,44 → 50,84 | 51,50 → 51,32 |
| GPU | 30,29 → 30,52 | 111,82 → 130,52 | 114,30 → 136,13 | 113,66 → 130,54 | 57,57 → 130,36 | 58,10 → 56,50 |

| Motor | Ventanas finales | Raíces finales | Editores finales | Peers finales | Cinco sin UIA | Cinco con UIA |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| XAML | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 |
| Raster | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 9 → 2 | 8 → 2 |
| GPU | 0 → 0 | 0 → 0 | 0 → 0 | 0 → 0 | 1 → 0 | 0 → 5 |

## Recursos y recuperación

En la serie normal la **media** de reapertura fue de 219,77 → 219,22 ms en XAML, 83,96 → 107,53 ms en Raster y 133,53 → 128,40 ms en GPU. El P95 empeoró tanto en GPU como en Raster. En el control con GC las medias respectivas fueron 185,98 → 191,05 ms, 80,63 → 99,96 ms y 1397,77 → 112,81 ms.

- **Conexión.** En ambas series base de GPU se observaron cero displays de ANGLE al comprobar cada cierre. En ambas series finales quedó uno tras los 20 cierres y al iniciar las 19 reaperturas. Tras el reposo final quedaron cero en todos los procesos. La caché de recursos de Skia al abrir en GPU fue de 1 398 400 bytes, con un máximo de 1 491 200 tras redimensionar.
- **Dibujo.** En las reaperturas normales de GPU las medianas fueron 0,24 → 0,29 ms de dibujo y 16,57 → 16,58 ms de envío incluido el intercambio de buffers. Dentro de ese intervalo, la mediana de SwapBuffers fue de 1,69 → 0,98 ms. En Raster el dibujo pasó de 0,45 a 0,48 ms. En el JSON `openSubmitMs` incluye `openSwapMs` y `submitMs` incluye `swapMs`. Los campos sin prefijo de apertura acumulan hasta el cambio de tamaño. Los ceros de instrumentación de Skia en XAML indican que esa ruta no se usa.
- **Retención.** Con GC los cinco editores se siguieron viendo en 4 de 20 cierres de Raster y 5 de 20 de GPU en la versión final. Los cinco casos GPU coincidieron con consultas de peers. Los grupos alternan en un orden fijo y no permiten atribuir una causa. Tras el reposo y la última recolección quedaron cero referencias observadas en los seis procesos del control. Las referencias de la serie normal impiden dar por inmediata la liberación. Estas observaciones no permiten concluir que haya una fuga acumulativa.
- **Visibilidad.** En las doce series principales no hubo dibujos de Fluent en los intervalos minimizados. Con la ventana visible en reposo hubo un dibujo en Raster en el ciclo 20 de la serie normal final. Todos los demás intervalos observados de Fluent dieron cero.

### Memoria de adaptador

Los [628 registros históricos de contadores](#calcular-y-comprobar-las-tablas) proceden de los procesos con GC. Se consultó GPU Process Memory desde PowerShell por PID y LUID. La tabla recoge máximos **muestreados** en MiB. El muestreo no cubre todos los instantes y no debe sumarse a la memoria privada.

| Motor | Compartida F9E3 | Dedicada FE4D | Compartida FE4D |
| --- | ---: | ---: | ---: |
| XAML | 99,33 → 98,15 | sin muestra | sin muestra |
| Raster | 302,32 → 377,82 | sin muestra | sin muestra |
| GPU | 103,74 → 98,65 | 17,87 → 19,49 | 4,61 → 4,74 |

FE4D coincide con el LUID de la GTX 1650 usada por ANGLE. Las dos últimas lecturas de ese adaptador, una por contador, fueron cero tanto antes como después. En F9E3 se observaron los tres procesos. **En Raster la última lectura compartida coincidió con el máximo en ambas versiones** y aumentó 75,50 MiB. La caída de referencias gestionadas no explica este comportamiento. Se ensayó un cambio en el manejo del búfer de Raster detrás de los editores y se descartó el cambio porque el crecimiento persistía. Queda por seguir la vida de los recursos del compositor en series más largas.

### Observación independiente de WinUI

Con `-ObserveRendered`, las 60 ventanas finales de XAML, Raster y GPU registraron cero callbacks durante el reposo visible y minimizadas y uno durante la muestra posterior a cada cierre. En la base se completaron 20 ciclos de GPU y 20 de XAML, con cero en los dos reposos y, tras cerrar, uno en GPU y entre uno y tres en XAML. El evento es global y la suscripción puede alterar el ritmo.

En la base Raster se agotó la espera por la coincidencia del foco al restaurar en los ciclos 9 y 12 de dos intentos separados de este control. El editor nativo era `field4` y la escena carecía de destino. Se excluyeron ambas ejecuciones incompletas. También se excluyeron ensayos iniciales en los que la ventana activa recibió pulsaciones ajenas a la sonda. Todas las series principales comparadas comparten la protección de solo lectura durante la transición. No se modificó el perfil del usuario.

## Regresiones

- **Motor aislado.** Pasó Smoke en Release, con las huellas anteriores de M1, M2, M4, M5 y M6. Se repitieron layout, imágenes, texto y entrada con la compilación escalonada desactivada.
- **Sondas nativas.** Pasaron TextBox en ambas direcciones de cambio de backend y movimiento en BatterySaver, con 15 cuadros en 513 ms en Raster y 16 en 501 ms en GPU. Ninguna dibujó al minimizar o colapsar el indicador. La sonda de scroll contabilizó 720 cuadros en Raster y 721 en GPU para 720 posiciones.
- **Actualizaciones y entrada.** Una ronda por motor, con verificación de píxeles en los casos compatibles. CPU en ms en orden XAML / Raster / GPU. M3 fijo dio 562,50 / 500,00 / 453,13 y variable 703,13 / 500,00 / 203,13. M4 imágenes dio 437,50 / 718,75 / 593,75. M5 texto dio 1843,75 / 750,00 / 828,13. M6 pintura dio 2203,13 / 562,50 / 421,88. En cada uno de los cuatro recorridos de 512 acciones hubo al menos 15 cesiones. Las tandas más largas duraron 63,81 / 3,89 / 2,85 ms.
- **Host y accesibilidad.** Los tres motores completaron edición, foco, scroll, peers, retirada y cierre de M7. La comprobación tardía de GPU conservaba los editores `field0` a `field4` y sus cinco peers. Los otros dos motores dieron cero. En una ronda independiente con cliente externo UIA y recortes fraccionarios pasaron rol Edit, nombre, foco, valor y selección en los tres motores. En esa ronda quedaron cero editores y peers observables tras cerrar. Persiste el síntoma intermitente de [M7](HOST.md). Narrador y composición IME sin confirmar siguen pendientes.

### Scroll comparativo

Una ronda antes y otra después, escala 1,25 y 720 pasos. Los tres motores dieron cero esperas adicionales. Tiempos en ms.

| Motor | CPU | Duración | P95 de paso | Layout instrumentado | Dibujo |
| --- | ---: | ---: | ---: | ---: | ---: |
| XAML | 3046,88 → 2828,13 | 5991,15 → 5998,06 | 8,50 → 8,47 | — | — |
| Raster | 2437,50 → 2375,00 | 5991,27 → 5993,23 | 8,50 → 8,44 | 32,78 → 34,59 | 217,52 → 234,23 |
| GPU | 1531,25 → 1421,88 | 5990,30 → 5998,90 | 8,47 → 8,43 | 27,87 → 26,05 | 65,01 → 63,94 |

En GPU el envío con intercambio bajó de 326,85 a 287,33 ms. SwapBuffers pasó de 195,55 a 161,28 ms. La diferencia de 131,30 → 126,04 ms incluye el envío y el coste del puente y los contadores. La caché máxima registrada fue de 3 727 104 bytes en ambas rondas. La razón final de CPU XAML/GPU fue de 1,99×. Los tres recorridos duraron unos seis segundos, como en M7. No se reprodujeron los doce segundos de GPU de [M6](INPUT.md). Faltan trazas de Present para valorar la presentación física.

## Reproducción

### Preparar dos copias independientes

Usar Windows x64, PowerShell 7.2 o posterior, Git con las dos revisiones disponibles, el SDK de .NET 10 y las dependencias de WinUI del proyecto. Desde la raíz, en una sesión dedicada, exportar ambas versiones en directorios nuevos. Para medir únicamente el árbol actual basta con asignar `$final = $PWD.Path` y omitir la base.

```powershell
$ErrorActionPreference = 'Stop'
$base = .\benchmarks\New-LifecycleBaseline.ps1 -Destination artifacts/m8-base
$final = .\benchmarks\New-LifecycleBaseline.ps1 -Destination artifacts/m8-final -Final
```

[New-LifecycleBaseline.ps1](New-LifecycleBaseline.ps1) exporta los proyectos, las pruebas y las herramientas públicas. La versión final usa `04baf41`. La base conserva ese árbol y sustituye únicamente `FluentSurface.cs`, `FluentSurface.Motion.cs`, `FluentSurface.Power.cs` y `AngleGpuSurface.cs` de `FluentWinUI/Hosting` por sus versiones de `88ac033`. En el último archivo repone solo la instrumentación de prueba de `SwapTicks`, `ActiveDisplays` y SwapBuffers. La base completa de M7 estaba en el árbol de trabajo al comenzar M8.

### Ejecutar una vez por versión

Mantener el escritorio activo y el foco en las sondas. Ejecutar en serie. El primer comando de medición compila el host e inicia 20 aperturas por motor. Los controles de GC, Rendered y scroll se ejecutan en procesos independientes. Si falla una sonda, detener la secuencia, comprobar que su ventana haya salido y repetir la serie completa en un directorio nuevo. No mezclar intentos incompletos. Se puede conservar el mismo host verificado con `-NoBuild`.

```powershell
function Invoke-M8Series([string]$Tree) {
    $ErrorActionPreference = 'Stop'
    Push-Location -LiteralPath $Tree
    try {
        if (Get-Process -Name FluentWinUI -ErrorAction SilentlyContinue) { throw 'FluentWinUI abierto' }
        $out = Join-Path $PWD 'artifacts/m8'
        $modes = 'Gpu','Raster','Xaml'
        .\benchmarks\Run-Lifecycle.ps1 -Modes $modes -OutputDirectory "$out/Normal"
        .\benchmarks\Run-Lifecycle.ps1 -Modes $modes -OutputDirectory "$out/GC" -Collect -NoBuild
        .\benchmarks\Run-Lifecycle.ps1 -Modes $modes -OutputDirectory "$out/Rendered" -ObserveRendered -NoBuild
        .\benchmarks\Run-Comparison.ps1 -Rounds 1 -OutputDirectory "$out/Scroll" -NoBuild
    } finally { Pop-Location }
}
Invoke-M8Series $base
Invoke-M8Series $final
```

[TestHost.ps1](TestHost.ps1) fija Release x64, `win-x64`, `FluentWinUITestHost=true`, `WindowsPackageType=None` y `EnableWinAppRunSupport=false`. Los resultados e intermedios de compilación se aíslan en `artifacts/benchmark-host`. Sin `-NoBuild` se fuerza una compilación no incremental. Con el modificador, los tres scripts de medición verifican las huellas SHA-256 de entradas locales y salida completa, la configuración, la ubicación y el SDK. Cada informe incluye `host.identity`. Si cambia la identidad, compilar otra vez y usar un directorio de resultados nuevo. No compilar otra versión en la misma carpeta mientras se mide.

Para las demás regresiones seguir la [receta de M7](HOST.md#reproducción). [Run-Updates.ps1](Run-Updates.ps1) también admite `-NoBuild`, por ejemplo con `-HostTest -Rounds 1` y después con `-InspectHost -Rounds 1`. Smoke usa su propio proyecto. Para compilar la aplicación normal en una sesión limpia, usar `dotnet build FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -p:SelfContained=true`. La opción explícita permite compilar sin el perfil local de publicación. En la comprobación se conservó el aviso IL2104 de SkiaSharp.Views.WinUI.Native.Projection.

### Calcular y comprobar las tablas

[Measure-Lifecycle.ps1](Measure-Lifecycle.ps1) lee los JSON recién generados y los contadores por proceso de la serie con GC. Cada versión debe contener `Normal`, `GC`, `Rendered` y `Scroll` del mismo host. El cálculo comprueba el orden de los ciclos, el motor, la serie, las escalas y el dispositivo GPU. Si se omite `-Before`, genera las columnas de una sola versión. Los tiempos y el estado de memoria dependen de la ejecución.

```powershell
$before = Join-Path $base 'artifacts/m8'
$after = Join-Path $final 'artifacts/m8'
.\benchmarks\Measure-Lifecycle.ps1 -Before $before -After $after |
    Set-Content -LiteralPath "$final/artifacts/comparacion.md" -Encoding utf8
.\benchmarks\Test-BenchmarkTools.ps1 -After $after
```

[Test-BenchmarkTools.ps1](Test-BenchmarkTools.ps1) contrasta el cálculo con valores de prueba en memoria. Para comprobar además la detección de obsolescencia, desde la **copia exportada** ejecutar `.\benchmarks\Test-BenchmarkTools.ps1 -After artifacts/m8 -CheckHost`. La prueba añade un archivo fuente vacío de nombre único, exige que el host quede invalidado, retira ese archivo y vuelve a comprobar la identidad.

El cálculo usa [las ventanas de muestreo indicadas arriba](#cómo-leer-los-resultados). La mediana de reapertura es el décimo valor ordenado de 19 y el P95 es el decimonoveno. El P95 de scroll es el valor 684 de 720. En memoria de adaptador se agrupa por PID, LUID completo y contador, y se convierte el máximo de bytes a MiB. Una lectura ausente figura como «sin muestra». Los sufijos de LUID de las tablas históricas dependen del equipo. Los rangos de Rendered se calculan aparte.

Si falla un control, se pueden calcular únicamente las series completas con `-Include Normal` o `-Include Normal,GC`. Los dos lados de una comparación deben haber completado las mismas series seleccionadas. El cálculo predeterminado exige los cuatro directorios.

### Procedencia de las muestras

Los identificadores corresponden a las carpetas temporales `FluentLife-<id>`. Las dos series base principales agrupan los tres motores. Las rutas temporales pueden caducar. La receta anterior genera datos nuevos sin depender de esas carpetas ni de ficheros privados.

| Serie | Identificador |
| --- | --- |
| Antes, normal | `5160f08f-3ac8-498e-b13d-95e74a4209c4` |
| Antes, con GC | `f0178970-1c91-4a06-be8e-2a6c735570c8` |
| Después, XAML, normal | `90b50165-17df-4e8d-8a67-d9a424db9d6a` |
| Después, XAML, con GC | `579ba066-6ff6-40b6-b6cd-1f9b3db1d667` |
| Después, Raster, normal | `7d636d0f-8094-415f-8828-cf7ba437689e` |
| Después, Raster, con GC | `03566d71-c923-4cfe-808c-6e98457484d0` |
| Después, GPU, normal | `3df24069-e6d4-4b26-b417-071e97d0626b` |
| Después, GPU, con GC | `1bc4bf02-203c-4118-87d2-be76c62b7443` |
| Rendered antes, GPU y fallo de Raster | `a5da0f70-7072-427d-8c10-17c9d4a496ed` |
| Rendered antes, XAML y segundo fallo de Raster | `26e585bb-eb30-493f-a853-0845aecab247` |
| Rendered después | `3c939ec1-3d5a-419c-af18-0f8a8da2f220` |

Scroll antes y después en `FluentComparison-691da859-4410-4768-9b27-926e4250363c` y `FluentComparison-eb662d08-0eb2-4965-ac8b-289611fbd47b`. Host y cliente externo en `FluentHost-19e8461e-cb48-4f50-af74-9c2dfbce8d60` y `FluentHost-ee5960ae-a985-4d37-8807-a253f77f667a`.

## Entrega a M9

La [primera comparación de M9](../docs/plan/RENDIMIENTO.md) debe separar construcción de la escena, montaje, layout y primer cuadro con los mismos controles y geometría. Distinguir el primer uso de ANGLE de las reaperturas dentro de los 750 ms y de las posteriores a la liberación del display. Mantener el seguimiento de memoria compartida de Raster y de los cinco editores, junto con la comprobación real de DPI en monitores con escalas diferentes.
