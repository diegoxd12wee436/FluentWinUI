# Windows: texto y geometría nítidos al 125 % y más

La conciencia de DPI pertenece al **ejecutable de la aplicación**, no a una biblioteca NuGet. Si Windows trata el proceso como si el monitor tuviera 96 DPI, puede agrandar toda su imagen después del dibujo. Subir el tamaño de la fuente, cambiar el antialiasing de Skia o aumentar el número de polígonos no soluciona ese escalado.

- En una aplicación WinUI normal conserva el manifiesto generado y su declaración `PerMonitorV2`. En un ejecutable mínimo incluye un `app.manifest` local y decláralo en el proyecto: `<ApplicationManifest>app.manifest</ApplicationManifest>`. Toma como ejemplo `samples/Orbita/app.manifest` o `samples/PresetGallery/Windows/app.manifest`; no hace falta copiar el motor para reutilizar ese archivo.
- En MSIX hay dos archivos distintos: `Package.appxmanifest` describe el paquete; la conciencia de DPI del proceso la declara el manifiesto **Win32** de la aplicación. No reemplaces el manifiesto del paquete.
- Compila y arranca **un proceso nuevo**; las ventanas ya abiertas conservan su modo DPI. No cambies la escala de Windows, ni llames a una API global de DPI desde un control ya creado. Diseña en DIP, no multipliques tamaños ni texto manualmente por 1.25.

## Cómo comprobarlo

En un monitor al 125 %, un área de 880×524 DIP ocupa 1100×655 píxeles. El HWND nuevo debe reportar conciencia por monitor, 120 DPI y `XamlRoot.RasterizationScale = 1.25`. El monitor puede devolver otro valor si su escala es distinta. En CPU y GPU hay que comparar también los píxeles del destino con el tamaño físico del área cliente. Una captura reescalada por la plataforma de mensajería no es una prueba: abre el PNG original a 100 %.

El cambio sólo corrige el contenedor Windows de estos ejemplos. Las imágenes de autor de baja resolución o el desenfoque intencional de un efecto requieren un diagnóstico diferente.
