# Acceso web y administración con Supabase

El directorio permite [editar y eliminar usuarios](EDITAR-ELIMINAR-USUARIOS.md), con
confirmación de eliminación y protección de la cuenta actual y del último administrador.

La versión 1.6.9 añade nombre/apellido administrados y una comprobación automática
de base de datos desde Cloudflare. Consulta [Comprobación y operadores](COMPROBACION-SUPABASE-Y-OPERADORES-1.6.9.md).

La web utiliza Supabase Auth con correo y contraseña. El visitante puede consultar
la información y la guía. Para descargar el ZIP y su SHA-256 necesita una cuenta activa.
El rol `technician` permite descargar; `admin` permite además crear cuentas, asignar
roles y activar o desactivar usuarios en `/admin/`.

## Sesión y navegación

`components/SessionProvider.tsx` coordina una sola sesión para cuenta, panel y descarga.
Verifica la identidad con `auth.getUser()` y consulta el rol por UUID antes de publicar
el estado autenticado. El login redirige al administrador a `/admin/` y al técnico a `/`.
El correo y los metadatos editables por el usuario no conceden permisos.

El cliente se crea solo en el navegador. Los tokens permanecen en memoria:
`persistSession=false`, renovación automática y sesiones desde URL deshabilitadas.
Recargar exige iniciar sesión de nuevo. Cerrar sesión o fallar la verificación descarta
el cliente local y limpia los datos privados. Las respuestas anteriores a un cambio de
sesión no pueden volver a mostrar el directorio ni iniciar una descarga.

Mi cuenta permite cambiar la contraseña propia. Los campos se vacían al terminar.
Las cuentas creadas desde el panel requieren al menos 12 caracteres y hasta 72 bytes
UTF-8. Se mantiene contraseña y roles protegidos: MFA está aplazado por elección del
propietario. El ejecutable Windows 1.6.8 también utiliza estas cuentas; consulta
[Login de escritorio y operador del reporte](LOGIN-ESCRITORIO-1.6.8.md).

## Autorización en el servidor

La Edge Function `appta-user-admin` valida el JWT con Supabase Auth y comprueba el rol
activo en cada solicitud. Permite listar por páginas, crear y actualizar rol/estado.
Las claves privilegiadas se leen del entorno privado de Supabase, nunca del frontend.
`verify_jwt=false` desactiva el filtro heredado; el handler sigue rechazando solicitudes
anónimas o con tokens inválidos. Las respuestas usan `no-store`.

Las migraciones protegen `public.appta_user_roles` mediante RLS: el cliente lee su
propio rol y no lo modifica. La operación SQL administrativa solo acepta `service_role`,
revalida al administrador dentro de la transacción y serializa los cambios para impedir
eliminar el último administrador activo.

La creación comienza con una cuenta inactiva marcada como pendiente en metadatos
privados. La operación SQL concede el rol y activa la cuenta después de revalidar al
actor. Si falla, se intenta retirar únicamente la cuenta recién creada. Si no se puede
completar la compensación, el panel informa del estado pendiente; la cuenta inactiva
no puede descargar. El administrador puede resolverla desde el directorio.
Las cuentas se confirman mediante Auth Admin API; no se envían invitaciones ni correos.

## Descargas protegidas en Cloudflare

`website/worker/index.ts` valida identidad y rol activo antes de servir el paquete desde
el binding `ASSETS`. Protege `/api/download`, las rutas directas de ZIP y SHA-256 y los
alias codificados. `run_worker_first=true` en ambas configuraciones Wrangler obliga a
pasar por el Worker. La guía permanece pública.

La descarga usa el token en la cabecera Authorization, nunca en la URL, y devuelve
`Cache-Control: private, no-store`. Una cuenta desactivada se rechaza incluso si aún
conserva un token de Auth. Este estado restringe APPTA; otras tablas necesitan sus
propias políticas RLS. Un archivo ya descargado no puede revocarse desde la web.

Se requiere desplegar el Worker y sus assets juntos. Servir solamente `out` con un
servidor estático o Cloudflare Pages omite estos controles de descarga.

## Estado remoto y publicación

Proyecto: `fgfmmoagkvipodhenksb`. `lib/supabase-config.ts` contiene únicamente URL y
clave publishable públicas. No requiere la conexión PostgreSQL ni su contraseña.
La CLI está vinculada; sus credenciales y archivos temporales están excluidos de Git.

Se aplicaron las operaciones SQL de control de roles y creación pendiente, se desplegó
la Edge Function y se verificó que `admin@prueba.com` tiene rol admin activo. El registro
público de Auth está desactivado, confirmado mediante `/auth/v1/settings`.
El ajuste remoto utilizó una configuración mínima con solo `auth.enable_signup=false`;
las demás propiedades se conservaron. No se reinició la base de datos.

Para futuros correos de recuperación, configura Site URL como
`https://endpoint-validation-tool.anthony-janampa.workers.dev/` y autoriza solamente las
URLs de retorno que utilice ese flujo. La recuperación por correo no está implementada.
Los cambios de frontend y Worker siguen locales hasta publicar la rama conectada a Cloudflare.

## Desarrollo y comprobación

Desde la raíz:

```powershell
npm ci --prefix website
npm run build --prefix website
npm run preview --prefix website
```

Abre `http://127.0.0.1:4179/`. Esta vista previa ejecuta el Worker y protege el ZIP.
Detén la vista previa antes de recompilar en Windows para liberar `out`.
`npm run dev --prefix website` sirve Next en 3000 para editar la interfaz; no ejecuta
la API de descarga del Worker. Para verificar todo el flujo utiliza la vista previa.

Pasaron 12 pruebas, TypeScript, compilación Next y Wrangler con `--dry-run`.
Las pruebas incluyen rutas anónimas/codificadas, roles activos/inactivos y fallos durante
la creación. El API real comprobó rechazo de tokens falsos, técnicos, metadatos/actor
suplantados, escritura SQL directa y cambios del último administrador.

En navegador se verificaron creación, roles, desactivación, redirección, login fallido
sin sesión residual y logout. El ZIP descargado por un técnico coincidió con el hash del
paquete. Se revisó el panel a 1440, 390 y 320 px. Las cuentas temporales de prueba se
eliminaron por UUID y correo exactos.

Pruebas reales: `npm run test:admin:live --prefix website`, con `APPTA_QA_EMAIL` y
`APPTA_QA_PASSWORD` en variables del proceso. Requieren CLI autenticada y un admin,
crean y eliminan una cuenta temporal; las pruebas normales no modifican cuentas remotas.

Referencias: [Supabase Auth](https://supabase.com/docs/reference/javascript/auth-signinwithpassword),
[claves API](https://supabase.com/docs/guides/getting-started/api-keys),
[Cloudflare ASSETS](https://developers.cloudflare.com/workers/static-assets/binding/).
