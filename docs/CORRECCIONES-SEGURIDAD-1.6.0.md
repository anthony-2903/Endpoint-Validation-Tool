# Correcciones de seguridad de APPTA 1.6.0

Fecha de preparación: 4 de octubre de 2026.
Estado: cambios locales, ejecutable compilado y ZIP generado; pendiente de firma,
configuración aprobada y validación en laboratorio corporativo.

Esta revisión responde a los temas de Auditoria_Seguridad_Endpoint_Readiness_Scanner_Chinalco.pdf.
Documenta cambios comprobados en el código y sus límites. No constituye certificación
antivirus, aprobación de Chinalco/Indra ni cierre formal de todos los hallazgos de TI.

## Cambios implementados

- Baseline integrado en la compilación y verificado por SHA-256 antes del primer escaneo
  y la revalidación. Una modificación externa bloquea el escaneo.
- Agentes evaluados desde SecurityAgents: presencia, servicio Running y versión mínima
  cuando son requeridos. Agentes opcionales ausentes no bloquean. Antivirus y firewall
  usan sus comprobaciones nativas de estado.
- BitLocker consulta protección, estado de conversión y porcentaje real; aplica Required,
  RequireProtection y MinimumEncryptionPercentage. Se eliminó el fallback a manage-bde.
- Windows sin Edition/MinimumBuild no se aprueba. El UBR mínimo se compara dentro de su
  build y los KB configurados se contrastan con QFE, indicando su cobertura limitada.
- Si una revalidación parcial alcanza condiciones de entrega, se repiten los siete
  controles antes del resultado final para detectar cambios en controles antes verdes.
- Cada validación conserva una carpeta nueva de evidencia bajo LOCALAPPDATA. No elimina
  reportes anteriores ni realiza borrado recursivo de carpetas de producción.
- Se restringe el acceso de la carpeta al ejecutor y SYSTEM. Se rechazan reparse points
  en rutas de datos, archivos de salida y destinos de apertura. DLL nativas se buscan
  en System32. Se registran hashes del EXE, baseline y reportes en Integrity.json.
- PDF y carpeta de evidencia se abren mediante el escritorio sin elevación, verificando
  el token de ese escritorio. No se busca Edge/Explorer en rutas de usuario; si falla
  la delegación se informa la ubicación para apertura manual.
- Windows Update utiliza la fuente y modo Online del baseline. La plantilla usa Default
  y Online=false. Una caché sin pendientes no acredita actualidad y queda NO EVALUADO;
  búsquedas fallidas o parcialmente correctas tampoco se aprueban.
- Wi-Fi puede exigir seguridad, 802.1X y perfil. Se comprueban juntos en el mismo adaptador.
  La plantilla no inventa parámetros de autenticación que TI no ha proporcionado.
- Se limita la espera por control. Una consulta vencida queda NO EVALUADO y bloquea otro
  escaneo mientras siga terminando. No se afirma cancelación forzosa de WMI/COM.
- Se sustituyeron búsquedas amplias con regex por nombres y prefijos literales del baseline.
  Se eliminó la lectura de versiones de EXE desde InstallLocation de aplicaciones.
- El EXE lleva versión 1.6.0.0. La web y las guías describen el piloto, baseline integrado,
  almacenamiento y limitaciones. El empaquetador rechaza un EXE sin el baseline correspondiente.

## Estado frente a los temas de la auditoría

| Tema | Estado y límite |
| --- | --- |
| H-01: firma y elevación | Preparación de firma disponible; EXE sigue NotSigned. Interfaz elevada permanece. Separar interfaz y helper requiere otra fase de arquitectura. |
| H-02: procesos/rutas externas | Apertura delegada al escritorio y búsquedas de lectores eliminadas. Integración real pendiente de probar en laboratorio. |
| H-03: baseline modificable | Modificaciones del JSON externo rechazadas contra el recurso del EXE. Reemplazar el EXE sigue requiriendo confianza de firma y distribución; el pin solo no demuestra aprobación de TI. |
| H-04: campos sin aplicar | Se aplican las reglas de agentes, cifrado, actualizaciones y Wi-Fi descritas. Faltan valores corporativos aprobados. |
| H-05: agente instalado pero detenido | Servicio requerido distinto de Running no pasa; versión desconocida o sin mínimo aprobado tampoco pasa para un agente requerido. |
| H-06: cifrado incompleto | Porcentaje y estado de protección/conversión evaluados; estados desconocidos no se aprueban. |
| H-07: Windows con estándar vacío | NO EVALUADO; no se emite conformidad con configuración incompleta. |
| H-08: inventario KB limitado | Límite QFE documentado. No se implementó cobertura exhaustiva de CBS, supersedencia o todas las actualizaciones. |
| H-09: resultados verdes antiguos | Comprobación completa antes de aprobar una revalidación que resuelve pendientes. El reporte conserva timestamps de los controles. |
| H-10: historial eliminado | Carpetas únicas por validación; reportes y archivos anteriores conservados. |
| H-11: borrado siguiendo junctions | Eliminado el borrado recursivo de producción y rechazadas rutas con reparse points. No se declara protección atómica contra todas las carreras de un propietario/administrador hostil. |
| H-12: Windows Update público forzado | Fuente configurable; no se fuerza WindowsUpdate público ni búsqueda online en la plantilla. TI debe autorizar la fuente operativa. |
| H-13: SSID como identidad | Se añaden requisitos de seguridad/802.1X/perfil, pero no prueba identidad EAP/RADIUS, certificados, VLAN o acceso a recursos. Hallazgo parcialmente mitigado. |
| H-14: software y regex | Prefijos literales reducen ambigüedad; inventario de registro permanece limitado. No certifica editor ni cubre todas las aplicaciones MSIX/portables. |

