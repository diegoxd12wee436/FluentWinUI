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
