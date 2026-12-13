# TextBox con FluentWinUI

```csharp
using FluentWinUI.Core;

var notes = FluentElement.TextBox("notes", "Notas de expedición")
    .Multiline().Placeholder("Escribe aquí…").Height(140)
    .Background("#1D282E").Border("#48636B").BorderRadius(12)
    .TextColor("#ECF4F4");

notes.Text = draft.Notes;

var save = FluentElement.Button("save").Text("Guardar")
    .OnClickAsync(() => repository.SaveNotesAsync(notes.Text));

FluentElement.Panel("form").Child(notes, save).Apply(window);
```

El primer argumento identifica el campo entre sus hermanos. El segundo sirve como etiqueta visible y nombre accesible. `notes.Text` contiene el valor actual y admite asignaciones antes y después de montar el campo. Accede al campo montado desde su hilo de UI. `notes.Text = ""` lo limpia. `OnTextChanged` es opcional y avisa de los cambios del usuario y del código.

```csharp
var name = FluentElement.TextBox("name", "Nombre")
    .Placeholder("Nombre de la expedición");
```

Los campos empiezan con una sola línea. `.Multiline()` permite saltos, ajuste de línea y scroll interno. `.ReadOnly()` permite consultar y seleccionar el texto. WinUI maneja el editor, sus comandos de teclado, el IME y la automatización. Skia dibuja el contenedor.

## Pruebas de integración

```powershell
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Debug -p:Platform=x64 -p:FluentWinUITestHost=true -- --test-text-box --raster
```

El proceso escribe `FluentWinUI-textbox-<PID>.txt` en el directorio temporal. Usa `--gpu` para iniciar con GPU y `--inspect-text-box` para dejar abierta la ventana de prueba y verificar el recorrido de teclado o el editor con tecnologías de asistencia. La ventana de prueba se excluye de las builds normales.

Para probar sin empaquetar, usa el perfil del proyecto con el mismo ejecutable de pruebas.

```powershell
dotnet run --project FluentWinUI/FluentWinUI.csproj -c Release -p:Platform=x64 -p:FluentWinUITestHost=true -p:WindowsPackageType=None --launch-profile 'FluentWinUI (Unpackaged)' -- --test-text-box --gpu
```

## Bloques siguientes

1. Layout adaptable con margen, espaciadores, visibilidad, opacidad y columnas fijas, automáticas y proporcionales. Validar el cambio de tamaño en Cantera.
2. Tokens semánticos y temas claro, oscuro y del sistema.
3. Variantes de botones y controles pequeños en commits separados. Para `ComboBox`, reutilizar el control nativo con el mismo enfoque de alojamiento que `TextBox`.
