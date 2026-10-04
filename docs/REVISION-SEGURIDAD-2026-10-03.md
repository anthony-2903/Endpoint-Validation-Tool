# Revisión técnica de seguridad de APPTA — 3 de octubre de 2026

## Dictamen

El código revisado corresponde a una aplicación de auditoría de endpoints Windows.
No encontré en los fuentes revisados comportamiento de robo de credenciales,
persistencia, desactivación de protecciones o envío de los reportes a un servidor.
El escaneo local de CrowdStrike informó cero archivos sospechosos.
Estos resultados respaldan su finalidad legítima, pero no son una certificación
ni una garantía de ausencia de vulnerabilidades o de aceptación por todos los antivirus.

La aplicación no es completamente de solo lectura: genera reportes, escribe
registros, crea copias temporales y elimina evidencias anteriores. Windows Update
realiza una búsqueda en línea mediante el agente de Windows.

## Artefacto examinado

- Archivo: `Endpoint-Validation-Tool-main/EndpointReadinessScanner.exe`.
- Tamaño: 5.574.144 bytes.
- SHA-256: `89fa9392c1c3c23013b89fca72b21e7d4f08a31fa571095794c805b52aa0dc97`.
- Firma Authenticode: `NotSigned`.
- Manifiesto: solicita administrador mediante UAC (`requireAdministrator`).
- Se comprobó que el ejecutable dentro del ZIP generado por la web tiene exactamente los mismos bytes que el archivo examinado.

## Comprobaciones realizadas

### Escaneo antivirus local

CrowdStrike Falcon, mediante su herramienta instalada `CsScanCli.exe`, ejecutó
un escaneo del archivo con cuarentena desactivada únicamente para ese escaneo.
No se modificó la configuración de protección del equipo.

- ID: `e7eaf00e-d859-1f45-b4e2-80dae52afdab`.
- Estado: Completado.
- Archivos escaneados: 1.
- Archivos revisados: 1.
- Archivos no compatibles: 1.
- Archivos totales: 2.
- Archivos sospechosos: 0.

La herramienta contó un elemento no compatible y no identificó su ruta en
esta salida. Por tanto, el resultado no debe describirse como un análisis
completo de todos los elementos ni como una certificación.

También se intentó un escaneo personalizado con Microsoft Defender, sin
remediación. No fue posible: WinDefend estaba detenido y MpCmdRun devolvió
`0x80004005`; su registro indicó `Product/Feature disabled`. Esto es un escaneo
no disponible, no un resultado limpio ni una detección del ejecutable.
Una consulta de texto de auditoría en PowerShell fue bloqueada por la protección
antivirus del equipo. Esa salida se refiere al script de la consulta y no demuestra
una detección del archivo APPTA. No se deshabilitaron protecciones para continuar.

### Correspondencia entre código y ejecutable

Se recompiló con `python build.py --output ...` en una carpeta temporal, sin
reemplazar ni ejecutar la aplicación distribuida. El resultado tiene el mismo
tamaño y 47 bytes distintos respecto del original. Se identificaron únicamente:

1. Fecha del encabezado PE, offset 136 (campo de 4 bytes).
2. GUID de un tipo interno generado por el compilador en el heap de cadenas,
   offset 5.528.089 (campo de 36 caracteres).
3. Identificador del módulo en el heap `#GUID`, offset 5.564.204 (16 bytes).

Al normalizar exclusivamente esos tres campos en memoria, ambos archivos
coinciden byte por byte. Esto respalda que el código, los recursos y las demás
secciones del ejecutable distribuido corresponden a esta compilación de los fuentes.
No se alteró el original para efectuar la comparación.

SHA-256 normalizado: `eb5956a74ff6532d7dac4e8c4f0d78c4a03019549098f332ffc848c539d682a9`.

### Pruebas

`python build.py --test --native-smoke` terminó correctamente:

- 97 pruebas de regresión aprobadas, incluyendo generación de evidencia en carpetas temporales y lógica de los controles.
- Consulta nativa de salud del antivirus: OK.
- Consulta nativa del firewall: OK.
- Consulta WLAN: una interfaz detectada.

El OK de salud del antivirus describe el estado de protección del equipo;
no es un análisis antivirus de APPTA. Las pruebas de regresión tampoco sustituyen
un análisis de malware. No se inició el escaneo completo desde la aplicación ni
se borró la evidencia real del proyecto durante esta revisión.

