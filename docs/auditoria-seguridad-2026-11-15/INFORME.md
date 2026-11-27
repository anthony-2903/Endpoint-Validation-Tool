# Revisión de seguridad de APPTA 1.6.16

Fecha: 15 de noviembre de 2026, Perú.
Código revisado: `7e8347f7f583b4ceab69313c70609349da3adc63`.
SHA-256 del EXE existente: `43fe8d72214f2fb3846f164417cc1467b775dc2987c871d4acbd715505652dc3`.

APPTA tiene controles de acceso y pruebas útiles, pero conviene corregir dependencias, garantías del resultado y trazabilidad antes de solicitar autorización operativa. Esta revisión identifica defectos de lógica, limitaciones de diseño y verificaciones pendientes; no demuestra una intrusión ni certifica ausencia de vulnerabilidades.

## Alcance y método

Se revisaron las superficies de escritorio C# y APIs nativas, autenticación, permisos y migraciones Supabase, función administrativa, portal y Worker, generación de reportes, compilación, firma y empaquetado. Se ejecutaron regresiones de escritorio y web, TypeScript, compilación web, auditoría de dependencias y búsqueda de patrones de secretos en texto histórico accesible de Git. Se hicieron cinco consultas públicas GET de bajo impacto, sin iniciar sesión ni modificar servicios.

No se ejecutó el escaneo real del equipo, no se alteraron cuentas, registro, cifrado o redes y no se publicaron cambios. No se modificó código funcional, configuración de producción, dependencias ni baseline. La compilación web y sus pruebas regeneraron archivos locales excluidos de Git.

No se dispuso de una sesión administrativa de Supabase, laboratorio de Cortex, PKI o base de datos de pruebas. No se ejecutaron CodeQL, Semgrep ni un detector de secretos por entropía. La revisión estática y las búsquedas no equivalen a esos análisis ni a una prueba de penetración. El EXE existente no fue recompilado para sustituirlo; las regresiones compilaron las fuentes en un ejecutable temporal.

## Resultados comprobados

| Comprobación | Resultado | Límite |
| --- | --- | --- |
| `build.py --test` | 315 comprobaciones satisfactorias; salida 0 | Datos simulados y pruebas locales; no demuestra salud de consolas |
| `npm test --prefix website` | 20 pruebas satisfactorias | Worker y operaciones administrativas usan dobles de prueba |
| `npm run typecheck --prefix website` | Satisfactorio | Comprobación estática de tipos |
| `npm run build --prefix website` | Satisfactorio; Next 16.3.8, exportación estática | No se desplegó ni demuestra lo que sirve producción |
| `npm audit --prefix website --json` | 5 paquetes afectados: 1 crítico y 4 altos | Conteo por paquete, con dependencias transitivas; no son cinco explotaciones demostradas |
| Authenticode del EXE | `NotSigned` | No se modificó el archivo |
| Patrones de secretos en Git | 35 commits, 355 blobs de texto únicos; cero coincidencias | Patrones de claves privadas, tokens GitHub, identificadores AWS, claves secretas Supabase y JWT service_role; no detecta todos los secretos posibles |
| REST de roles con clave pública y sin usuario | HTTP 401 | No verifica aislamiento entre dos usuarios autenticados |
| Configuración pública de Auth | HTTP 200, `disable_signup=true` | No informa política completa de contraseñas ni demuestra MFA obligatorio |
| Portal y dos rutas de descarga anónimas | HTTP 403 desde este entorno | Puede intervenir el perímetro; no atribuir el rechazo al Worker ni validar sus cabeceras con esta respuesta |

La clave `sb_publishable_…` del cliente es configuración pública y no se clasificó como secreto. El servicio administrativo obtiene la clave privilegiada de variables del servidor.

## Hallazgos y correcciones

La prioridad indica el orden de trabajo para este proyecto. La severidad de un aviso de una dependencia se distingue del riesgo demostrado en el despliegue de APPTA.

### SEC01 Dependencias con avisos publicados

