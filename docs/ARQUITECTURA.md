# Arquitectura del repositorio — 1.6.7

## Escritorio

`Endpoint-Validation-Tool-main/` es el proyecto principal. `build.py` resuelve sus
entradas desde esa carpeta, independientemente del directorio de invocación. Compila
con el compilador de .NET Framework de Windows, integra el baseline y los 49 audios.

| Fuente dentro de src | Responsabilidad |
| --- | --- |
| EndpointReadinessScanner.cs | Interfaz Windows Forms, coordinación y consultas principales |
| SecurityPolicy.cs | Identidad del baseline, validación de reglas y decisiones de seguridad |
| EvidenceStore.cs | Directorios privados, historial de evidencia y manifiesto de hashes |
| DesktopLauncher.cs | Apertura de evidencia mediante el escritorio sin elevación |
| StartupAccess.cs | Verificación del token administrativo antes de abrir la interfaz |
| NativeSecurityChecks.cs | Consultas nativas de antivirus, firewall y Wi-Fi |
| ControlDetailsView.cs | Presentación del detalle de cada control |
| ScanWorkflow.cs | Evaluación con límite de espera y revalidación completa antes del APTO |
| PdfReportWriter.cs | Generación del reporte PDF |
| PdfReportOpener.cs | Delegación de apertura de PDF al escritorio |
| AssemblyInfo.cs | Metadatos y versión del ejecutable |
| ScanVoiceAnnouncer.cs | Coordinación de los anuncios de voz |
| RecordedVoicePack.cs | Composición de los audios integrados |
| EndpointReadinessScanner.manifest | Solicitud de elevación UAC |

El manifiesto exige `requireAdministrator`. `Program.Main` verifica el token mediante
`WindowsPrincipal.IsInRole(Administrator)` antes de construir `ScannerForm`.
Una cuenta administradora sin elevación o un error de verificación bloquea el inicio.
No se compara el nombre de usuario: admite cuentas locales o de dominio con permisos.

La interfaz todavía se ejecuta con elevación: separar una interfaz sin privilegios
y un helper limitado es una mejora de arquitectura pendiente. La apertura de PDF
no busca ejecutables en carpetas de usuario ni hereda la elevación del escáner.
Si no consigue delegar al escritorio, informa la ruta para apertura manual.

Si no hay `Baseline.json` externo, el escaneo y la revalidación utilizan el recurso
integrado de la compilación. Si se proporciona un JSON externo, debe coincidir byte
a byte, por SHA-256, con ese recurso. Un archivo externo ilegible o alterado bloquea
la operación. Para cambiar requisitos se genera una nueva compilación.
El pin integrado no certifica aprobación de TI: se necesita firma y distribución protegida.

En 1.6.15, `LocalAdministrators.RequireLocalAccountsOnly=true` restringe los miembros
directos de Administradores a usuarios del SAM local. `RequiredLocalUsers` exige que
`4dm0ns1t3` exista como cuenta local y pertenezca al grupo. Estas reglas se aplican
aunque `AllowedMembers` esté vacío y `RequireCorporateStandard=false`.
`LocalAdminInspection` localiza el grupo por SID S-1-5-32-544 y enumera sus miembros
mediante NetLocalGroupGetMembers, incluyendo grupos y SID sin resolver. Los SID se
comparan con Win32_UserAccount filtrado por LocalAccount=True. No se usa el prefijo
del nombre como prueba de origen y no se modifica la pertenencia a ningún grupo.
La regla `Baseline.json -text` en `.gitattributes` conserva sus bytes exactos al subirlos
y descargarlos con Git; evita que la conversión CRLF/LF rompa el pin o el empaquetado web.

`CorporateWifi.AllowUnencryptedSsids` enumera excepciones de cifrado para SSID ya
aceptados y comparados por bytes exactos. La versión 1.6.14 incluye solo `MCP-INT-TEMP`;
`RequireSecurity=true` se conserva para `MCP_INT_CORP`. La excepción no omite conexión,
permisos de consulta, 802.1X ni perfil cuando esas reglas se exigen. Se muestra en el
requisito del control y en el PDF, sin alterar el cifrado detectado de la conexión.

