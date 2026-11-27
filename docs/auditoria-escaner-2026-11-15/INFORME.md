# Auditoría del software APPTA Scanner para Windows

Fecha: 15 de noviembre de 2026, Perú. Versión: 1.6.16.
Commit de las fuentes: `7e8347f7f583b4ceab69313c70609349da3adc63`.
SHA-256 del EXE existente: `43fe8d72214f2fb3846f164417cc1467b775dc2987c871d4acbd715505652dc3`.

Actualización posterior: se implementaron correcciones para SC01, SC02, SC04 y los límites de espera de SC05 en una candidata 1.6.17, conservando el EXE original. Véase [Correcciones y validación de la candidata](../CORRECCIONES-ESCANER-1.6.17.md). Este informe y sus resultados iniciales se conservan como fotografía anterior; la validación posterior está en `correcciones-regresion.log` y `correcciones-probes.json`. Los demás hallazgos conservan su alcance y estado pendiente.

La prioridad del escáner es mejorar la confianza en las comprobaciones y la evidencia de entrega. Se identificaron 12 hallazgos entre defectos, límites de diseño y configuraciones que necesitan aprobación. No se demostró ejecución remota de código, robo de credenciales ni compromiso del equipo. Esto no certifica su ausencia.

## Alcance exclusivo del escritorio

Se revisaron las fuentes C#, el baseline integrado, APIs nativas de Windows, autenticación del operador, generación y almacenamiento de PDF/JSON, privilegios, compilación y firma del EXE. Se excluyeron Next, Wrangler, el portal y las operaciones administrativas del backend. La auditoría anterior del portal no sustituye esta revisión.

Se hicieron diez pruebas adicionales con inventarios simulados, por reflexión, tanto sobre el EXE existente como sobre un EXE compilado temporalmente desde las fuentes. Se ejecutaron además las 315 comprobaciones de regresión existentes. Los escenarios se reprodujeron en ambos artefactos; esto no prueba identidad completa entre todo el código fuente y todos los métodos del EXE distribuido.

No se abrió la interfaz visible, no se ejecutaron los siete controles contra el equipo real, no se autenticó con una cuenta real, no se realizaron peticiones de red y no se escribieron claves del registro ni se alteraron cuentas, redes o BitLocker. Los archivos de las pruebas pertenecieron a un directorio temporal dedicado, eliminado al finalizar. No se cambió la aplicación ni se reemplazó su EXE.

Las pruebas de evidencias usan un formulario sin mostrar y objetos de equipo/operador simulados. Los reportes temporales no acreditan ningún endpoint. La reflexión sirve para inyectar escenarios y examinar resultados, y no constituye por sí sola una vía de ataque externa.

## Evidencia ejecutada

| Prueba | Escenario simulado | Resultado en EXE y fuentes | Interpretación |
| --- | --- | --- | --- |
| P01 | Baseline externo con un byte adicional | Rechazado | Control correcto |
| P02 | BitLocker al 100 % con protección suspendida | FALLA | Control correcto |
| P03 | Error de consulta del antivirus | NO EVALUADO | Control correcto |
| P04 | Consulta local de actualizaciones exitosa, sin pendientes ni prueba de frescura | OK | Alcance limitado por política actual |
| P05 | Conexión MCP-INT-TEMP sin cifrado | OK | Excepción explícita actual |
| P06 | Entrada Google Chrome con versión 999.0 y directorio inexistente | Seleccionada como coincidencia | No verifica instalación real en este paso |
| P07 | Registro Cortex XDR y estado Running, sin evidencia de consola | OK | Acredita estado local, no salud corporativa |
| P08 | Política Edition=Pro frente a Windows 11 Pro Education | OK | Comparación parcial, no identidad exacta de edición |
| P09 | Cuenta requerida 4dm0ns1t3 deshabilitada, pero miembro de Administradores | OK | La regla actual exige existencia y pertenencia, no habilitación |
| P10 | Error de escritura de PDF forzado con bloqueo exclusivo del archivo temporal | JSON con APTO PARA ENTREGA; sin Integrity.json; evidenceReady=false | Escritura parcial reproducida; la interfaz no la presenta como evidencia lista |

