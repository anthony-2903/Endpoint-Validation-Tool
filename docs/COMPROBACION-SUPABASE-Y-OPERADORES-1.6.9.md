# Comprobación programada y datos del operador - 1.6.9

El Worker ejecuta una consulta de base de datos a las 07:00, 15:00 y 23:00 de Perú.
La expresión de Cloudflare se interpreta en UTC y está incluida en ambos archivos
Wrangler: `0 4,12,20 * * *`. No depende de mantener un navegador o equipo encendido.
El horario se activa cuando se despliega el Worker con esta configuración.

La migración `20261006000300_service_health.sql` crea un registro técnico único en
`public.appta_service_health`. Solo contiene el marcador `appta-db-ready`; no almacena
usuarios, contraseñas, equipos ni resultados. RLS permite consultar ese registro
con la clave publishable. Las cuentas anónimas no pueden insertarlo ni modificarlo.
No se amplían los permisos de `appta_user_roles` ni se añaden claves privilegiadas al Worker.

`scheduled()` realiza un GET con timeout de 15 segundos y sin caché. Verifica el
marcador y registra `appta_database_health` con estado `ok` o `failed`, fecha UTC y
duración. Un fallo produce una ejecución fallida en Cloudflare. No se envían correos.
Los registros se consultan en Cloudflare > Worker > Observability; el horario en Triggers.
La comprobación genera actividad en la base de datos y comprueba disponibilidad.
No garantiza que Supabase Free nunca aplique una pausa ni reanuda proyectos ya pausados.

Al crear usuarios, el administrador debe proporcionar nombre y apellido, además de
correo, contraseña y rol. Cada nombre admite hasta 80 caracteres, con espacios normalizados.
El API valida los campos antes de crear una cuenta. El directorio muestra los nombres
y permite buscar por nombre, apellido o correo dentro de la página actual.

Los datos del operador se guardan en `app_metadata.operator_profile.first_name/last_name`,
que solo puede modificar el servicio administrativo. También se copia un perfil legible
en user_metadata para compatibilidad, pero el escritorio 1.6.9 utiliza exclusivamente
los nombres administrados para identificar al operador. Un usuario que cambie sus
metadatos editables no puede reemplazar los nombres del reporte.

El PDF muestra el nombre completo y Resultado.json conserva FirstName y LastName por
separado, además del correo y UUID. Las cuentas anteriores continúan funcionando:
si no tienen nombres administrados, el directorio indica Nombre pendiente y el PDF
Nombre no registrado. No se deducen ni se inventan nombres a partir del correo.

La tabla técnica y la actualización del API se aplicaron al proyecto vinculado.
Pasaron 16 pruebas web y 167 de escritorio, la compilación y el ensayo de despliegue.
La comprobación se ejecutó contra la base real desde el handler programado. Se probó
la creación por interfaz, los nombres en Auth/directorio, el rechazo de cambios privados
por un técnico y el PDF generado con esa identidad real y un equipo simulado. La cuenta
temporal se eliminó mediante su UUID y correo exactos. El panel se revisó a 1440, 390 y 320 px.

Verificación local del cron: `npm run preview --prefix website -- --test-scheduled`
y consultar `http://127.0.0.1:4179/__scheduled` para invocar el handler local.
Verificación de la tabla real: `node --experimental-strip-types website/scripts/check-health-live.mjs`.

Fuentes: [Cron Triggers](https://developers.cloudflare.com/workers/configuration/cron-triggers/),
[pausas de proyectos gratuitos](https://supabase.com/docs/guides/platform/free-project-pausing).