La aprobación de TI es opcional. `RequireCorporateStandard=false` permite completar
inventarios sin listas/límites corporativos; las restricciones configuradas sí se aplican.
`WindowsUpdate.RequireFreshCatalog` controla si se exige una consulta de catálogo vigente.
OK/APTO reflejan estas reglas y el detalle registra los límites no evaluados por configuración.

Cada escaneo o revalidación usa una carpeta nueva en
`%LOCALAPPDATA%\ApptaScanner\Evidence\AAAA\MM\SERIAL_FECHA_ID`.
Logs vive bajo la misma raíz de datos. Se restringen permisos al ejecutor y SYSTEM,
y se rechazan rutas con reparse points. No se borra el historial. Los hashes de
Integrity.json permiten comparar cambios frente a una copia confiable; el manifiesto
no está firmado y el propietario conserva capacidad de modificar los archivos.

`Tools/generate_voice_assets.py` es de desarrollo. `Tools/sign_release.ps1` firma
el EXE con un certificado seleccionado en CurrentUser\My; no instala confianza.

## Web

`website/` contiene Next.js y Tailwind, exportados estáticamente a `website/out`.
La descarga visible usa `components/DownloadSection.tsx`. El empaquetador toma solo
ApptaScanner.exe del proyecto de escritorio.
Comprueba que el binario contenga los bytes del baseline antes de publicar el EXE.
Esto evita errores de empaquetado; no verifica confianza del editor ni ausencia de malware.

El EXE y su SHA-256 tienen nombre de versión y contenido. Los archivos generados y
los paquetes anteriores generados se gestionan en public/downloads; no incluyen evidencia,
logs ni claves privadas. Firma primero y empaqueta después para conservar los bytes firmados.

DownloadConfigurator.tsx, lib/software-package.ts y scripts/source-package.mjs se
conservan para desarrollo y pruebas. El configurador no está publicado en la página y
un baseline personalizado sería rechazado por el ejecutable 1.6.7 sin recompilación.

Los logos fuente están en Assets. wrangler.jsonc publica website/out desde la raíz;
website/wrangler.jsonc ofrece el flujo alternativo desde website.

## Documentación y diagnóstico

README.md es el mapa del repositorio. docs contiene la arquitectura, correcciones,
firma y revisiones históricas, que mantienen sus fechas y artefactos originales.
Tools/Diagnostics compara binarios históricos como bytes sin ejecutarlos.
Los Baseline.json y README.txt heredados de la raíz son referencias, no entradas de la descarga.

## Icono integrado de APPTA

Resources/APPTA.ico se genera desde el logo PNG existente con Tools/generate_app_icon.py.
La compilación lo agrega como icono Win32 del EXE y recurso administrado para Windows Forms.
La ventana usa una copia del icono del recurso y la libera al ser eliminada. La descarga conserva
sus tres archivos; no se requiere un ICO externo para ejecutar. El selector de fuentes incluye
Resources/*.ico y Resources/*.png para conservar la reproducibilidad de la compilación.

La cabecera integra los logos de APPTA, Chinalco e Indra desde Resources. Las imágenes
se copian a bitmaps independientes del flujo del recurso y se liberan con sus controles.
APPTA aparece a la izquierda del título; Chinalco e Indra conservan su posición a la derecha.
La distribución mantiene las proporciones al redimensionar. HeaderPanel pinta el degradado
en OnPaintBackground, solicita repintado al redimensionar e invalida los controles hijos
tras recolocar los logos para eliminar restos de sus posiciones anteriores.
`build.py --ui-preview CARPETA` renderiza la interfaz con datos ficticios en tamaños mínimo,
normal, Full HD y 4K, incluyendo la vuelta a tamaño normal,
sin ejecutar las consultas del equipo.
