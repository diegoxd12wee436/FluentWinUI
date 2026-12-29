# FluentWinUI · Guía para la próxima sesión

El [análisis externo completo](ANALISIS-FLUENTWINUI.md) corresponde a `main` en `04c526d`. Sus ocho apartados incluyen propuestas y resultados comunicados por el autor. Valida cada hallazgo sobre la versión actual antes de cambiar código. Conserva el análisis original y registra aquí el progreso.

## Prompt para abrir una nueva ventana

> En modo Goal, lee `docs/plan/GOAL-FLUENTWINUI.md` y el apartado correspondiente del análisis enlazado. Completa solo la primera tarea pendiente. Reproduce el problema, corrígelo si se confirma, ejecuta las pruebas y actualiza el progreso.

## Primera sesión · Eventos asíncronos en Roslyn

**Objetivo** — Detectar los manejadores que pueden convertirse en `async void` y las tareas que se descartan dentro de una acción. Los manejadores que devuelven una tarea observada deben seguir compilando sin avisos incorrectos.

1. Lee `AGENTS.md` y [CHEATSHEET.md](../../CHEATSHEET.md). Comprueba la rama, el commit y los cambios locales. Preserva el trabajo pendiente y lista los archivos antes de editarlos.
2. Revisa el apartado 1 del análisis, [FluentAnalyzer.cs](../../FluentWinUI.Analyzers/FluentAnalyzer.cs), [FluentCodeFix.cs](../../FluentWinUI.CodeFixes/FluentCodeFix.cs) y [Check-FluentApi.ps1](../../tests/Check-FluentApi.ps1). Comprueba cómo resuelve C# las sobrecargas y cómo se identifican los tipos derivados de `FluentControl<T>`.
3. Añade pruebas que reproduzcan cada omisión antes de corregirla. Incluye casos válidos de control para cada diagnóstico.
4. Corrige los casos confirmados. Haz que el mensaje indique una solución válida para ese evento. Comprueba que las correcciones automáticas ofrecidas compilan y conservan el comportamiento.
5. Ejecuta las comprobaciones de abajo. Documenta qué fallaba, qué se corrigió y qué quedó sin verificar. Si el problema ya estaba resuelto, registra la evidencia y evita cambios innecesarios.

### Criterios de aceptación

- [x] Se comprueban `OnChange`, `OnSelect` y `OnKey` con lambdas asíncronas y referencias a métodos `async void` en los tipos aplicables.
- [x] Se detecta una tarea descartada dentro de un `if` sin atribuir al manejador las operaciones de otra función anidada.
- [x] Los manejadores síncronos válidos y las tareas observadas de `Button`, `OnClick` y `OnClickAsync` pasan sin falsos positivos.
- [x] Se comprueban el diagnóstico esperado y su ubicación. La guía sigue compilando y se ejecutan las pruebas de regresión.

Desde la raíz del repositorio, en Windows, ejecuta las comprobaciones pertinentes y registra sus resultados reales.

```powershell
pwsh -NoProfile -File tests/Check-FluentApi.ps1
dotnet run --project tests/FluentWinUI.Smoke/FluentWinUI.Smoke.csproj -c Release
dotnet build FluentWinUI/FluentWinUI.csproj -p:Platform=x64 -v:minimal
```

## Progreso · Una tarea por sesión

La numeración de pasos sigue el orden recomendado al final del análisis. Las tareas de documentación y distribución completan el apartado 8. Marca una tarea cuando tengas evidencia de su resultado.

