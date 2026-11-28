# Controles de seguridad y estado de activación

Se implementan los puntos 2, 3, 4, 5, 6, 7, 9, 10, 12, 16 y 18 solicitados. Este documento describe el código y las verificaciones locales; no acredita un despliegue ni una certificación de seguridad.

## Responsabilidades por área

| Área | Responsabilidad |
|---|---|
| `apps/frontend` | Presentación, sesión en memoria, actualización de permisos y generación de cabeceras del sitio estático |
| `backend/download-worker` | Autorización de cada descarga, límites de frecuencia, cabeceras en todas las respuestas y recepción mínima de reportes del navegador |
| `backend/supabase` | Autorización administrativa, validación de entradas, revocación de sesiones, historial transaccional y presupuesto de solicitudes |
| `apps/scanner/src/application` | Reglas comunes de aprobación y ejecución |
| `apps/scanner/src/infrastructure/reporting` | Publicación completa, identificada y verificable de evidencias |
| `shared/config` | Configuración pública y cabeceras generadas compartidas; sin claves administrativas |
| `tools/diagnostics` | Respaldo y preparación de recuperación de versiones |
| `.github/workflows/security.yml` | Verificaciones en cambios, solicitudes de integración y revisión semanal |

La interfaz no concede permisos. El Worker comprueba identidad y rol vigente en cada descarga. La API comprueba al administrador y las operaciones SQL vuelven a comprobarlo antes de modificar permisos. Las funciones privilegiadas siguen inaccesibles para `anon` y `authenticated`.

## Cambios por punto

| Punto | Implementación | Activación o límite |
|---|---|---|
| 2. Contraseñas | Auth local exige 12 caracteres y cambio seguro; la creación administrativa conserva mínimo 12 y máximo 72 bytes | Replicar y comprobar la política en Supabase alojado. No cambia contraseñas existentes ni impone 12 caracteres al iniciar sesión con una cuenta anterior |
| 3. Accesos | Pruebas de RLS y privilegios con PostgreSQL temporal, llamadas directas y actores distintos | Comprobar las mismas migraciones en preproducción; no se inspeccionó el estado remoto |
| 4. Desactivación | El cambio a inactivo elimina sesiones y tokens de renovación en la misma transacción; frontend revalida cada 30 segundos mientras está visible y al recuperar visibilidad/foco | Un JWT ya emitido puede existir hasta caducar; los accesos protegidos consultan el estado vigente y no se basan solo en ese JWT |
| 5. Bitácora | Tabla privada de eventos de roles y perfiles, actor, destinatario, hora del servidor, antes/después e identificador de transacción; persiste tras borrar cuentas | Nuevos eventos desde la migración. No reconstruye eventos históricos. Los cambios directos del propietario de la base pueden tener actor nulo; no se atribuyen a una persona ficticia |
| 6. Abuso | JSON máximo 16 000 bytes leído por bloques, plazo total 5 segundos; llamadas del backend con plazo; 60 solicitudes administrativas por minuto por actor; 20 descargas por minuto por usuario | El límite administrativo es compartido en PostgreSQL y usa ventanas fijas. El límite de Cloudflare es aproximado y por ubicación, no una cuota mundial estricta. Configurar por separado los límites de inicio de sesión del proveedor |
| 7. Web | CSP de producción calculada desde scripts de la compilación, integridad en scripts externos, bloqueo de objetos e incrustación, restricción de conexiones y funciones del navegador; cabeceras también en errores y descargas | Se aplica al export y al Worker. `next dev` es un entorno de desarrollo y no representa estas cabeceras. Estilos en línea se conservan por compatibilidad con la interfaz |
| 9. Identificación del EXE | Firma requiere certificado indicado, estado `Valid` y sello de tiempo; ya no se acepta `NotTrusted` para una candidata firmada | El EXE histórico 1.6.16 sigue sin firmar. Falta certificado y servidor de sello de tiempo de la organización; no se fabricó una firma ni se promovió una candidata |
| 10. Recuperación | Respaldo completo por versión y SHA-256, publicación del respaldo por renombrado y restauración en carpeta nueva sin sobrescribir la distribución | Copia local creada; CI conservará artefactos 90 días cuando el workflow esté publicado y ejecutado. Para conservación mayor, copiar a almacenamiento organizacional aprobado |
| 12. Trazabilidad | Se conservan ID de revisión, operador, equipo, versión y hash de política/EXE. Se agregan inicio/fin UTC, origen del reloj e ID de publicación | La hora del endpoint es declarada por el equipo, no constituye sello de tiempo externo |
| 16. Resultados | Un control no evaluado bloquea la aprobación incluso si está marcado opcional; estados desconocidos se convierten en no evaluados; pantalla, PDF y voz comparten la regla | Las excepciones explícitas de política siguen siendo decisiones configuradas. No se modificó el baseline sin definición de TI |
| 18. Revisión periódica | Comando local de seguridad, pruebas SQL, HTTP y escáner, compilación y validación de despliegue sin publicar; workflow semanal y por cambios | No sustituye revisión humana ni auditoría independiente. El workflow no se activa hasta estar en GitHub |