Las diez pruebas caracterizan comportamiento; que terminen con salida 0 no significa diez controles de seguridad aprobados. Las 315 regresiones existentes terminaron satisfactoriamente. Authenticode del EXE existente: **NotSigned**.

Evidencia completa en `scanner-probes.json`, `released-probe.log`, `current_sources-probe.log` y `desktop-regression.log`. Los hashes de la compilación temporal y del EXE existente son diferentes; el proceso no está configurado para demostrar compilación reproducible byte a byte.

## Hallazgos priorizados

Alta significa prioridad para la confiabilidad de una aprobación de entrega; no implica que se haya demostrado una vulnerabilidad remota crítica. Las decisiones de política se identifican expresamente.

### SC01 Detección de software basada en registros sin instalación verificable

**Prioridad alta. Debilidad de validación confirmada por código y P06.**

`Installed()` recolecta DisplayName, DisplayVersion e InstallLocation de HKLM/HKCU. `FindMatchingSoftware()` selecciona por nombre y versión; `CheckSoftware()` no comprueba que exista el paquete o binario. La prueba pasó una entrada inventada de Chrome con ruta inexistente y fue seleccionada. No se creó una entrada falsa en el registro real ni se ejecutó el escaneo completo con ella.

HKCU es modificable por su usuario. Además, si la elevación utiliza otra cuenta, HKCU corresponde a esa cuenta, que puede ser diferente al destinatario del equipo. Las excepciones de lectura de software base se silencian. La consecuencia puede ser un falso positivo de instalación o un diagnóstico de ausencia que realmente proviene de una consulta incompleta.

**Corrección:** inventario con origen y SID del perfil, errores propagados y estrategia específica por producto: paquete MSI/MSIX, binario esperado y versión verificable. Comprobar editor cuando aporte evidencia. No ejecutar UninstallString ni rutas arbitrarias del registro. Definir cuándo una instalación por usuario satisface la entrega.

**Aceptación:** entrada falsa, ruta inexistente y perfil incorrecto no acreditan instalación funcional; una lectura incompleta relevante devuelve NO EVALUADO. Ubicación: `src/EndpointReadinessScanner.cs:1132`, `:1162`, `:1170`; `src/AgentInspection.cs:129`.

### SC02 Evidencia parcial con veredicto de aprobación tras error de PDF

**Prioridad alta para uso del JSON como acta. Defecto reproducido en P10.**

`CreateEvidence()` escribe primero Resultado.json, Resumen.txt y Auditoria.log; después genera PDF y manifiesto. Al forzar una excepción de E/S en el PDF temporal, el JSON anterior permaneció con APTO PARA ENTREGA y no existía Integrity.json. La interfaz conserva evidenceReady=false y el flujo normal señala error: el defecto está en los archivos parciales persistidos, no en que la interfaz anuncie ese conjunto como listo.

**Corrección:** preparar todos los archivos en una carpeta provisional identificada como incompleta, verificar su consistencia y publicar el conjunto solo al terminar. Añadir un estado de finalización comprobable. En un fallo conservar diagnóstico de la operación fallida sin presentar el JSON parcial como acta final; no borrar evidencia histórica ni archivos ajenos.

**Aceptación:** PDF bloqueado, disco lleno, fallo del manifiesto o interrupción no dejan un conjunto consumible como evidencia final aprobada. Probar con inyección de E/S, sin llenar el disco real. Ubicación: `src/EndpointReadinessScanner.cs:1351`, `:1363`, `:1367`; `src/EvidenceStore.cs:40`.

### SC03 Modo estricto incompleto y resultado de entrega demasiado amplio

**Prioridad alta. Configuración y diferencia de lógica confirmadas por código.**

