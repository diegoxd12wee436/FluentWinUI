# Generación de UI · Ensayo del 30 de diciembre de 2026

Se generó en esta sesión una pareja de soluciones por enunciado con el mismo asistente. Se escribió C# primero en los casos 1 y 3, XAML primero en el 2. No son sesiones independientes. Los dos proyectos de comprobación compilaron al primer intento, sin corregir los seis fragmentos.

| Caso | Enunciado | C# | XAML | Intentos C# / XAML | Reparaciones |
| --- | ---: | ---: | ---: | --- | ---: |
| Formulario | 39 | 46 | 62 | 1 / 1 | 0 |
| Lista de altura fija | 33 | 34 | 65 | 1 / 1 | 0 |
| Tarjetas | 39 | 69 | 103 | 1 / 1 | 0 |
| Suma | 111 | 149 | 230 | | 0 |

Se midió el texto de las especificaciones y el código, sin costo de herramientas, conversación o razonamiento. Se siguió el [protocolo de tokenización](../docs/plan/PLAN-UI-CSharp.md) con o200k_base, LF y sin salto final. Recuento individual de cada bloque. El segundo fragmento C# incluye un salto y el auxiliar. Se colocó el auxiliar en la clase para compilar. No se cobraron las declaraciones compartidas del arreglo Names (Ana, Diego, Alba), el método Save, la página ni los imports.

El proyecto C# en Release montó las vistas con Core y Skia a 520 × 380 DIPs. Se comprobaron las alturas, una activación de Save, los tres nombres visibles y dos tarjetas de 140 × 80. El proyecto XAML de WinUI x64 compiló los tres elementos bajo StackPanel con x:Bind y el evento Click. No se ejecutó la ventana XAML ni se midió paridad visual. La lista tiene requisitos explícitos de altura y selección que cambian el costo frente a la lista predeterminada del estudio previo. Evitar extrapolar un porcentaje de ahorro a otras pantallas.

## 1. Formulario

Muestra una pila vertical con separación 8, el texto Cuenta, un editor con marcador Alias y un botón Aplicar que invoque Save. Los tres hijos miden 36 de alto.

```csharp
VStack(
    Text("Cuenta").Height(36),
    TextBox("alias", "Alias").Placeholder("Alias").Height(36),
    Button("Aplicar", Save).Height(36)
).Gap(8)
```

```xml
<StackPanel Spacing="8">
    <TextBlock Text="Cuenta" Height="36" />
    <TextBox PlaceholderText="Alias" AutomationProperties.Name="Alias" Height="36" />
    <Button Content="Aplicar" Click="Save" Height="36" />
</StackPanel>
```

## 2. Lista

Lista de solo lectura, sin selección, con los valores del arreglo Names. Altura 120 y filas de 40. Incluye cualquier método de presentación necesario.

```csharp
TextList("people", Names.Length, 40, NameAt, Text("")).Height(120)
static string NameAt(int i) { return Names[i]; }
```

```xml
<ListView Height="120" ItemsSource="{x:Bind Names}" SelectionMode="None">
    <ListView.ItemContainerStyle>
        <Style TargetType="ListViewItem">
            <Setter Property="Height" Value="40" />
        </Style>
    </ListView.ItemContainerStyle>
</ListView>
```

## 3. Tarjetas

Dos tarjetas horizontales con separación 10. Cada una mide 140 por 80, relleno 8, fondo #162338 y radio 12. Texto blanco Norte y Sur respectivamente.

```csharp
HStack(
    Text("Norte").Size(140, 80).Padding(8).Background("#162338").BorderRadius(12).Color("#FFFFFF"),
    Text("Sur").Size(140, 80).Padding(8).Background("#162338").BorderRadius(12).Color("#FFFFFF")
).Gap(10)
```

```xml
<StackPanel Orientation="Horizontal" Spacing="10">
    <Border Width="140" Height="80" Padding="8" Background="#162338" CornerRadius="12">
        <TextBlock Text="Norte" Foreground="White" />
    </Border>
    <Border Width="140" Height="80" Padding="8" Background="#162338" CornerRadius="12">
        <TextBlock Text="Sur" Foreground="White" />
    </Border>
</StackPanel>
```



## Protocolo de evaluación de agentes (pendiente de ejecutar)

El ensayo anterior queda como referencia histórica, no como resultado del motor actual. Ejecutar la comparación definitiva cuando la API esté estabilizada. Incluye tres candidatos sobre Windows: FluentWinUI, Microsoft.UI.Reactor y WinUI XAML. No usar sus mediciones de rendimiento de ejecución para inferir costo de generación.

### Tareas equivalentes

Entregar a cada agente la misma especificación, datos deterministas, imágenes de referencia y proyecto vacío funcional del candidato. Cada solución debe crear la misma interacción con los mismos requisitos; no exigir la sintaxis o presets de un candidato al resto.