## Comportamiento observado en el código

| Función | Comportamiento |
| --- | --- |
| Administradores y datos del equipo | Consultas WMI de cuentas, grupo local, fabricante, modelo, serie y sistema. |
| BitLocker | Consulta WMI de protección; como respaldo, ejecuta `manage-bde.exe -status`. No solicita claves de recuperación. |
| Antivirus y firewall | Lee el estado mediante Windows Security Center y la API de firewall; no cambia esos estados. |
| Agentes y software | Consulta estado de servicios y claves de desinstalación del registro; puede leer metadatos de ejecutables instalados para obtener versiones. |
| Wi-Fi | Consulta interfaz, conexión y SSID con la API WLAN; no obtiene la contraseña ni cambia la conexión. |
| Windows Update | Usa el agente de Windows con `Online=true` y `ServerSelection=2`; solicita buscar actualizaciones pendientes. No hay órdenes explícitas de descarga o instalación en esta función. |
| Evidencia | Escribe PDF, JSON, TXT y registros junto a la aplicación. |
| Limpieza | Al iniciar un escaneo completo elimina recursivamente el contenido anterior de `Evidence`. |
| Abrir PDF | Crea una copia temporal y abre Edge o el lector predeterminado. |
| Voz | Reproduce WAV incrustados o usa System.Speech localmente. El generador de audio de desarrollo no forma parte del flujo de ejecución distribuido. |

Microsoft documenta que `Online` habilita búsquedas en línea y que la selección
2 corresponde a Windows Update. Eso requiere conectividad y puede actualizar
el estado o caché del propio agente; no debe anunciarse toda la aplicación como
completamente offline o sin ninguna escritura.
[Online](https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdatesearcher-put_online),
[ServerSelection](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/aa387280(v=vs.85)).

## Mejoras recomendadas

1. **Proteger la limpieza de evidencias.** En `EndpointReadinessScanner.cs:620`
   se borra antes de validar Baseline.json. En las líneas 1387–1403 se recorren
   y eliminan todos los contenidos, sin limitarse a archivos creados por APPTA
   ni comprobar puntos de reanálisis. Si alguien coloca archivos propios allí,
   se borrarán; una unión de directorio o enlace puede dirigir el recorrido a
   otra ubicación. Es un riesgo deducido del código, sin reproducir esa condición
   destructiva durante esta revisión. Validar primero la configuración, conservar
   historial o limitar la limpieza a archivos propios, y rechazar enlaces en la
   raíz y descendientes antes de recorrerlos.
2. **Respetar Windows Update corporativo.** Las líneas 1310–1311 fuerzan una
   búsqueda en línea en Windows Update público. Usar el servidor definido por
   la organización o permitir elegir el modo; añadir un tiempo máximo de espera.
   La selección pública puede fallar por políticas o producir una revisión distinta
   de la del servidor corporativo, sin que eso sea malware.
3. **Proteger los reportes.** Contienen nombres de usuarios, cuentas administrativas,
   serie, dominio, SSID y datos de software y seguridad. Se guardan sin cifrado
   explícito ni permisos de acceso específicos del programa. Elegir una ubicación
   controlada y una política de conservación y compartición.
4. **Firmar las versiones distribuidas.** Actualmente el editor no se identifica
   mediante firma Authenticode. La firma respalda identidad e integridad, pero
   no sustituye el análisis de seguridad.
5. **Usar rutas de sistema explícitas y límites de espera.** El respaldo de BitLocker
   llama a `manage-bde.exe` por nombre y espera sin límite. Resolver la ruta del
   ejecutable de Windows y controlar bloqueos reforzaría su ejecución con administrador.

## Alcance y límites

Se revisaron los fuentes C#, el manifiesto, la compilación, las pruebas y el
artefacto distribuido. No se realizó una ejecución integral instrumentada en una
máquina virtual ni una captura de tráfico de todos los controles. No se verificó
su aceptación en otros productos antivirus ni en otros equipos. No se modificó
la aplicación ni se publicó una nueva versión como parte de esta revisión.

La conclusión corresponde exclusivamente al archivo y hash indicados. Una nueva
compilación debe revisarse de nuevo cuando cambie su código o comportamiento.