## Bitácora administrativa

La migración `backend/supabase/migrations/20261128000100_security_controls.sql` guarda eventos en `appta_private.admin_events`. No expone esta tabla al navegador ni permite que el rol de servicio borre eventos. Los eventos de rol y perfil se guardan en la transacción del cambio; si la operación falla, sus eventos se revierten con ella.

Las altas generan un evento de rol inicial y otro al asignar el acceso por el administrador verificado. Un evento inicial automático puede no tener actor; el evento de asignación conserva el administrador. No se guardan contraseñas, tokens, claves ni el contenido completo del usuario de Auth.

Consulta de revisión para el propietario de la base, desde una herramienta administrativa autorizada:

```sql
select occurred_at, actor_id, target_id, action, before_state, after_state, transaction_id
from appta_private.admin_events
order by event_id desc
limit 100;
```

No es una bitácora inmutable frente al propietario de la base. Establecer responsable, retención y exportación a un repositorio independiente si la auditoría lo requiere. Los rechazos previos a la transacción no son eventos de cambio exitoso.

## Protección web y reportes

`npm run build` genera `shared/config/browser-security-headers.json` y `apps/frontend/out/_headers` desde el mismo export. Los hashes deben regenerarse con cada compilación. El Worker importa la configuración compartida, sin importar implementación del frontend.

La CSP principal se exige. Trusted Types queda en modo de reporte para comprobar compatibilidad antes de exigirlo. El receptor `/api/security-report` limita entradas a 8 KiB y 3 segundos, aplica un presupuesto independiente y registra únicamente el nombre de la directiva. Descarta URL, muestras de scripts y datos personales. Los reportes son información no autenticada: no prueban un ataque ni deben disparar bloqueos automáticos.

No se usa un nonce fijo ni se autorizan scripts arbitrarios mediante `unsafe-inline` o `unsafe-eval`. La autorización de scripts se realiza sobre el HTML confiable que genera la compilación, antes de publicar. Revisar los reportes y los recorridos de usuario en preproducción después de cambiar componentes o dependencias.

## Validación y despliegue

Desde la raíz del repositorio:

```powershell
npm ci
npm run security:check
npm run test:scanner
python -m unittest discover -s tools/tests -p "test_*.py"
npm run build
npm run deploy:check
npm run release:snapshot
```

Las pruebas de base utilizan PostgreSQL embebido en memoria mediante PGlite y esquemas mínimos de Auth/Storage. Validan SQL real, RLS, permisos y transacciones; no validan el servicio Auth alojado, su configuración, ni carreras entre conexiones reales. Completar esas verificaciones en preproducción con cuentas de prueba.

Orden de activación del backend:

1. Guardar respaldo de la base y revisar las migraciones pendientes del proyecto destino.
2. Aplicar las migraciones en preproducción, incluida la nueva migración de controles.
3. Desplegar `appta-user-admin` después de la migración: la función rechaza operaciones si no puede comprobar el presupuesto de solicitudes.
4. Configurar y comprobar mínimo de contraseña y cambio seguro en Auth alojado. Mantener deshabilitada la inscripción pública según la política actual.
5. Compilar y desplegar el Worker con ambos bindings de límites de frecuencia. Reservar los identificadores de namespace declarados para APPTA; si ya están usados por otra aplicación de la cuenta, asignar otros iguales en ambas configuraciones del proyecto.
6. Probar cuentas técnicas, administrativas e inactivas, descargas y registro de eventos antes de activar producción.