| Tarea | Pantalla y datos | Pruebas mínimas |
| --- | --- | --- |
| F01 · Cuenta | 640×480 DIP; nombre, correo, avisos, botón Guardar; estado y error visibles. | Guardar inválido muestra error; válido cambia estado; Tab y teclado activan controles. |
| F02 · Biblioteca | 800×600 DIP; 10.000 registros deterministas, lista desplazable, filtro, selección. | Buscar «042» muestra registros correctos; seleccionar y volver a redimensionar conserva identidad; scroll al último registro. |
| F03 · Dashboard | 1024×640 DIP; cuatro indicadores y gráfico de los valores 30, 50, 43, 70; tema oscuro y claro. | Cambio de tema, valores correctos, no solapamiento a 640×480, sin truncar etiquetas. |
| F04 · Menú animado | 800×600 DIP; barra lateral retráctil, pestañas Inicio/Proyectos/Perfil; transición de 200 ms y control de movimiento reducido. | Estado inicial y final correctos, cambio rápido de pestañas sin estado obsoleto, teclado, desactivar movimiento. |
| F05 · Tarjeta interactiva | 800×600 DIP; catálogo de tres tarjetas con imagen propia, título, favorito y detalle; elevación visual con hover, modal con cierre. | Favorito persiste, modal abre y cierra por Escape y botón, el puntero y el teclado alcanzan sus controles; capturas sin recortes. |

Usar datos e imágenes locales idénticos y libres de dependencias externas. Crear las referencias visuales estáticas antes de los ensayos; no tomarlas de una implementación de un candidato. Las comparaciones deben cubrir tamaños, jerarquía, tipografía, legibilidad, colores y controles; no exigir identidad de píxel entre motores con diferente renderizado tipográfico.

### Método

- Fijar versiones exactas de los tres frameworks, compilador, Windows, hardware, modelo, nivel de razonamiento, presupuesto y timeout. Usar los mismos datos y límites por sesión. Tres repeticiones independientes por tarea y candidato (45 sesiones); alternar el orden. Cada sesión parte de proyecto limpio y contexto nuevo, sin ver soluciones ajenas. No usar un solo chat para generar los tres candidatos.
- Preparar dependencias y plantillas antes de cronometrar. La primera variante mide la experiencia real con documentación/herramientas propias de cada candidato (guía, preview, diagnóstico); una variante adicional con contexto equivalente separa el efecto de la API del ecosistema. No repartir manualmente a un candidato información que el otro deba descubrir.
- Un verificador ejecuta el build y la batería de interacción sobre Windows; las vistas previas portables ayudan a corregir, pero no sustituyen esta comprobación. Guardar capturas de los estados y de tamaños alternos. Evaluación visual ciega según rúbrica de 0–2 por composición, contraste/legibilidad, consistencia, interacción visible y adaptación; aprobar con al menos 8/10, ningún cero, y todas las comprobaciones funcionales. No aprobar una captura simulada o una app que no ejecuta.
- Medir el consumo total por sesión hasta la primera aprobación (o agotamiento), no solo el código final. Registrar usage real del proveedor por llamada: entrada no cacheada, entrada cacheada, salida, razonamiento si lo expone, y total según su semántica (no sumar dos veces los tokens de razonamiento incluidos en salida). Incluir instrucciones, lecturas de documentación, herramientas, errores y correcciones contabilizados por el proveedor. Si no existe usage completo, informar cobertura y separar el conteo estimado o200k_base del consumo real. Registrar también número de compilaciones y reparaciones, éxito al primer intento, tiempo y tokens finales de código como métrica secundaria.
- Una sesión fallida cuenta como fallo y conserva su gasto; informar éxito y eficiencia juntos. Reportar mediana, dispersión y resultados por tarea y candidato. No concluir «mejor» si el éxito o la calidad visual empeoran, ni presentar una diferencia de líneas como una reducción de tokens o costo. Comparar resultados con el mismo denominador, versión y presupuesto. No repetir benchmarks de CPU/RAM XAML históricos para medir generación.

### Registro reproducible

Una fila CSV por sesión:
```csv
task,framework,framework_commit,model,reasoning,run,mode,passed,functional_checks,visual_score,first_build_passed,first_attempt_approved,build_attempts,repairs,input_tokens,cached_input_tokens,output_tokens,reasoning_tokens,total_tokens,usage_coverage,final_code_tokens,elapsed_seconds,artifact_path
```

Conservar el proyecto, logs de compilación y pruebas, capturas y trazas de consumo de cada sesión (sin secretos). Dejar vacíos los campos no provistos por el servicio y explicar por qué; no escribir cero por falta de datos. El resultado de R18 es infraestructura para esta evaluación, no una comparación nueva ejecutada.