## Configuración que falta

El usuario confirmó que todavía no dispone de Windows (edición, build y UBR) ni versiones
mínimas de agentes aprobados por TI. Se conservan los campos de edición/build y versiones
pendientes. UBR=0 es un marcador de la plantilla, no un valor aprobado: Windows permanece
sin aprobar por su configuración incompleta.

AllowedMembers también permanece vacío. TI debe definir administradores autorizados,
fuente de actualización, versiones/servicios de agentes y autenticación Wi-Fi aplicables.
La ausencia de estos datos no debe resolverse copiando el estado del equipo como estándar.
Modificar el baseline distribuido bloquea el escaneo: TI debe aprobar el fuente, recompilar,
probar, firmar y volver a empaquetar. La versión incluida es para piloto.

## Verificación realizada

- python Endpoint-Validation-Tool-main/build.py --test: 113 pruebas de regresión aprobadas.
  Datos de equipo ficticios, evaluación de estados simulados y evidencia temporal.
- Compilación del EXE 1.6.0 completada con el compilador de .NET Framework.
- npm test desde website: 6 pruebas aprobadas.
- npm run build desde website: TypeScript y exportación estática completados.
- ZIP exportado: tres archivos, CRC correcto, SHA-256 verificado y EXE idéntico al compilado.
- Get-AuthenticodeSignature sobre el EXE: NotSigned.
- Revisión del script de firma, incluyendo el tipo string real de ObjectId del proveedor de
  certificados. No se creó un certificado, no se instaló confianza y no se firmó el EXE.
  La preparación de una prueba simulada de firma fue bloqueada por revisión automática
  (motivo informado: política, sin más detalle). Tampoco pudo usarse Parser.ParseFile desde
  PowerShell en ConstrainedLanguage. No se modificó la política para superar esos límites.

No se ejecutó un escaneo completo del producto en este equipo corporativo. No se activó
Defender, no se detuvieron agentes y no se añadieron exclusiones. Los resultados históricos
sobre el binario anterior no certifican este binario nuevo. Está pendiente la homologación
real con BitLocker, WSUS/Windows Update, WLAN, agentes y la delegación del escritorio.

## Artefactos de esta preparación

- Ejecutable: Endpoint-Validation-Tool-main/EndpointReadinessScanner.exe
- SHA-256 del EXE: `da7723db49c77a9e3c87eac3c5ffa8ea4cc7484f51176325cf2cfcb70dcd9110`
- ZIP: `APPTA-1.6.0-2568c316e052-Windows.zip`
- SHA-256 del ZIP: `2568c316e052310f58af8e42c9ec1013231965a7664f7ba1c65d018eb2078563`
- El ZIP está generado en website/public/downloads y en website/out/downloads.
- La firma modificará el hash del EXE y del ZIP; estos valores son de la versión sin firma.

## Límites de evidencia y próximos pasos

Integrity.json está sin firma; el propietario o un administrador puede modificar evidencia
 y manifiesto. Para prueba resistente a alteraciones se necesita custodia externa o sellado
 con una identidad autorizada. La aplicación no envía reportes a servidores.

Si UAC usa otra cuenta, la identidad y LOCALAPPDATA corresponden al ejecutor administrativo.
La evidencia pertenece a esa cuenta; TI debe definir transferencia autorizada. Se etiqueta
ExecutedBy para no confundirla con el usuario destinatario del equipo.

Las fuentes del inventario no certifican autenticidad de una instalación, el estado de un
servicio no prueba enrolamiento/salud en la consola del agente, y la información puede cambiar
 después de evaluar. Una prueba de cero malware o garantía de cero alertas no deriva de las
pruebas de regresión ni de una firma.

Para firma gratuita de laboratorio y certificado interno consulta
[FIRMA-DIGITAL-GRATUITA.md](FIRMA-DIGITAL-GRATUITA.md). Para distribución pública hay vías como
MSIX/Store o programas OSS sujetos a condiciones; un certificado autofirmado no genera
confianza pública automática. La decisión de publicación y piloto corresponde al proceso de TI.

## Automatización implementada

Tools/prepare_release.ps1 integra el flujo de pruebas aisladas, compilación, firma opcional,
pruebas web y exportación. Valida el certificado antes de reemplazar el EXE. Después de
firmar verifica que el hash del EXE no cambie durante el empaquetado y comprueba el ZIP
exportado. No publica el repositorio ni cambia políticas del equipo.

El 4 de octubre de 2026 se ejecutó correctamente el flujo sin Thumbprint: 113 pruebas
de escritorio y 6 de la web aprobadas; ZIP exportado y hash comprobado; firma NotSigned.
Se verificaron además dos precondiciones: certificado inexistente y TimestampServer sin
Thumbprint. Ambas detuvieron el flujo antes de compilar y el EXE permaneció idéntico.
Estas comprobaciones no crean certificados ni simulan firmas mediante sustitución de cmdlets.

La comprobación de certificados no encontró certificados de firma de código en CurrentUser/My.
La firma real con un certificado seleccionado continúa pendiente. El usuario puede elegir
certificado de TI o la opción autofirmada de laboratorio; no se instaló confianza ni se
seleccionó una identidad corporativa automáticamente.
