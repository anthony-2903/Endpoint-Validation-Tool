ENDPOINT READINESS SCANNER v1.6.5

ESTADO: VERSIÓN PARA PILOTO, PENDIENTE DE CONFIGURACIÓN Y FIRMA POR TI
La plantilla conserva vacíos los valores corporativos que todavía no han sido aprobados.
Windows sin Edition/MinimumBuild y agentes requeridos sin MinimumVersion no pueden aprobarse.
La firma digital, el laboratorio con las políticas reales y la homologación siguen pendientes.

EJECUCIÓN
Extraiga EndpointReadinessScanner.exe, Baseline.json y README.txt juntos.
Windows 10/11 con .NET Framework 4.x; se solicita elevación UAC para las consultas.
No se desactiva el antivirus, no se instalan certificados ni se cambian políticas de seguridad.
No existe garantía de cero alertas del EDR. Coordine el piloto con Seguridad.

CONFIGURACIÓN APROBADA
El ejecutable incluye una copia del baseline de su compilación y verifica su SHA-256 antes
 del primer escaneo y la revalidación. Una modificación externa impide escanear.
TI debe completar y aprobar el baseline antes de generar una nueva versión y firmarla.
Este control no sustituye la firma del EXE ni una ruta de distribución protegida.
SecurityAgents aplica instalación, servicio Running y versión mínima cuando son requeridos.
DisplayNamePatterns son prefijos literales aprobados del inventario de registro; no expresiones
regulares ni comandos. No se afirma cobertura de todas las aplicaciones MSIX o portables.
BitLocker consulta protección y porcentaje de cifrado mediante WMI, sin manage-bde ni claves.
Las propiedades Required y RequireProtection de BitLocker se aplican.
Windows se valida por Edition, MinimumBuild, MinimumUBR y los ApprovedKB configurados.
El UBR mínimo corresponde al mismo build; QuickFixEngineering tiene cobertura limitada.
Sin estándar de TI se muestra el inventario real como ADVERTENCIA: aprobación pendiente.
NO EVALUADO indica que no se pudo completar la consulta, no una falta de estándar.

WINDOWS UPDATE Y WI-FI
WindowsUpdate.UpdateSource admite Default, Managed o WindowsUpdate. Default respeta la fuente
 del agente. Online=false evita solicitar búsqueda en línea, pero una caché sin pendientes
no acredita actualidad: consulta completada con ADVERTENCIA, vigencia pendiente.
Se muestran pendientes y reinicio detectados. Una consulta fallida queda NO EVALUADO.
TI debe aprobar Online=true y la fuente cuando proceda.
CorporateWifi puede exigir seguridad, 802.1X y un ProfileName concreto. La plantilla no presupone
los parámetros de autenticación no entregados por TI. SSID y flags no demuestran por sí solos
la identidad del servidor, VLAN, certificados EAP ni acceso a los recursos corporativos.
ScanTimeoutSeconds limita la espera de cada control; una consulta excedida queda NO EVALUADO.
No se permite otro escaneo mientras una consulta vencida siga terminando en segundo plano.

REVALIDACIÓN Y EVIDENCIA
Revalidar pendientes conserva la revisión parcial, pero si todos quedan OK vuelve a consultar
los siete controles antes de emitir APTO. Cada validación guarda una carpeta nueva; no elimina
los reportes anteriores. Los archivos están en:
%LOCALAPPDATA%\EndpointReadinessScanner\Evidence\AAAA\MM\SERIAL_FECHA_ID\
Logs está en %LOCALAPPDATA%\EndpointReadinessScanner\Logs\.
Se restringe el acceso al usuario ejecutor y SYSTEM y se rechazan enlaces de directorio.
Con UAC de otra cuenta, la evidencia pertenece a esa cuenta administrativa; TI debe definir
la transferencia autorizada al destinatario. El programa no comparte reportes automáticamente.
Integrity.json registra hashes del PDF, JSON, resumen, auditoría, ejecutable y baseline.
Es un manifiesto sin firma: no garantiza inmutabilidad frente al propietario o administrador.
Abrir PDF y Ver evidencia delegan en el escritorio sin elevación; no ejecutan Edge/Explorer
como hijos elevados ni buscan ejecutables en rutas de usuario. Si no pueden delegar, muestran
la ubicación para apertura manual. La integración con el escritorio debe validarse en laboratorio.

COMPILACIÓN, PRUEBAS Y FIRMA
python build.py --test ejecuta pruebas aisladas con datos ficticios.
python build.py compila la versión; no ejecuta el escáner.
Tools\sign_release.ps1 firma con un certificado que tú seleccionas. No crea confianza.
En el repositorio, docs\FIRMA-DIGITAL-GRATUITA.md explica la opción gratuita de pruebas y la corporativa.
Orden de publicación: aprobar baseline -> compilar -> pruebas -> firmar -> empaquetar ZIP.
No recompiles después de firmar. Conserva fuentes, Tests y los 49 WAV para reproducibilidad.

ICONO DE APPTA
La ventana, barra de tareas y ejecutable utilizan el logo de APPTA integrado en la aplicación.
No necesitan un archivo de icono externo. Si un acceso anclado apunta a una versión anterior,
abre el EXE nuevo y vuelve a anclarlo cuando sea necesario.

LOGOS EN LA CABECERA
La cabecera muestra APPTA a la izquierda del título y Chinalco e Indra a la derecha,
conservando las proporciones de los logos.
Las imágenes están integradas en el ejecutable; no necesitan archivos PNG externos.
El fondo de la cabecera se redibuja al ampliar la ventana o mover los logos.