El baseline no define mínimos de edición/build o software y desactiva RequireCorporateStandard. Los controles pueden cumplir esa configuración y generar APTO PARA ENTREGA sin una matriz corporativa aprobada. Activar el interruptor tampoco cierra todo: los agentes exigen mínimo en modo estricto, pero `CheckSoftware()` solo compara MinimumVersion cuando tiene un valor y no consulta ese modo.

**Corrección:** distinguir inventario, conformidad técnica y autorización de entrega; representar criterios pendientes y excepciones. Validar que una política estricta esté completa antes de emitir su veredicto. Preparar esta lógica sin inventar versiones corporativas.

**Aceptación:** ningún requisito marcado como obligatorio y pendiente de definición produce aprobación corporativa. Propagar el mismo alcance a pantalla, voz, PDF, JSON y portapapeles. Ubicación: `Baseline.json`, `src/SecurityPolicy.cs:152`, `src/EndpointReadinessScanner.cs:1149`, `:777`, `:1361`.

### SC04 Windows compara ediciones mediante subcadenas

**Prioridad media; depende de si la política exige una edición exacta. Reproducido en P08.**

La comparación usa `device.Windows.IndexOf(rule.Edition.Trim(), ...)`. Edition=Pro aceptó Windows 11 Pro Education. También puede haber otros sufijos que satisfagan una cadena corta. El baseline actual tiene Edition vacío; el caso se activaría al configurar una restricción.

**Corrección:** consultar un identificador de edición estable y definir una lista explícita de ediciones aceptadas, conservando ProductName para mostrarlo. Si se desean familias de ediciones, modelarlas expresamente. Tratar datos de versión ausentes como no disponibles, sin interpretar una lectura fallida de UBR como un valor conocido.

**Aceptación:** Pro, Pro Education, Pro for Workstations y Enterprise se distinguen según la lista configurada; datos desconocidos no permiten aprobar una restricción exacta. Ubicación: `src/SecurityPolicy.cs:114`, `src/EndpointReadinessScanner.cs:994`.

### SC05 Consultas iniciales sin tiempo límite y trabajos agotados sin cancelación

**Prioridad media, disponibilidad. Confirmado por código; no se bloqueó WMI real.**

`GetDevice()` realiza tres consultas WMI sin configurar Options.Timeout. Se ejecuta mediante Task.Run antes del bucle que usa ScanWorkflow.EvaluateAsync, tanto al escanear como al revalidar. El timeout de 60 segundos por control no cubre esa etapa. Un proveedor que no responde puede dejar la operación esperando.

Además, EvaluateAsync devuelve NO EVALUADO al agotar el plazo, pero no cancela el trabajo. EnsureIdle impide iniciar otro escaneo mientras quede pendiente. Es correcto no convertir ese caso en OK, aunque la recuperación puede requerir cerrar el proceso si una llamada nunca termina. `RunOnSta()` también espera su hilo mediante Join sin un plazo propio.

**Corrección:** limitar cada consulta inicial, dar al usuario una salida coherente y diseñar cancelación cuando la API la soporte. Para consultas no cancelables, evaluar aislamiento en proceso de consulta restringido. Un CancellationToken por sí solo no detiene una llamada nativa que no lo atiende.

**Aceptación:** proveedores simulados bloqueados terminan en estado explícito y permiten recuperación acotada sin aprobar ni acumular trabajo indefinidamente. Ubicación: `src/EndpointReadinessScanner.cs:693`, `:758`, `:822`, `:954`, `:1282`; `src/ScanWorkflow.cs:35`.

### SC06 Estado local de agentes no acredita comunicación con consolas

**Prioridad alta si el acta afirma salud corporativa; limitación de alcance reproducida en P07.**

Con un inventario coincidente y servicio Running, Cortex recibe OK sin consultar última comunicación, tenant, política o salud en consola. La prueba no afirma haber falsificado un servicio real: caracteriza los datos que consume el evaluador. EMA obtiene versión del ejecutable del servicio, una mejora útil, pero eso tampoco confirma su comunicación.

**Corrección:** mostrar por separado instalado, servicio activo y salud en consola. Donde no exista integración autorizada, exigir evidencia manual como paso independiente de entrega. No introducir credenciales de consola privilegiadas en el EXE.

