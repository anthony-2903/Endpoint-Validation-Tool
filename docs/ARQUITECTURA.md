# Arquitectura del repositorio

## Escritorio

`Endpoint-Validation-Tool-main/` es el proyecto principal de escritorio.
`build.py` resuelve sus entradas desde esa carpeta, independientemente del
directorio desde el que se invoque. Los fuentes están en `src/`, las pruebas
en `Tests/` y los audios de compilación en `Audio/Camila/`.

| Fuente dentro de `src/` | Responsabilidad actual |
| --- | --- |
| `EndpointReadinessScanner.cs` | Inicio, interfaz Windows Forms, coordinación del escaneo y comprobaciones principales |
| `NativeSecurityChecks.cs` | Consultas nativas de seguridad y Wi-Fi |
| `ControlDetailsView.cs` | Presentación del detalle de cada control |
| `ScanWorkflow.cs` | Evaluación del resultado y revalidación de pendientes |
| `PdfReportWriter.cs` | Generación del reporte PDF |
| `PdfReportOpener.cs` | Apertura del PDF y manejo de copias temporales |
| `ScanVoiceAnnouncer.cs` | Coordinación de los anuncios de voz |
| `RecordedVoicePack.cs` | Composición de los audios integrados |
| `EndpointReadinessScanner.manifest` | Privilegios solicitados por la aplicación |

La reorganización física no divide todavía la clase principal ni cambia sus
comprobaciones. El ejecutable existente permanece junto a `Baseline.json`:
la aplicación busca su configuración y escribe `Evidence/` y `Logs/` en ese
directorio. Esas carpetas contienen datos de ejecución, no código fuente,
y permanecen excluidas de Git.

`Tools/generate_voice_assets.py` dentro del proyecto de escritorio es una
herramienta de desarrollo; no forma parte de la ejecución del escáner.

## Web

`website/` contiene la aplicación Next.js y Tailwind. `app/` define las páginas,
`components/` contiene el configurador de descarga, `lib/` maneja la
personalización del paquete, `tests/` contiene sus pruebas y `scripts/`
contiene el empaquetado actual. Los logos fuente permanecen en `Assets/`
de la raíz porque el script web los lee desde allí.

La web muestra `components/DownloadSection.tsx`, con descarga del código fuente,
SHA-256 y guía del proyecto. Se conserva el código del checklist y del formulario
en `components/DownloadConfigurator.tsx`, pero no se muestra.

`scripts/package-release.mjs` toma el proyecto de `Endpoint-Validation-Tool-main/`.
`scripts/source-package.mjs` selecciona archivos fuente y recursos mediante una
lista de directorios y extensiones admitidos. El ZIP conserva esa carpeta como
raíz e incluye fuentes C#, pruebas, herramientas Python, configuración y audios.
Excluye ejecutables, Evidence, Logs, dependencias instaladas y archivos privados
fuera de la selección. Los enlaces simbólicos dentro de la selección se rechazan.

La web no empaqueta el ejecutable de la raíz ni el de la carpeta de escritorio.
El nombre del ZIP contiene versión, `codigo-fuente` y una parte del hash de
contenido para distinguirlo de la descarga anterior. Los ZIP obsoletos generados
por el empaquetador se retiran de `public/downloads` durante la preparación.

## Documentación y diagnóstico

`README.md` es el mapa inicial del repositorio. `docs/` contiene esta descripción
y el diagnóstico de la cuarentena. `Tools/Diagnostics/` contiene la herramienta
que compara los binarios históricos de Git en memoria, sin ejecutarlos ni
restaurarlos al disco.

Las configuraciones de Git y del editor en la raíz se mantienen. La
configuración de Cloudflare desde la raíz sigue publicando `website/out`;
`website/wrangler.jsonc` permite el flujo desde la carpeta web.