**Estado posterior: corregido y verificado localmente el 15 de noviembre de 2026.** Se fijaron Next 16.4.6 y Wrangler 4.162.0. El lockfile resuelve Sharp 0.35.5 y Undici 7.30.1; se eliminó la copia antigua de Sharp de Miniflare. `npm ci`, las 20 pruebas web, TypeScript, compilación estática y `wrangler deploy --dry-run` terminaron correctamente. `npm-audit-despues.json` registra cero vulnerabilidades conocidas, incluyendo dependencias de desarrollo. No se publicó la actualización; las observaciones siguientes conservan el diagnóstico inicial y `npm-audit.json` su evidencia anterior. Esta corrección no cierra los demás hallazgos.

**Prioridad P1. Confirmado por npm audit; explotación de APPTA no demostrada.**

El lockfile fija Next 16.3.8 y Wrangler 4.147.0. La auditoría informa Next crítico y cuatro paquetes altos: Wrangler, Miniflare, Sharp y Undici. Los transitivos de desarrollo no forman automáticamente parte del navegador ni del runtime de Cloudflare.

La web usa `output: "export"` e imágenes sin optimización; no se encontró un servidor Next de producción, Server Actions o funciones `use cache` en la aplicación. Esto limita la exposición a los avisos de Next observados, pero no justifica conservar dependencias afectadas. El servidor de desarrollo y la cadena de herramientas tienen una exposición distinta.

**Cambio:** actualizar Next a una versión corregida compatible, como mínimo 16.4.1 para estos avisos, y Wrangler a una versión que elimine los transitivos afectados; npm propone 4.162.0. Regenerar el lockfile, revisar el diff y ejecutar instalación limpia, auditoría, pruebas, tipos, build y despliegue de prueba. No usar `audit fix --force` sin revisar cambios.

**Cierre:** documentar los avisos restantes y su aplicabilidad, sin confundir compilación exitosa con dependencias seguras. Evidencia: `website/package-lock.json:2978`, `website/package-lock.json:3332`, `npm-audit.json`.

### SEC02 El resultado de entrega excede los requisitos definidos

**Prioridad P1. Riesgo de conformidad confirmado por configuración y código.**

El baseline mantiene mínimos de Windows y versiones vacíos, `RequireCorporateStandard=false`, catálogo local sin frescura exigida y una excepción de Wi-Fi sin cifrado. `ScanWorkflow.IsReady` aprueba si todos los controles críticos devuelven OK y la interfaz/reporte lo denominan APTO PARA ENTREGA. Puede existir conformidad con esa configuración sin una política corporativa aprobada. Esto es una limitación del alcance del veredicto, no un acceso remoto demostrado.

**Cambio inmediato sin TI:** identificar el resultado como cumplimiento de los criterios configurados y mostrar qué criterios no están definidos. Separar inventario, validación técnica y autorización de entrega. No inventar mínimos ni retirar excepciones operativas sin acordar su finalidad.

**Cierre:** una política incompleta no puede generar una afirmación de aprobación corporativa. Evidencia: `Endpoint-Validation-Tool-main/Baseline.json:247`, `src/ScanWorkflow.cs:21`, `src/EndpointReadinessScanner.cs:777` y `:1361` dentro del proyecto de escritorio.

### SEC03 El registro puede aparentar una instalación inexistente

**Prioridad P1. Debilidad de validación confirmada por lectura de código; no se escribieron entradas de prueba en el equipo.**

`Installed()` incorpora DisplayName, DisplayVersion e InstallLocation de HKLM y HKCU. `CheckSoftware()` acepta coincidencia de nombre y versión, sin verificar la existencia de un paquete o binario. HKCU es modificable por el usuario del perfil; bajo elevación con otra cuenta, además se consulta el perfil de esa cuenta y no necesariamente el destinatario. La detección de agentes también usa entradas HKCU; en agentes con servicio, ese requisito adicional reduce pero no elimina la limitación de identidad e instalación.

Un dato de registro coincidente puede ser suficiente para declarar software instalado. Las lecturas fallidas de software base se silencian, lo que también puede producir diagnósticos incorrectos. Una entrada válida encontrada no prueba que la aplicación funcione.

**Cambio:** reutilizar un inventario con origen, perfil y errores; definir por producto evidencia de paquete MSI/MSIX o binario esperado y versión. Validar ruta local y editor cuando corresponda. No ejecutar UninstallString ni otras rutas arbitrarias del registro. Una lectura incompleta relevante debe quedar NO EVALUADO.