**Aceptación:** sin evidencia de consola no se declara verificada la comunicación o política corporativa. Ubicación: `src/EndpointReadinessScanner.cs:1083`, `src/AgentInspection.cs:166`, `src/SecurityPolicy.cs:147`.

### SC07 BitLocker limita el conjunto a unidades fijas listas con letra

**Prioridad media; depende del alcance de cifrado que exija el cliente. Confirmado por código, pendiente de laboratorio.**

El conjunto esperado se construye con DriveType.Fixed e IsReady y la enumeración WMI se filtra por DriveLetter. Un volumen sin letra o una unidad fija no lista queda fuera de ese conjunto. El control verifica correctamente suspensión frente a 100 % cifrado en P02; la limitación está en qué volúmenes considera.

**Corrección:** definir si se exige SO, datos o todos los volúmenes, enumerar identificadores de volumen y explicar exclusiones. Un volumen incluido en la política cuyo estado no puede consultarse debe permanecer NO EVALUADO.

**Aceptación:** laboratorio con volumen adicional bloqueado/no listo y volumen sin letra; las exclusiones se distinguen de volúmenes verificados. Ubicación: `src/EndpointReadinessScanner.cs:1057`, `:1064`.

### SC08 Wi-Fi permite una red abierta y no autentica identidad corporativa

**Prioridad alta si se presenta como prueba de conexión corporativa segura. Política explícita, no bypass nuevo. Reproducido en P05.**

MCP-INT-TEMP está en AllowUnencryptedSsids; una conexión simulada abierta con ese nombre produce OK. La validación de SSID y cifrado tampoco acredita por sí sola identidad del servidor, certificado EAP, VLAN o gestión del perfil. El texto actual ya advierte parte de ese límite.

**Corrección:** conservar la distinción entre red aceptada y autenticación corporativa. Preparar excepciones visibles con responsable y vencimiento. TI debe decidir si retira la excepción y si exige un perfil administrado, EAP y validación del servidor. RequireOneX=true por sí solo no prueba todos esos aspectos.

**Aceptación:** la excepción no se presenta como conexión cifrada o identidad corporativa comprobada. No cambiar esa política operativa sin acordarla. Ubicación: `Baseline.json:260`, `src/NativeSecurityChecks.cs:83`, `src/EndpointReadinessScanner.cs:1307`.

### SC09 Actualizaciones aprobadas sin demostrar catálogo vigente

**Prioridad alta para entrega con requisito de parches al día. Política explícita reproducida en P04.**

Online=false y RequireFreshCatalog=false permiten OK cuando la consulta local devuelve cero pendientes y no hay reinicio. El texto informa correctamente que no se probó frescura. La consulta excluye además actualizaciones ocultas mediante IsHidden=0. No demuestra que no existan parches nuevos en la fuente corporativa.

**Corrección:** modelar validación local limitada y validación vigente; registrar fuente efectiva, hora y resultado. Acordar fuente administrada o pública y tratamiento de ocultas. Si se autoriza offline, definir qué evidencia permite calcular antigüedad máxima.

**Aceptación:** no afirmar equipo al día cuando solo se verificó el catálogo local. La fuente corporativa caída no provoca cambio silencioso a una fuente pública. Ubicación: `Baseline.json:251`, `src/EndpointReadinessScanner.cs:1242`, `src/SecurityPolicy.cs:132`.

### SC10 Proceso completo elevado antes de autenticar

**Prioridad media, reducción de superficie. Confirmado por manifiesto y arranque; escalación explotable no demostrada.**

UAC y StartupAccess exigen administrador. Credenciales del operador, red, UI, inventarios y PDF se procesan en ese mismo proceso. Las APIs revisadas consultan el equipo y no ejecutan acciones de corrección; la elevación necesaria debe justificarse por llamada.

