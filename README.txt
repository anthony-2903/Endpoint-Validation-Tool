APPTA v1.5.1

IDENTIDAD VISUAL
APPTA muestra los logos de Indra Group y Chalco en los extremos de la cabecera azul, sobre fondos blancos con bordes redondeados y difuminados. El efecto se dibuja en la interfaz y conserva las imágenes originales. Los logos se integran en el ejecutable durante la compilación desde Assets\Indra.png y Assets\Chalco.png; no es necesario distribuir la carpeta Assets. El nombre APPTA también aparece en la ventana y en los reportes PDF, JSON y de texto.

PROPÓSITO
Scanner local, sin remediación, para que personal N2 valide siete controles críticos antes de entregar un equipo Windows: Administradores locales, BitLocker, agentes de seguridad, software base, Windows/KB, Windows Update y conexión Wi-Fi corporativa.

REQUISITOS Y EJECUCIÓN
- Windows con .NET Framework 4.x (incluido en Windows 10 y Windows 11).
- Ejecute APPTA.exe. Es una aplicación de escritorio; no utiliza PowerShell.
- El ejecutable solicita permisos administrativos mediante UAC al iniciarse. Acéptelos para realizar la validación completa.
- No se instala software ni se modifica la configuración del equipo.

CONFIGURACIÓN DEL BASELINE
Edite Baseline.json antes de uso productivo. Defina los miembros autorizados de Administradores locales, los agentes y servicios requeridos, el software obligatorio y las reglas de Windows/KB. La plantilla incluye Google Chrome y Adobe Acrobat como software requerido. Ajuste MinimumVersion a la versión mínima aprobada por su organización; el scanner compara la versión instalada con ese valor. Los arreglos vacíos de la plantilla se reportan como ADVERTENCIA y, al ser controles críticos, impiden aprobar el equipo. Los nombres de miembros deben coincidir con los devueltos por Windows, por ejemplo DOMINIO\AdminIT.

RESULTADOS
Los estados son OK, FALLA, ADVERTENCIA y NO EVALUADO. La lista muestra un icono: ✓ para OK, ✕ para FALLA, ! para ADVERTENCIA y ? para NO EVALUADO. Seleccione un control de la lista para ver lo esperado, lo detectado, el motivo y la acción necesaria. El resultado final es APTO PARA ENTREGA únicamente cuando los siete controles críticos tienen estado OK. El scanner nunca corrige configuraciones ni expone claves BitLocker o Wi-Fi.

ANUNCIO DE VOZ AL FINALIZAR
Al terminar, la aplicación anuncia cuántos controles están completos, nombra los controles con FALLA, ADVERTENCIA o NO EVALUADO y cierra indicando si el equipo está apto para entrega. El total se obtiene de los resultados del escaneo; actualmente son siete controles.
Ejemplo: "La revisión del equipo ha terminado. 4 de 7 controles están completos. Se encontraron fallas en estos controles. BitLocker. Hay advertencias en los siguientes controles. Actualizaciones de Windows. No fue posible evaluar estos controles. Wifi corporativa. El equipo no está apto para entrega."
La voz principal es Camila Neural (español de Perú). Sus 49 audios pregrabados están integrados en APPTA.exe y se reproducen con SoundPlayer, sin internet, PowerShell, CMD ni instalación de voces en cada dispositivo. Hay conteos completos para uno a siete controles, nombres de controles, encabezados por estado y resultados finales.
Los audios se generaron una vez durante el desarrollo usando el servicio de voz de Microsoft Edge. El scanner no llama a ese servicio ni envía resultados del equipo. Solo se necesita una salida de audio disponible y volumen audible en Windows. Los errores de audio no cambian el resultado del escaneo.
Si en el futuro se agregan controles sin grabación, o falla la reproducción grabada, se conserva System.Speech como respaldo local; esa voz puede sonar sintética. La generación de los resultados normales actuales usa los audios integrados de Camila.
La reproducción es asíncrona y se detiene al iniciar otro escaneo o cerrar la aplicación. Si el escaneo se interrumpe, se anuncia que no se pudo completar y que el equipo no está apto.
La narración utiliza frases completas, pausas breves entre controles y una pausa antes del resultado final. Se eliminaron silencios largos de las grabaciones para mantener continuidad.

WI-FI CORPORATIVA
Configure CorporateWifi.Ssid en Baseline.json. La plantilla usa MCP_INT_CORP como SSID requerido. El scanner consulta la API nativa WLAN de Windows, sin ejecutar netsh, PowerShell ni CMD. Aprueba solo cuando la misma interfaz tiene estado conectado y el SSID coincide exactamente, incluyendo mayúsculas y espacios. Un control opcional deshabilitado no requiere SSID. Si Windows deniega la consulta, el resultado es NO EVALUADO; revise los permisos de ubicación y el servicio WLAN AutoConfig. No guarda ni muestra contraseñas o claves Wi-Fi. La comprobación de SSID no sustituye la validación de autenticación 802.1X, VLAN, DNS o acceso a recursos internos.

WINDOWS UPDATE
La sección WindowsUpdate del Baseline.json controla esta validación. Con Required, RequireNoPendingUpdates y RequireNoReboot en true, el equipo solo aprueba si Windows no informa actualizaciones visibles pendientes ni un reinicio pendiente. El scanner consulta la API local de Windows Update; no descarga, instala ni modifica actualizaciones.