Este trabajo no ejecuta esas operaciones remotas ni necesita credenciales de producción para las pruebas locales.

## Respaldo y recuperación

`npm run release:snapshot` conserva EXE, baseline, manifiesto, guía y sus hashes en `artifacts/scanner/release-history/<version>-<sha256>/`. Repetirlo verifica el contenido; una copia diferente produce error y no se sobrescribe. El EXE distribuido original permanece intacto.

Preparar una recuperación, indicando una copia aprobada y una carpeta nueva:

```powershell
python tools/diagnostics/restore_release.py --bundle "RUTA_DEL_RESPALDO" --destination "artifacts/scanner/recovery/revision-001"
```

La herramienta verifica todos los archivos y prepara una carpeta de revisión. No publica automáticamente esa versión. Antes de una reversión operativa, verificar procedencia del respaldo, firma según la política de la versión, pruebas en laboratorio y compatibilidad del frontend/Worker con su manifiesto. Recuperar los componentes de la misma versión desde el commit aprobado; no mezclar un EXE anterior con una política nueva.

Para una candidata firmada, ejecutar `apps/scanner/tools/prepare_release.ps1` con `-Thumbprint` y `-TimestampServer` aprobados. La clave privada permanece en el almacén de certificados, fuera del repositorio. No compilar después de firmar. Los hashes detectan diferencias respecto de una referencia confiable; no reemplazan la firma ni prueban ausencia de malware.

## Fuentes de implementación

- [Supabase: seguridad por filas y claves de servicio](https://supabase.com/docs/guides/database/postgres/row-level-security).
- [Cloudflare: cabeceras de activos y respuestas del Worker](https://developers.cloudflare.com/workers/static-assets/headers/).
- [Cloudflare: alcance y precisión de límites de frecuencia](https://developers.cloudflare.com/workers/runtime-apis/bindings/rate-limit/).
- Next.js: guía local `node_modules/next/dist/docs/01-app/02-guides/content-security-policy.md`.
- Modern Web Guidance: guía `security`, revisión instalada registrada en `apps/frontend/skills-lock.json`.

## Verificaciones de esta revisión

- `npm run security:check`: arquitectura, 0 vulnerabilidades conocidas en npm audit, TypeScript, comprobación Deno y 29 pruebas frontend/Worker/API/SQL aprobadas.
- `npm run test:scanner`: 365 pruebas aprobadas, incluidos voz, resultados no evaluados y trazabilidad UTC.
- `python -m unittest discover -s tools/tests -p "test_*.py"`: respaldo repetible, rechazo de alteraciones y recuperación en carpeta nueva aprobados.
- `npm run build`: export de producción aprobado; 16 hashes de scripts autorizados generados.
- Navegador contra el Worker local: página y formulario de acceso operativos con CSP activa; sin errores ni advertencias de consola observados en ese recorrido anónimo. No se realizó inicio de sesión con credenciales reales.
- `npm run deploy:check`: empaquetado de Worker y bindings aprobado, sin publicación remota.
- Candidata local: `artifacts/scanner/candidates/ApptaScanner-1.6.17-candidate.2.exe`, SHA-256 `b8defeb66cf48b50b1648e7c6fa00fa7fc9da7a4067f6b2e3449acc6d1638559`. Su JSON adjunto identifica los hashes de 81 archivos de entrada y su estado no promovido. Estado de firma `NotSigned`.
- Distribución histórica 1.6.16 intacta: SHA-256 `43fe8d72214f2fb3846f164417cc1467b775dc2987c871d4acbd715505652dc3`.
- No se encontraron certificados de firma de código en los almacenes personales del usuario o equipo consultados. La firma oficial y su sello de tiempo siguen pendientes.

Los resultados de npm audit representan las vulnerabilidades conocidas en las dependencias analizadas en ese momento. No certifican la seguridad del software. Tampoco se aplicaron migraciones, políticas de Auth ni despliegues en servicios remotos.
