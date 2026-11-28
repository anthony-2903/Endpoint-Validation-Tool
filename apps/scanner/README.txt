Appta Scanner v1.6.17-candidate.7

VERSION CANDIDATA DE PRUEBAS
Esta candidata incluye control de sonido y volumen en tiempo real, evidencias
completas, deteccion del binario de software y tiempos de espera acotados.
Todavia no cuenta con firma corporativa ni constituye una certificacion de seguridad.
La aplicacion es 1.6.17; la politica integrada (Baseline) conserva la version 1.6.16.

REFUERZOS DE SEGURIDAD
La conexión de autenticación utiliza TLS según la política de Windows, sin omitir
la validación de certificados ni reintentar con protocolos más débiles. Las respuestas
se limitan a 1 MiB; una respuesta excesiva impide autenticar y descarta la sesión.
Scanner.log y StartupErrors.log rotan al alcanzar 1 MiB, con tres copias anteriores
por archivo. Los diagnósticos nuevos evitan rutas personales y mensajes completos
de excepción. Un log bloqueado no interrumpe el escaneo ni la generación del PDF.
La rotación solo afecta a esos dos logs; conserva el historial de evidencia.
Las reglas de los siete controles son las mismas que en 1.6.15.
MFA todavía no se exige: debe incorporarse su flujo en web, escritorio y servidor.

ADMINISTRADORES LOCALES
Solo se admiten cuentas locales de usuario en el grupo Administradores.
La cuenta local 4dm0ns1t3 debe existir y pertenecer directamente a ese grupo.
Una cuenta o grupo de dominio hace fallar el control, aunque tenga el mismo nombre
que una cuenta local. La comprobación utiliza los SID que informa Windows.
Si no se puede completar la consulta o identificar un miembro, no se aprueba el control.
Se admiten otras cuentas locales salvo que se configure además una lista permitida.
APPTA solo consulta: no crea usuarios ni cambia pertenencias o privilegios.

REGLA DE LA RED TEMPORAL
MCP-INT-TEMP se acepta con conexión activa aunque no tenga cifrado.
MCP_INT_CORP conserva el cifrado obligatorio. La excepción es solo para el nombre
exacto MCP-INT-TEMP; otras redes o perfiles guardados sin conexión no se aprueban.
El detalle y el PDF muestran la excepción y el cifrado realmente informado por Windows.

DESCARGA EN UN SOLO EXE
El escaneo y la revalidación usan la configuración integrada cuando no hay un
Baseline.json junto al ejecutable. Puede abrir el EXE descargado sin archivos adicionales.
Si hay un Baseline.json externo, debe coincidir exactamente con esta versión.
Una configuración externa modificada, de otra versión o ilegible impide continuar.

REVISIÓN WI-FI
La consulta respeta las reglas configuradas: si Windows ya permite verificar el SSID
y el cifrado y no se exige 802.1X, no solicita información adicional de autenticación.
Se reconocen WPA3 Enterprise y RsnUseGroup. Las redes MCP_INT_CORP y MCP-INT-TEMP
siguen aceptadas; CORP exige cifrado y TEMP tiene una excepción explícita. Una consulta denegada permanece NO EVALUADO
cuando impide verificar un requisito; Revisar permisos de ubicación abre Configuración.
La aplicación no modifica permisos, políticas, conexiones ni contraseñas Wi-Fi.

NOVEDADES DE CONSULTA
Wi-Fi utiliza primero GetConnectedSsid y la seguridad de la misma interfaz mediante
NetworkInformation, evitando consultar BSSID. Si Windows deniega ambas consultas,
no se aprueba la red: aparece NO EVALUADO y el botón Revisar permisos de ubicación.
Ese botón solo abre Configuración; no modifica permisos ni políticas del equipo.
Windows Update muestra todas las pendientes: título, KB disponible y descarga conocida.
La consulta sigue usando el catálogo/fuente configurados, sin instalar ni descargar.
Intel EMA puede detectarse por su servicio y el ejecutable EmaAgent.exe registrado.
Se lee la versión del archivo instalado; no se asume que New Service del instalador
sea la versión del agente que está ejecutándose. No se ejecuta el instalador.

DETECCIÓN DE SEGURIDAD Y RED
Cortex XDR consulta cyserver y la variante histórica CyveraService. Endpoint Central
reconoce también ManageEngine UEMS - Agent. Intel EMA consulta el servicio del agente
y su registro de producto documentado, aunque no exista una entrada de desinstalación.
El detalle muestra el origen del inventario y el servicio realmente encontrado.
Un inventario inaccesible se marca NO EVALUADO, sin afirmar que el agente esté ausente.
Un servicio requerido detenido sigue impidiendo aprobar el control.
Wi-Fi acepta MCP_INT_CORP con cifrado o MCP-INT-TEMP con o sin cifrado, siempre con conexión activa.
Los requisitos de perfil y 802.1X se mantienen según la configuración del baseline.

IDENTIFICACIÓN DEL OPERADOR
Las cuentas nuevas incluyen nombre y apellido registrados por el administrador.
La versión 1.6.9 utiliza esos datos administrados en el PDF y los guarda por separado
como FirstName y LastName en Resultado.json. Conserva correo e ID como identificación
de la cuenta. Las cuentas anteriores sin estos campos pueden seguir iniciando sesión.
Después de la elevación de Windows, inicie sesión con el correo y contraseña de su
cuenta APPTA (las mismas de la web). Se requiere Internet para verificar el acceso.
Solo cuentas activas con rol admin o technician pueden abrir y usar el escáner.
El acceso se verifica antes del escaneo, la revalidación y la generación de evidencia.
Cerrar sesión cierra el programa; las contraseñas y tokens no se guardan en archivos.
El PDF, Resultado.json, Resumen.txt y Auditoria.log incluyen el correo e ID del operador
y el ID de la revisión. El PDF también muestra el nombre del perfil si está registrado,
el rol al iniciar y la cuenta de Windows, que puede ser diferente de la cuenta APPTA.
El nombre de perfil no constituye una verificación de identidad legal; correo y UUID
identifican la cuenta autenticada. Si no hay nombre, indica Nombre no registrado.
Una cuenta desactivada o un acceso que no puede verificarse impide continuar.
No se cargan los resultados del equipo ni el PDF a Supabase; se conservan localmente.