EVIDENCIA Y REGISTROS
Al terminar se crea Evidence\YYYY\MM\SERIAL_YYYYMMDD_HHMMSS\ con Reporte.pdf, Resultado.json, Resumen.txt y Auditoria.log. Cada nuevo escaneo completo elimina la evidencia anterior: el flujo está pensado para validar un dispositivo antes de entregarlo. Los mensajes técnicos se almacenan en Logs\Scanner.log.

REPORTE PDF Y REVALIDACIÓN
El reporte PDF se genera automáticamente y contiene el resultado final, los datos del equipo, el resumen de los siete controles y su expediente detallado, con fecha de revisión por control. ABRIR PDF abre el archivo local directamente en Microsoft Edge cuando está instalado, con el lector predeterminado de Windows como respaldo; VER EVIDENCIA abre la carpeta del reporte. La generación es nativa en C#, sin impresora virtual, internet, Python, PowerShell ni CMD en los equipos validados.
Tras un escaneo completo, REVALIDAR PENDIENTES vuelve a consultar únicamente FALLA, ADVERTENCIA y NO EVALUADO. Conserva los resultados OK y sus fechas originales; actualiza el resultado final, la voz y los cuatro archivos de la misma carpeta de evidencia. No crea un historial de reportes. El botón permanece deshabilitado si todos los controles están OK o durante una validación.
Si Baseline.json cambió o el equipo no coincide con el escaneo previo, se requiere un escaneo completo. La revalidación solo está disponible en la sesión actual: al cerrar y volver a abrir la aplicación debe iniciar un escaneo completo.
ABRIR PDF utiliza una copia temporal para que el lector no bloquee Reporte.pdf dentro de Evidence al revalidar o iniciar otro escaneo. Las copias desbloqueadas se eliminan al abrir otro reporte. Si un reporte anterior fue abierto directamente desde Evidence y sigue bloqueado, el nuevo escaneo continúa; su eliminación se reintenta en el siguiente escaneo completo cuando el lector lo libere.

ESTRUCTURA
APPTA.exe  Aplicación gráfica de escritorio
EndpointReadinessScanner.cs  Código fuente de la aplicación
NativeSecurityChecks.cs  Consultas nativas de seguridad y Wi-Fi
ControlDetailsView.cs  Presentación del expediente del control seleccionado
ScanVoiceAnnouncer.cs  Anuncio local del resultado del escaneo
RecordedVoicePack.cs  Composición de los audios neuronales integrados
ScanWorkflow.cs  Evaluación y revalidación de controles pendientes
PdfReportWriter.cs  Generación nativa del reporte PDF
PdfReportOpener.cs  Apertura del reporte local en Edge o lector de Windows
Audio\Camila\  Grabaciones fuente y manifiesto con hashes para compilación
Tools\generate_voice_assets.py  Generador opcional de las grabaciones (solo desarrollo)
build.py  Compilación y pruebas con Python y .NET Framework
Tests\NativeChecksTests.cs  Pruebas de regresión
Tests\ScanVoiceTests.cs  Pruebas del resumen de voz y generación de audio
Tests\WorkflowTests.cs  Pruebas de revalidación, evidencia y botones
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
Pruebas y muestra de voz en un WAV, sin reproducirlo: python build.py --test --voice-preview ruta\ResumenVoz.wav
Pruebas y reportes PDF de muestra con datos ficticios: python build.py --test --pdf-preview ruta\Reporte.pdf
Las pruebas no inician el escaneo completo ni eliminan evidencia. La compilación actualiza APPTA.exe, el único ejecutable distribuido para la versión 1.5.1.
No hace falta copiar Audio\Camila\ a los equipos: los audios se incrustan al compilar. Para ejecutar el scanner, distribuya APPTA.exe y Baseline.json juntos.

REGENERACIÓN OPCIONAL DE LA VOZ (SOLO DESARROLLO)
La compilación normal usa las grabaciones existentes y no requiere internet ni librerías adicionales de audio. Para regenerarlas, el script Tools\generate_voice_assets.py necesita internet, edge-tts 7.2.8 e imageio-ffmpeg 0.6.0. Esas librerías y FFmpeg no forman parte del scanner ni se ejecutan en los equipos escaneados.
Comando del generador: python Tools\generate_voice_assets.py --tools-directory ruta\librerias
La voz por defecto es es-PE-CamilaNeural y la velocidad es -4%. Cada WAV se normaliza a PCM mono de 24 kHz y 16 bits. Audio\Camila\manifest.json registra las frases y hashes SHA-256; build.py verifica los hashes e integra los 49 WAV como recursos del ejecutable.

REFERENCIAS DE LAS APIS
https://learn.microsoft.com/en-us/windows/win32/api/wscapi/nf-wscapi-wscgetsecurityproviderhealth
https://learn.microsoft.com/en-us/windows/win32/api/wscapi/ne-wscapi-wsc_security_provider_health
https://learn.microsoft.com/en-us/windows/win32/api/netfw/nf-netfw-inetfwpolicy2-get_currentprofiletypes
https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanqueryinterface
https://learn.microsoft.com/en-us/dotnet/api/system.speech.synthesis.speechsynthesizer.speakasync
https://github.com/rany2/edge-tts
