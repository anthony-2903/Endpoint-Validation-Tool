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

La web muestra temporalmente `components/DownloadSection.tsx`, con descarga
estándar, SHA-256 y guía. Se conserva el código del checklist y del formulario
en `components/DownloadConfigurator.tsx`, pero no se muestra. El empaquetado actual sigue
leyendo `Baseline.json`, `README.txt` y `APPTA.exe` de la raíz del repositorio.
Ese ejecutable ya faltaba antes de la reorganización; este trabajo no lo
restaura ni cambia la descarga. La integración de un nuevo ZIP es una etapa
posterior. Un ZIP destinado a usuarios deberá separar los archivos necesarios
para ejecutar la aplicación de los fuentes, pruebas, Evidence y Logs.

## Documentación y diagnóstico

`README.md` es el mapa inicial del repositorio. `docs/` contiene esta descripción
y el diagnóstico de la cuarentena. `Tools/Diagnostics/` contiene la herramienta
que compara los binarios históricos de Git en memoria, sin ejecutarlos ni
restaurarlos al disco.

Las configuraciones de Git y del editor en la raíz se mantienen. La
configuración de Cloudflare desde la raíz sigue publicando `website/out`;
`website/wrangler.jsonc` permite el flujo desde la carpeta web.