ESTADO: VALIDACIÓN SEGÚN LAS REGLAS CONFIGURADAS
La aprobación de TI es opcional y no es un requisito para obtener OK o APTO.
RequireCorporateStandard=false permite inventariar Windows sin límites corporativos y
comprobar agentes sin exigir una versión mínima. La regla local de Administradores
y la presencia de 4dm0ns1t3 siguen siendo obligatorias en esta versión.
OK y APTO describen el cumplimiento de las reglas configuradas, no una homologación de TI.

EJECUCIÓN
Ejecute ApptaScanner.exe desde una ubicación aprobada. El baseline de la versión está integrado en el ejecutable.
Windows 10/11 con .NET Framework 4.x; el ejecutable exige permisos de administrador.
Puede utilizarse cualquier cuenta administradora, local o de dominio, con el proceso elevado.
Windows solicita autorización UAC o credenciales administrativas cuando corresponda.
Al iniciar se comprueba el token de seguridad del proceso: sin permisos de administrador
o si no pueden verificarse, se muestra Acceso denegado y no se abre el escáner.
La pertenencia al grupo Administradores sin elevación no permite iniciar.
No se exige una cuenta con un nombre específico.
No se desactiva el antivirus, no se instalan certificados ni se cambian políticas de seguridad.
No existe garantía de cero alertas del EDR. Coordine el piloto con Seguridad.

CONFIGURACIÓN DE LA VERSIÓN
El ejecutable incluye una copia del baseline de su compilación y verifica su SHA-256 antes
 del primer escaneo y la revalidación. Una modificación externa impide escanear.
Para cambiar el baseline se genera una nueva compilación. La aprobación de TI es opcional.
Este control no sustituye la firma del EXE ni una ruta de distribución protegida.
SecurityAgents aplica instalación y servicio Running a los agentes requeridos.
MinimumVersion solo se compara cuando está configurado. Con RequireCorporateStandard=true
se exige una lista de administradores, Edition/MinimumBuild y mínimos de agentes requeridos.
DisplayNamePatterns son prefijos literales aprobados del inventario de registro; no expresiones
regulares ni comandos. No se afirma cobertura de todas las aplicaciones MSIX o portables.
BitLocker consulta protección y porcentaje de cifrado mediante WMI, sin manage-bde ni claves.
Las propiedades Required y RequireProtection de BitLocker se aplican.
Windows debe ser 10/11; Edition, MinimumBuild y ApprovedKB se comparan si están configurados.
El UBR mínimo corresponde al mismo build; QuickFixEngineering tiene cobertura limitada.
Con RequireCorporateStandard=false, inventarios completos sin reglas de comparación
pueden dar OK; su detalle indica que no se definieron restricciones corporativas.
NO EVALUADO indica una consulta o comprobación exigida que no pudo completarse.

WINDOWS UPDATE Y WI-FI
WindowsUpdate.UpdateSource admite Default, Managed o WindowsUpdate. Default respeta la fuente
 del agente. Online=false evita solicitar búsqueda en línea. RequireFreshCatalog=false
permite OK si la consulta local se completó y cumple los requisitos de pendientes y reinicio.
El detalle aclara que no se comprobó la vigencia del catálogo. RequireFreshCatalog=true
exige verificarla en línea; una consulta local deja ADVERTENCIA. Se conservan los avisos
por actualizaciones o reinicios pendientes y los errores de consulta quedan NO EVALUADO.
Se muestran pendientes y reinicio detectados. Una consulta fallida queda NO EVALUADO.
Online y la fuente se eligen al configurar una nueva versión.
CorporateWifi puede exigir seguridad, 802.1X y un ProfileName concreto. La plantilla no presupone
los parámetros de autenticación no entregados por TI. SSID y flags no demuestran por sí solos
la identidad del servidor, VLAN, certificados EAP ni acceso a los recursos corporativos.
ScanTimeoutSeconds limita la espera de cada control; una consulta excedida queda NO EVALUADO.
No se permite otro escaneo mientras una consulta vencida siga terminando en segundo plano.

REVALIDACIÓN Y EVIDENCIA
Revalidar pendientes conserva la revisión parcial, pero si todos quedan OK vuelve a consultar
los siete controles antes de emitir APTO. Cada validación guarda una carpeta nueva; no elimina
los reportes anteriores. Los archivos están en:
%LOCALAPPDATA%\ApptaScanner\Evidence\AAAA\MM\SERIAL_FECHA_ID\
Logs está en %LOCALAPPDATA%\ApptaScanner\Logs\.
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
Orden de publicación: definir baseline -> compilar -> pruebas -> firmar si procede -> EXE o instalador.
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

SOFTWARE BASE (11 OBLIGATORIOS)
Adobe Acrobat Reader; Microsoft 365 / Office; Autodesk DWG TrueView;
K-Lite Codec Pack; Huawei IdeaShare; Google Chrome; Google Earth Pro;
Microsoft Teams; Power BI Desktop; Citrix Workspace; Xerox Workplace Cloud Client.
SketchUp Viewer, Adobe AIR y Webex ya no forman parte de los requisitos.