**Cierre:** pruebas con inventarios simulados y después laboratorio: entrada falsa, ruta inexistente, perfil distinto y lectura denegada no pueden acreditar instalación funcional. Evidencia: `src/EndpointReadinessScanner.cs:1132`, `:1162`, `:1170`; `src/AgentInspection.cs:129`.

### SEC04 Administración sin segundo factor obligatorio

**Prioridad P1. Ausencia de control en la aplicación confirmada; configuración remota completa pendiente.**

La función administrativa comprueba identidad y rol activo, pero no exige AAL2 ni desafío MFA. Las RPC reciben al actor desde un servidor con service_role y no verifican un segundo factor. El cliente web y el de escritorio implementan correo/contraseña. El archivo local tiene TOTP deshabilitado. Comprometer la contraseña o sesión de un administrador permitiría usar las funciones que ese rol ya tiene autorizadas.

**Cambio:** implementar inscripción, desafío, recuperación y verificación de MFA para administradores. Hacer cumplir AAL2 en el servidor antes de las acciones privilegiadas, validando la identidad y las propiedades del token con mecanismos verificados. No confiar en decodificar un JWT sin validar su autenticidad. Una política RLS aislada no limita por sí sola al cliente service_role usado por esta función.

**Cierre:** un administrador con sesión AAL1 recibe rechazo aun invocando directamente el API; con AAL2 puede operar. Preparar compatibilidad y recuperación antes de exigirlo en producción. Evidencia: `supabase/functions/appta-user-admin/index.ts:26`, `:33`; `supabase/config.toml:303`.

### SEC05 Evidencia local modificable y sin recepción central

**Prioridad P1 si el reporte se utiliza como acta; limitación de confianza confirmada.**

Las ACL limitan acceso a otros usuarios, pero el operador que escribe conserva control de los archivos. `Integrity.json` contiene hashes y no una firma; quien altera todo el conjunto puede recalcularlos. La hora procede del equipo. No se encontró envío a un registro central de validaciones.

**Cambio previo a integración:** documentar esta limitación y conservar PDF, JSON y manifiesto en un ticket/repositorio con historial y permisos. Posteriormente implementar recepción autenticada, fecha del servidor, identificación de versión, retención y restricciones de edición. No colocar service_role en el EXE. Una copia central tampoco garantiza que un cliente manipulado midió correctamente el equipo.

**Cierre:** una modificación posterior a recepción se detecta frente a la copia custodiada y el reporte diferencia evidencia local de recepción confirmada. Evidencia: `src/EvidenceStore.cs:21`, `:40`; `src/EndpointReadinessScanner.cs:1351`.

### SEC06 El EXE distribuido no tiene firma Authenticode

**Prioridad P1 para distribución corporativa; estado confirmado.**

El EXE revisado devuelve NotSigned. Un SHA-256 identifica los bytes si se obtiene por un canal confiable, pero no identifica por sí mismo al editor. El empaquetador comprueba MZ y presencia de los bytes del baseline; eso no demuestra que el EXE provenga de las fuentes revisadas ni que sea seguro.

**Cambio:** preparar construcción controlada, versión candidata, hash y manifiesto de release; TI decidirá certificado y custodia. Firmar después de compilar y antes de empaquetar. Verificar la firma esperada, el hash final y el archivo servido. No almacenar claves privadas en el repositorio.

**Cierre:** artefacto aprobado inequívoco y decisión registrada sobre firma/confianza. La firma no garantiza aceptación por Cortex. Evidencia: comprobación Authenticode, `website/scripts/package-release.mjs:16`, `Tools/sign_release.ps1` del escritorio.

### SEC07 Cambios administrativos sin bitácora propia de la aplicación

**Prioridad P2. Brecha de trazabilidad confirmada en el código entregado.**

Las RPC actualizan roles, perfiles y eliminan usuarios, pero no insertan un evento de auditoría con actor, objetivo, cambios y fecha. La función solo registra explícitamente una recuperación fallida. Pueden existir logs de Supabase o del proveedor; su cobertura y retención no se comprobaron.

