ENDPOINT READINESS SCANNER v1.5.1

PROPÓSITO
Scanner local, sin remediación, para que personal N2 valide siete controles críticos antes de entregar un equipo Windows: Administradores locales, BitLocker, agentes de seguridad, software base, Windows/KB, Windows Update y conexión Wi-Fi corporativa.

REQUISITOS Y EJECUCIÓN
- Windows con .NET Framework 4.x (incluido en Windows 10 y Windows 11).
- Ejecute EndpointReadinessScanner.exe. Es una aplicación de escritorio; no utiliza PowerShell.
- El ejecutable solicita permisos administrativos mediante UAC al iniciarse. Acéptelos para realizar la validación completa.
- No se instala software ni se modifica la configuración del equipo.

CONFIGURACIÓN DEL BASELINE
Edite Baseline.json antes de uso productivo. Defina los miembros autorizados de Administradores locales, los agentes y servicios requeridos, el software obligatorio y las reglas de Windows/KB. La plantilla incluye Google Chrome y Adobe Acrobat como software requerido. Ajuste MinimumVersion a la versión mínima aprobada por su organización; el scanner compara la versión instalada con ese valor. Los arreglos vacíos de la plantilla se reportan como ADVERTENCIA y, al ser controles críticos, impiden aprobar el equipo. Los nombres de miembros deben coincidir con los devueltos por Windows, por ejemplo DOMINIO\AdminIT.

RESULTADOS
Los estados son OK, FALLA, ADVERTENCIA y NO EVALUADO. La lista muestra un icono: ✓ para OK, ✕ para FALLA, ! para ADVERTENCIA y ? para NO EVALUADO. Seleccione un control de la lista para ver lo esperado, lo detectado, el motivo y la acción necesaria. El resultado final es APTO PARA ENTREGA únicamente cuando los siete controles críticos tienen estado OK. El scanner nunca corrige configuraciones ni expone claves BitLocker o Wi-Fi.

WI-FI CORPORATIVA
Configure CorporateWifi.Ssid en Baseline.json. La plantilla usa MCP_INT_CORP como SSID requerido. El scanner consulta la API nativa WLAN de Windows, sin ejecutar netsh, PowerShell ni CMD. Aprueba solo cuando la misma interfaz tiene estado conectado y el SSID coincide exactamente, incluyendo mayúsculas y espacios. Un control opcional deshabilitado no requiere SSID. Si Windows deniega la consulta, el resultado es NO EVALUADO; revise los permisos de ubicación y el servicio WLAN AutoConfig. No guarda ni muestra contraseñas o claves Wi-Fi. La comprobación de SSID no sustituye la validación de autenticación 802.1X, VLAN, DNS o acceso a recursos internos.

WINDOWS UPDATE
La sección WindowsUpdate del Baseline.json controla esta validación. Con Required, RequireNoPendingUpdates y RequireNoReboot en true, el equipo solo aprueba si Windows no informa actualizaciones visibles pendientes ni un reinicio pendiente. El scanner consulta la API local de Windows Update; no descarga, instala ni modifica actualizaciones.

EVIDENCIA Y REGISTROS
Al terminar se crea Evidence\YYYY\MM\SERIAL_YYYYMMDD_HHMMSS\ con Resultado.json, Resumen.txt y Auditoria.log. Los mensajes técnicos se almacenan en Logs\Scanner.log.

ESTRUCTURA
EndpointReadinessScanner.exe  Aplicación gráfica de escritorio
EndpointReadinessScanner.cs  Código fuente de la aplicación
NativeSecurityChecks.cs  Consultas nativas de seguridad y Wi-Fi
ControlDetailsView.cs  Presentación del expediente del control seleccionado
build.py  Compilación y pruebas con Python y .NET Framework
Tests\NativeChecksTests.cs  Pruebas de regresión
Baseline.json  Estándar configurable
Evidence\  Evidencia generada automáticamente
Logs\  Registro técnico

LIMITACIONES V1
No incluye remediación, TPM, Secure Boot, hardware, VPN, red, perfiles, tickets ni integración con ServiceDesk. La comparación de software usa las claves de desinstalación de Windows; ciertos instaladores portables pueden no aparecer allí.

CAMBIOS v1.5.1
- Antivirus: consulta WscGetSecurityProviderHealth. Solo el estado GOOD aprueba; POOR y SNOOZE fallan. NOTMONITORED, errores o servicio no disponible se reportan NO EVALUADO. Un servicio WinDefend iniciado no basta para aprobar.
- Firewall: consulta CurrentProfileTypes y FirewallEnabled. Todos los perfiles en uso deben estar habilitados. Un servicio mpssvc iniciado no basta para aprobar.
- Wi-Fi: consulta WlanEnumInterfaces y WlanQueryInterface; exige conexión activa al SSID corporativo. Estas consultas no cambian conexiones ni solicitan claves.
- Zoom eliminado de RequiredSoftware; se conservan las otras 14 aplicaciones.

COMPILACIÓN Y PRUEBAS
Requiere Python 3 y el compilador de .NET Framework 4.x de Windows.
Desde la carpeta del proyecto: python build.py
Pruebas aisladas: python build.py --test
Pruebas y consultas nativas de solo lectura: python build.py --test --native-smoke
Las pruebas no inician el escaneo completo ni eliminan evidencia. La compilación actualiza EndpointReadinessScanner.exe, el único ejecutable distribuido para la versión 1.5.1.

REFERENCIAS DE LAS APIS
https://learn.microsoft.com/en-us/windows/win32/api/wscapi/nf-wscapi-wscgetsecurityproviderhealth
https://learn.microsoft.com/en-us/windows/win32/api/wscapi/ne-wscapi-wsc_security_provider_health
https://learn.microsoft.com/en-us/windows/win32/api/netfw/nf-netfw-inetfwpolicy2-get_currentprofiletypes
https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanqueryinterface
