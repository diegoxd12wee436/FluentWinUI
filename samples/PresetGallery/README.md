# Atlas: Motion Lab

Galeria interactiva para Windows hecha con la Fluent API publica. Incluye las dos
paginas editoriales de Atlas, diez transiciones de pagina y un catalogo de veinte
patrones de menu.

## Abrir en Visual Studio

1. Abre `samples/PresetGallery/Atlas.slnx` en Visual Studio 18 compatible con
   .NET 10 y WinUI 3, con las herramientas de desarrollo de aplicaciones Windows
   y las dependencias NuGet restauradas.
2. Selecciona `Debug | x64` o `Release | x64`.
3. Establece `PresetGallery` como proyecto de inicio (es la aplicacion, los
   demas proyectos son dependencias). Elige el perfil **Atlas (unpackaged)**.
4. Pulsa F5. No necesita generar ni registrar un MSIX para esta demo.

Desde un terminal con .NET 10 tambien se puede compilar y ejecutar:

```powershell
dotnet run --project samples/PresetGallery/Windows/PresetGallery.csproj -c Debug
```

Las rutas son relativas a la raiz del repositorio. La solucion incluye todos los
proyectos referenciados necesarios para compilar desde un checkout limpio.

## Probar

- Elige la transicion con el desplegable y alterna entre bosque y costa.
- Abre "Ver los 20 menus" y navega por el catalogo con Anterior/Siguiente.
- La fuente de la interfaz es `AtlasGallery.cs`, sin dibujar los componentes con
  Skia directamente desde la aplicacion.
- La galeria de animaciones de texto independiente esta en
  `../TextPresetGallery`; genera muestras fuera de pantalla, no una ventana WinUI.

La solucion Atlas solo configura la demo x64 sin empaquetar. No sustituye al
proyecto WinUI principal ni certifica por si sola el flujo MSIX, otros
procesadores o el rendimiento de todo el motor.