**Cambio:** registrar cambios exitosos en una tabla de auditoría en la misma transacción, con actor, objetivo, valores anteriores/nuevos, ID de solicitud y hora del servidor. Guardar intentos rechazados en un canal de servidor apropiado. No guardar contraseñas ni tokens; restringir consulta y borrado.

**Cierre:** cada alta, baja y cambio de rol tiene un evento rastreable incluso tras eliminar la cuenta objetivo. Evidencia: migraciones `20261006000100_admin_role_changes.sql`, `20261006000400_admin_edit_delete_users.sql` y función administrativa.

### SEC08 Política de contraseñas local inconsistente

**Prioridad P2. Confirmado en configuración local; aceptación remota no probada.**

El formulario exige 12 caracteres y la creación administrativa lo valida en servidor. Sin embargo, `supabase/config.toml` define mínimo 6 y `secure_password_change=false`. El cambio de contraseña usa directamente Auth; minLength en HTML no impide una solicitud directa. No se intentó cambiar una contraseña real ni se conoce el valor efectivo remoto.

**Cambio:** alinear la política de Auth con el mínimo documentado, proteger cambios con reautenticación y validar límites coherentes en cliente y servidor. Aplicar primero en laboratorio y verificar los ajustes remotos sin bloquear cuentas existentes.

**Cierre:** Auth rechaza una contraseña inferior al mínimo en una petición directa con cuenta de pruebas, y el cambio exige la verificación prevista. Evidencia: `supabase/config.toml:183`, `:229`; `website/components/SupabaseAccount.tsx:44`.

### SEC09 Toda la interfaz se ejecuta con administrador

**Prioridad P2. Superficie de privilegios confirmada; escalación explotable no demostrada.**

El manifiesto exige administrador antes del login. La interfaz, red, manejo de credenciales y generación de PDF comparten el proceso privilegiado. Existen mitigaciones útiles, como DLL nativas limitadas a System32 y apertura de reportes mediante el escritorio sin elevación, pero no separan las demás funciones.

**Cambio:** identificar consultas que realmente requieren elevación y diseñar un helper con operaciones permitidas y parámetros acotados. Autenticar al solicitante, proteger IPC, limitar vida útil y evitar comandos o rutas arbitrarias. Mientras tanto conservar UAC y documentar el privilegio; retirarlo sin rediseñar puede romper comprobaciones.

**Cierre:** interfaz y autenticación funcionan sin elevación y el helper rechaza operaciones fuera de su contrato. Evidencia: `src/EndpointReadinessScanner.manifest:6`, `src/StartupAccess.cs`, `src/DesktopLauncher.cs`.

### SEC10 Cabeceras web incompletas en el repositorio

**Prioridad P2. Configuración confirmada; cabeceras reales no verificadas por el rechazo del perímetro.**

`website/public/_headers` incluye nosniff, Referrer-Policy y X-Frame-Options para recursos estáticos, pero no CSP ni Permissions-Policy. Las respuestas JSON creadas por el Worker tienen un tratamiento diferente a ASSETS; las reglas de `_headers` no deben asumirse aplicadas a respuestas generadas por código. No se encontró inyección XSS explotable; faltar CSP es una carencia de defensa adicional.

**Cambio:** diseñar CSP compatible con la exportación Next, usando hashes para los scripts integrados cuando corresponda; comenzar con Report-Only y probar login, administración y descarga. Restringir base-uri, object-src y frame-ancestors, y permitir solo destinos necesarios de Supabase. Aplicar cabeceras comunes también a respuestas del Worker. Revisar Permissions-Policy y HTTPS/HSTS según el dominio administrado.

**Cierre:** comprobar cabeceras en un entorno accesible y verificar los flujos sin recurrir a permisos excesivos para eliminar errores de CSP. Evidencia: `website/public/_headers`, `website/worker/index.ts:66`. Referencia Cloudflare al final.

### SEC11 El límite del cuerpo administrativo se aplica después de leerlo

**Prioridad P2. Debilidad de límites confirmada; agotamiento real no probado.**

La función ejecuta `await request.text()` y después comprueba 16000 caracteres. Un administrador autenticado puede obligar a almacenar un cuerpo mayor antes de su rechazo, sujeto a los límites externos de la plataforma. Además, caracteres y bytes no son la misma unidad. No se encontró una cuota propia por actor para operaciones costosas; los límites del proveedor no se comprobaron.

**Cambio:** lectura incremental con límite de bytes y cancelación al superarlo, comprobación temprana de Content-Length cuando exista sin confiar exclusivamente en ella, tipo de contenido y cuotas apropiadas por actor. Evaluar también un límite de respuestas JSON en el Worker.

**Cierre:** solicitud grande con y sin Content-Length termina en 413 antes de consumir el cuerpo completo y sin operación administrativa. Evidencia: `supabase/functions/appta-user-admin/index.ts:35`.

### SEC12 BitLocker excluye unidades no listas del conjunto evaluado

**Prioridad P2. Omisión de alcance confirmada por código; impacto en un volumen bloqueado pendiente de laboratorio.**

`CheckBitLocker` construye la lista con `DriveType.Fixed && IsReady` y omite volúmenes que no están en ella. Por tanto, no acredita todas las unidades fijas existentes, por ejemplo una unidad adicional no lista; tampoco los volúmenes sin letra. Si la política requiere todos los volúmenes de datos, esta selección resulta insuficiente. No se bloquearon unidades reales para probarlo.

**Cambio:** definir alcance explícito (SO, datos o todos), enumerar identificadores de volúmenes y registrar exclusiones. Una unidad incluida en la política cuyo estado no puede consultarse debe impedir la aprobación de ese requisito.

**Cierre:** prueba de laboratorio con unidad adicional bloqueada/no lista y volumen sin letra, con el resultado esperado según política. Evidencia: `src/EndpointReadinessScanner.cs:1057` y `:1064`.

### SEC13 Modo estricto no exige mínimos del software base

**Prioridad P2. Inconsistencia de lógica confirmada por código.**

`CheckSoftware` solo compara versiones cuando MinimumVersion tiene un valor. No consulta RequireCorporateStandard. En cambio, la evaluación de agentes sí lo consulta y devuelve NO EVALUADO cuando falta un mínimo de un agente requerido. Activar el modo estricto no basta para cerrar todos los criterios del software base.

**Cambio:** representar por requisito si la versión mínima es obligatoria, no aplica o está pendiente. Validar la integridad de la política antes de escanear y evitar que un criterio pendiente se trate como satisfecho. Puede prepararse esta lógica sin inventar las versiones que TI elegirá.

**Cierre:** con política estricta y mínimo requerido sin definir, software base no puede dar OK; una excepción explícita debe quedar visible. Evidencia: `src/EndpointReadinessScanner.cs:1149`; `src/SecurityPolicy.cs:152`.

## Fortalezas observadas

- La autenticación consulta identidad real y rol activo; no confía en permisos enviados por el formulario. El escritorio vuelve a verificar antes de generar evidencia.
- Las migraciones restringen escritura de roles a service_role, limitan lectura al propio usuario y revocan acceso cliente a RPC administrativas. Las funciones SECURITY DEFINER fijan search_path vacío.
- Las mutaciones administrativas serializan cambios y protegen al último administrador activo. El alta queda inactiva hasta asignar permisos.
- Las descargas comprueban autorización en servidor y las dos configuraciones hacen pasar recursos por el Worker. Hay pruebas de rutas directas y codificadas.
- Baseline externo alterado se rechaza; errores, tiempos agotados y estados desconocidos generalmente impiden aprobar controles críticos. La revalidación hace una revisión completa antes de aprobar.
- TLS del escritorio conserva validación de certificados, origen fijo, sin redirecciones ni cookies y con respuesta limitada a 1 MiB. Las sesiones web no se persisten en localStorage.
- Las consultas de escritorio revisadas usan APIs de Windows y no ejecutan instrucciones del registro. El PDF escapa caracteres de su formato y los diagnósticos limitan datos y tamaño.

Estas fortalezas se basan en fuentes y pruebas locales. Las migraciones versionadas no demuestran su despliegue efectivo en producción.

## Trabajo que puede hacerse antes de contactar a TI

1. Corregir SEC01, conservar auditoría antes/después y repetir instalación limpia, pruebas, tipos y build. Verificar además Deno y sus dependencias; npm audit no cubre la función remota.
2. Preparar cambios de SEC02 y SEC13 para que el resultado indique alcance y criterios pendientes, sin imponer políticas inventadas.
3. Endurecer detección de software con pruebas para entradas falsas, perfil incorrecto, instalaciones por usuario e inventario incompleto (SEC03).
4. Implementar y probar bitácora administrativa, límites de solicitudes y cabeceras en laboratorio (SEC07, SEC10 y SEC11).
5. Preparar configuración y flujos de contraseña/MFA en laboratorio (SEC04 y SEC08), sin cambiar la exigencia remota hasta verificar recuperación y compatibilidad.
6. Preparar expediente de release, instrucciones de compilación y limitaciones del reporte (SEC05 y SEC06). Corregir versión fija 1.6.11 del instalador frente a 1.6.16 del EXE y automatizar su coherencia.
7. Diseñar alcance de BitLocker y separación de privilegios (SEC09 y SEC12), estimando el trabajo que requiera decisiones corporativas.

## Verificaciones pendientes para una auditoría formal

- Ejecutar todas las migraciones en una base de pruebas y demostrar RLS con dos técnicos, administrador, usuario inactivo y sesión sin MFA. Las pruebas actuales simulan el SDK y no prueban permisos PostgreSQL efectivos ni condiciones de carrera reales.
- Revisar en el proyecto remoto políticas de Auth, recuperación, MFA, cuotas, retención de logs, backups, destinos de red y propietario del servicio. El TOML es configuración local, no una exportación de producción.
- Probar HTTP y rutas codificadas contra una implementación real del Worker; las respuestas 403 observadas no identifican la capa que respondió.
- Revisar con SOC la muestra exacta de Cortex y la candidata final. No inferir que una alerta de otra versión desaparece por actualizar dependencias del portal.
- Ejecutar un analizador estático compatible y un detector de secretos especializado con reglas revisadas; ampliar análisis a binarios, refs no accesibles y configuración de infraestructura autorizada.
- Construir en máquina limpia con versiones fijadas de herramientas, inventario de componentes y licencias. No exigir igualdad binaria hasta configurar compilación reproducible. Añadir CI con permisos mínimos para pruebas, tipos, dependencias y comprobación de paquetes.
- Hacer comparación independiente con N2 y comprobar salud/reportes de agentes en sus consolas. Un servicio Running no demuestra comunicación reciente ni aplicación de política.
- Probar manipulaciones de enlaces y carreras de archivos en el contexto real de Windows. Las comprobaciones de reparse points y ACL son mitigaciones; esta revisión no demuestra ausencia de carreras entre comprobación y escritura.

## Evidencias y referencias

- `npm-audit.json`: salida completa de la consulta npm audit realizada durante esta revisión; sus paquetes transitivos no deben sumarse como ataques independientes.
- `secret-pattern-scan.json`: alcance y resultado sanitizado del análisis de patrones en el historial accesible. No contiene valores de secretos.
- `public-readonly-checks.json`: estados de cinco consultas GET públicas; no contiene tokens de sesión ni datos de operadores.
- [Aviso del mantenedor Next sobre use cache](https://github.com/vercel/next.js/security/advisories/GHSA-673q-mjm6-r5xr): condiciones de afectación y corrección 16.4.1.
- [Aviso Next sobre optimización de imágenes](https://github.com/advisories/GHSA-2464-fhr4-w9xw): afectación de la biblioteca de imágenes y versiones corregidas.
- [Aviso del mantenedor Undici](https://github.com/nodejs/undici/security/advisories/GHSA-2m5v-pch6-74hx): afectación condicionada a opciones TLS concretas; no se demostró ese uso en APPTA.
- [Cloudflare sobre cabeceras de recursos estáticos](https://developers.cloudflare.com/workers/static-assets/headers/): alcance de `_headers` y diferencias con respuestas generadas por Worker.

Los avisos y versiones se consultaron el 15 de noviembre de 2026. El informe no cambia su estado a corregido hasta implementar y verificar cada acción.