**Corrección:** interfaz y autenticación sin elevación y helper mínimo para consultas que realmente la necesitan. Definir IPC autenticado, operaciones permitidas y parámetros limitados. Mantener UAC mientras se prueba el rediseño; retirarlo sin adaptación puede producir lecturas incompletas.

**Aceptación:** datos de UI, rutas o argumentos arbitrarios no se convierten en operaciones privilegiadas. Conservar apertura de reportes a través del escritorio sin elevación. Ubicación: `src/EndpointReadinessScanner.manifest:6`, `src/StartupAccess.cs`, `src/EndpointReadinessScanner.cs:206`, `src/DesktopLauncher.cs`.

### SC11 Hashes locales y hora del equipo no aportan custodia independiente

**Prioridad alta cuando el reporte es acta. Limitación conocida, confirmada por diseño.**

La carpeta privada protege frente a otras cuentas ordinarias, pero el operador conserva FullControl. Integrity.json no está firmado y puede recalcularse al modificar el conjunto. Fechas de consulta, ejecución y verificación se generan desde el reloj del endpoint. No hay recepción central desde el escáner.

**Corrección inmediata:** explicitar el alcance y adjuntar archivos a un ticket o repositorio con historial. Para integración futura: recepción autenticada, fecha del servidor, retención, acceso restringido y detección de cambios. La firma del EXE tampoco firma automáticamente sus reportes, y el almacenamiento central no demuestra la veracidad de un cliente manipulado.

**Aceptación:** fecha de medición local se distingue de recepción corporativa y se detectan cambios posteriores a custodia. Ubicación: `src/EvidenceStore.cs:21`, `:40`; `src/OperatorAuthentication.cs:23`; `src/EndpointReadinessScanner.cs:1362`.

### SC12 EXE sin firma y trazabilidad de construcción pendiente

**Prioridad media para laboratorio y alta para distribución autorizada. NotSigned comprobado.**

El hash identifica este archivo, pero no acredita editor ni prueba correspondencia completa con las fuentes. Las pruebas compararon diez comportamientos en ambos artefactos, no todas las instrucciones. El instalador conserva MyAppVersion=1.6.11 frente a 1.6.16 del producto, lo que puede inducir errores de inventario y distribución.

**Corrección:** release manifest con commit, baseline, herramientas, hashes y resultados; compilación limpia supervisada; versión consistente en instalador y ensamblado. Acordar certificado/custodia con TI. Firmar después de compilar y verificar el artefacto definitivo. No almacenar una clave privada de firma en el repositorio ni en el EXE.

**Aceptación:** se puede identificar inequívocamente el candidato revisado y qué versión se instaló. Registrar límites de reproducibilidad y decisión sobre firma. La firma no garantiza aceptación de Cortex. Ubicación: `build.py`, `src/AssemblyInfo.cs`, `Tools/ApptaScanner.iss:7`, `Tools/prepare_release.ps1`, `Tools/sign_release.ps1`.

## Decisiones y endurecimiento adicionales

- **Cuenta de soporte habilitada:** P09 demuestra que una cuenta requerida deshabilitada también cumple. Eso concuerda con la regla actual de existencia y pertenencia. Si debe estar disponible para soporte, añadir RequireEnabled expresamente y probar estado desconocido. No convertir automáticamente en falla a cualquier administrador deshabilitado.
- **MFA del operador:** el cliente de escritorio implementa contraseña, identidad y rol activo, sin flujo de segundo factor. Definir exigencia y recuperación junto al backend; no activar un requisito remoto que deje al cliente sin una vía compatible de acceso.
- **Cierre de sesión:** salir normalmente libera tokens en memoria; Dispose no llama al logout remoto. Revisar si se necesita revocación al cerrar y cómo informar fallos. No se demostró acceso posterior mediante un token robado.
- **Datos no confiables y disponibilidad:** poner límites de longitud/cantidad a inventarios, textos y evidencia. La generación de PDF procesa textos del equipo sin un límite general de tamaño. Las pruebas actuales cubren documentos largos habituales, no entradas adversarias enormes. No se ejecutó un ataque de agotamiento.
- **Persistencia local:** evaluar retención y minimización de nombres de cuentas, identificadores y datos del equipo. Evitar copiar automáticamente datos sensibles al portapapeles; la función actual requiere acción del usuario.
- **Carreras de archivos:** RejectLinks y ACL son mitigaciones útiles; falta probar carreras de sustitución de enlaces entre comprobación y escritura. No se declara una escalación por enlaces sin reproducción.
- **Dependencias del escritorio:** usa ensamblados de .NET Framework y APIs de Windows; npm audit no las audita. Fijar requisitos de Windows/.NET y mantenimiento del entorno. No se realizó un inventario de parches del sistema del usuario.