- [x] **1. Analizador de eventos asíncronos.** Aplicar los criterios de la primera sesión.
- [ ] **2. Etiquetas e identidad.** Validar `Button` y `Checkbox` con ambos imports, argumentos con nombre, botones de icono, etiquetas repetidas y listas reordenables. Evaluar compatibilidad antes de cambiar el significado de una cadena.
- [ ] **3. Errores asíncronos.** Probar la propagación de fallos sin observador local, evitando avisos duplicados y distinguiendo la cancelación.
- [ ] **4. Estado reactivo.** Probar el seguimiento de lecturas de `State.Value`, dependencias condicionales y desconexión. Verificar `NeedsBindingPoll` y la compatibilidad con `Bind` y campos normales.
- [ ] **5. Medición inicial.** Comparar formulario, lista y panel de tarjetas en XAML y FluentWinUI con el mismo modelo y enunciado. Registrar tokens, intentos y errores solo cuando se hayan medido.
- [ ] **6a. Analizador.** Detectar resultados de fábricas descartados.
- [ ] **6b. Analizador.** Comprobar cambios posteriores a `Apply` o `Child` cuando puedan demostrarse en el mismo bloque.
- [ ] **6c. Analizador.** Validar colores literales según el formato admitido.
- [ ] **6d. Analizador.** Validar plantillas de `Grid`.
- [ ] **6e. Analizador.** Comprobar límites de tamaño contradictorios.
- [ ] **6f. Identidad.** Evaluar diagnósticos para IDs explícitos duplicados entre hermanos cuando puedan demostrarse estáticamente.
- [ ] **7a. Encadenamiento tipado.** Reproducir la pérdida de tipo tras `Cursor` y otros modificadores. Comparar extensiones genéricas, generación de código y el patrón actual antes de migrar por grupos.
- [ ] **7b. Nombres.** Revisar equivalencias y compatibilidad antes de retirar alias. Conservar la cancelación y otras capacidades específicas.
- [ ] **8a. Guía y agentes.** Revisar la referencia a la guía en `AGENTS.md` y priorizar las cinco reglas más útiles en la guía.
- [ ] **8b. Ejemplos.** Migrar `HomePage.cs` y comprobar comportamiento y apariencia.
- [ ] **8c. Distribución.** Evaluar separar el host WinUI de la aplicación e incluir el analizador en la librería. Validar con un proyecto consumidor limpio.

## Registro de sesiones

### 29 de diciembre de 2026 · Tarea 1 · `main` en `04c526d`

**Reproducción.** La primera ejecución de las [pruebas de Roslyn](../../tests/FluentWinUI.AnalyzerTests/Program.cs) contra el analizador original dejó 31 comprobaciones fallidas. Faltaban avisos en `OnChange`, `OnSelect`, `OnKey` y dentro de un `if`. Guardar la tarea en una variable para pasarla a otra función producía un falso positivo. Al precisar la ubicación del diagnóstico, la corrección anterior dejaba el cast a `Action` al renombrar `OnClick` y provocaba `CS1503`.

**Corrección.** `FW0002` recorre la jerarquía de `FluentElement` y comprueba cada parámetro delegado que devuelve `void` en la sobrecarga elegida por C#. Señala el manejador `async void` o la expresión que descarta la tarea, excluyendo lambdas y funciones locales anidadas. Recomienda un manejador síncrono en eventos sin sobrecarga asíncrona. Para `Button` y `OnClick`, el editor puede quitar el cast a `Action` de una lambda asíncrona o devolver la única llamada del bloque si Roslyn confirma la sobrecarga que observa la tarea. Las referencias a métodos y los bloques con ramas requieren revisión manual.

| Comprobación en Windows | Resultado |
| --- | --- |
| `Check-FluentApi.ps1` | Pasaron los 5 bloques de la guía y los 11 diagnósticos existentes. La nueva batería verificó 35 errores `FW0002` con mensaje y ubicación exacta y 23 casos válidos sin avisos. |
| Correcciones aplicadas con Roslyn | Las 4 variantes compilaron sin diagnósticos del analizador. Al montar cada botón, la segunda activación no duplicó la llamada pendiente y la primera terminó con éxito al completar la tarea. |
| `FluentWinUI.Smoke` en Release | Pasaron todas las comprobaciones. |
| Compilación de `FluentWinUI.csproj` en x64 | 0 errores y 0 advertencias. |

Se usaron las dependencias locales y la compilación en serie. NuGet no pudo consultar el índice de vulnerabilidades (`NU1900`), por lo que se desactivó su auditoría solo en los procesos de prueba. Las correcciones se validaron con Roslyn en memoria. Queda sin verificar su presentación en la interfaz de Visual Studio.