## Controles que sí se observaron correctamente

- El baseline integrado prevalece como referencia y un archivo externo modificado se rechaza; no se ejecutan instrucciones del baseline.
- La autenticación usa un origen HTTPS fijo, validación de certificados del sistema, sin redirecciones ni cookies, timeout de 15 segundos y límite de respuesta de 1 MiB. No se encontró una clave administrativa embebida en las fuentes de escritorio.
- Usuario y rol se verifican en servidor y vuelven a comprobarse antes de escribir evidencia. Roles desconocidos o inactivos no autorizan un nuevo reporte por el flujo normal.
- Los tokens no forman parte del objeto de identidad serializado en los reportes; errores de autenticación devuelven mensajes genéricos.
- Los errores y tiempos agotados de los controles no se convierten en OK; la revalidación hace una revisión completa antes de aprobar.
- BitLocker suspendido falla aunque figure 100 % cifrado. Un fallo de consulta del antivirus queda NO EVALUADO.
- Los imports nativos revisados limitan búsqueda de DLL a System32; el escáner no ejecuta cmd, PowerShell o UninstallString para efectuar sus comprobaciones.
- El PDF escapa sus caracteres de control de formato, los diagnósticos limitan tamaño y datos, y los reportes se abren mediante el escritorio sin elevación.

No se utilizó un analizador de malware ni se sometió el binario a un sandbox de Cortex/WildFire. Las observaciones anteriores proceden de código y pruebas y no son un veredicto antivirus.

## Orden de corrección propuesto

1. SC02: publicar evidencias de forma completa y comprobable. Es una corrección técnica que puede prepararse sin requisitos nuevos de TI.
2. SC01 y SC04: endurecer instalación real de software y comparación de edición; añadir pruebas que fallen con las entradas simuladas aquí documentadas.
3. SC05: acotar consultas iniciales y recuperación de consultas agotadas.
4. SC03: distinguir alcance y cerrar validación de políticas incompletas. Alinear pantalla, voz y reportes.
5. Preparar matriz de decisiones para SC06–SC09 y la cuenta habilitada, conservando las excepciones actuales como tales hasta acordar su tratamiento.
6. Preparar custodia y release controlado (SC11–SC12) y estimar separación de privilegios (SC10).

Después de cada cambio, ejecutar las regresiones y transformar las pruebas de caracterización afectadas en pruebas de seguridad con el resultado esperado. La salida actual de los probes debe conservarse como evidencia anterior, no sobrescribirse para aparentar correcciones.

## Reproducción y archivos

Desde la raíz, con un Python de desarrollo autorizado y el compilador .NET Framework de Windows disponible:

```powershell
python Tools/Diagnostics/audit_scanner_security.py --output-dir RUTA_NUEVA_DE_EVIDENCIAS
```

El runner compila el harness y una copia temporal de las fuentes, carga el EXE existente por reflexión, ejecuta P01–P10 sobre ambos y corre la regresión. No sustituye ApptaScanner.exe. El archivo de probes es `Tools/Diagnostics/ScannerSecurityProbe.cs`.

El runner escribe sus resultados en el directorio indicado; usar una ruta nueva para conservar esta fotografía de auditoría. Las rutas temporales de los logs no son entregables ni archivos de endpoints reales. La auditoría termina sin correcciones funcionales aplicadas; cada hallazgo debe cerrarse con cambios y pruebas adicionales.
