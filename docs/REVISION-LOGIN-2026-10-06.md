# Revisión del login, estructura y autorización — 6 de octubre de 2026

Nota posterior: esta revisión conserva los hallazgos previos a la implementación.
Se corrigieron la coordinación de sesión, la creación pendiente y la descarga pública;
el registro público se desactivó. El estado y las comprobaciones actuales están en
[Acceso web y administración](SUPABASE-WEB.md). MFA se aplazó por elección del propietario.

La autenticación básica funciona y las operaciones administrativas tienen controles
en el servidor. La revisión encontró problemas de coordinación de la sesión y de
consistencia en la creación de cuentas. Estos puntos deben corregirse antes de
considerar terminado el flujo. Esta revisión no modificó el código de funcionamiento.

## Estructura actual

1. `SupabaseAccount.tsx`: formulario, contraseña temporal, verificación con `getUser`,
   consulta del rol propio y redirección de administrador/técnico.
2. `supabase-browser.ts`: cliente único del SDK, tokens en memoria, renovación automática
   y timeout por petición. Recargar pierde la sesión local; es la configuración elegida.
3. `admin-api.ts`: consulta del rol propio por UUID y llamadas a la Edge Function.
4. `AdminPanel.tsx`: una segunda verificación de identidad/rol, estado de autorización
   independiente y presentación de la lista/operaciones de usuarios.
5. `appta-user-admin`: verifica el JWT mediante Supabase Auth y consulta el rol/estado
   actual antes de cada solicitud. La clave privilegiada permanece en el servidor.
6. PostgreSQL: RLS limita la lectura del rol al usuario correspondiente. Los clientes
   normales no pueden escribir roles ni ejecutar la operación administrativa de cambio.

La redirección no concede permisos: la autorización efectiva corresponde al API.
El rol de la plataforma tampoco concede privilegios administrativos de Windows.

## Hallazgos

### 1. Registro público habilitado — prioridad alta para la política de cuentas

El endpoint público de configuración de Supabase devolvió `disable_signup=false`.
Por tanto, ocultar el registro en la interfaz no impide que se creen cuentas mediante
el API de Auth. El trigger les asigna técnico activo por defecto. La confirmación de
correo está habilitada, pero no sustituye la política de creación exclusiva por un
administrador. Esto no concede por sí solo acceso al panel administrativo.

Acción: desactivar Allow new users to sign up en el proyecto remoto. La configuración
local `enable_signup=false` no aplica automáticamente ese cambio a Supabase alojado.

### 2. Sesión e interfaz descoordinadas — reproducido en navegador

Durante un inicio de sesión real desde `/admin/`, se simuló un fallo HTTP 403 en una
consulta del rol. Se reprodujo este estado:

- El botón de cuenta mostraba Iniciar sesión.
- El formulario administrativo estaba visible.
- La sesión del SDK seguía siendo válida y el API reconocía al administrador.

Las dos verificaciones de `SupabaseAccount` y `AdminPanel` avanzan por separado.
Además, el catch de signIn limpia los estados React pero no cierra la sesión del SDK
cuando falla la consulta del rol. No se demostró acceso de un técnico o de un usuario
anónimo al API: la cuenta de la prueba era un administrador auténtico.

Acción: centralizar identidad, rol, estado y operaciones de login/logout en un único
controlador compartido. Publicar un estado autenticado solo después de completar la
verificación. Limpiar la sesión pendiente cuando el login no se complete y evitar
resultados tardíos después de logout/cambio de usuario.

Referencias de código: SupabaseAccount.tsx, líneas 24-35 y 44-68;
AdminPanel.tsx, líneas 26-49.

### 3. Asignación inicial del rol no revalida al actor — modelo controlado

La operación create verifica al administrador al principio, llama a Auth Admin para
crear la cuenta y después realiza un upsert del rol. Se probó el handler con un SDK
simulado que retiraba el permiso del actor durante createUser. El handler aún devolvió
201 y asignó admin a la nueva cuenta. No se reprodujo esta carrera modificando cuentas
reales ni se alteró el servicio desplegado para la prueba.

La operación update sí revalida al actor dentro de una transacción SQL y protege al
último administrador activo. La creación debería aplicar el mismo criterio al asignar
el rol, en lugar de usar un upsert privilegiado sin esa segunda comprobación.

Acción: usar una operación transaccional de asignación que compruebe al actor actual;
mantener la cuenta nueva sin acceso hasta completar la provisión.

Referencia: supabase/functions/appta-user-admin/index.ts, líneas 65-67.

### 4. Compensación de una creación fallida sin comprobar — modelo controlado

Si falla la escritura del rol, se intenta borrar la cuenta recién creada, pero no se
comprueba el resultado de deleteUser. En un modelo con ambos fallos, el API respondió
503 y la cuenta continuó creada. El trigger actual asigna técnico activo por defecto,
por lo que la cuenta puede quedar parcialmente provisionada.

Acción: comprobar el borrado de compensación, registrar solo UUID/estado sin credenciales,
poner en cuarentena la cuenta incompleta y distinguir creación fallida de creación que
requiere recuperación. Evitar sugerir al usuario que nada se creó si existe un resultado
parcial o ambiguo.

Referencia: supabase/functions/appta-user-admin/index.ts, líneas 67-71.

### 5. Refresco de permisos y respuestas de carga incompleto

La verificación inicial del panel tiene un contador que evita restaurar permisos por
una respuesta tardía después de logout. Las recargas/paginación realizadas por load no
usan ese mismo control. Los errores de perform muestran un mensaje, pero no distinguen
un 401/403 para retirar la vista autorizada y limpiar los datos ya cargados. El widget
de cuenta tampoco actualiza el rol durante TOKEN_REFRESHED o al volver a abrirse.

El servidor sigue impidiendo operaciones nuevas sin permisos; el riesgo es conservar
una interfaz o datos anteriores en pantalla y presentar estados incorrectos.

Acción: invalidar todas las cargas con una misma versión de sesión; tratar explícitamente
401/403; revalidar permisos al recuperar el foco y antes de mostrar controles sensibles.

Referencias: AdminPanel.tsx, líneas 21-24 y 52-56;
SupabaseAccount.tsx, líneas 24-35.

## Comprobaciones favorables

- Credenciales verificadas por Supabase Auth; contraseña vaciada tras el intento.
- Redirecciones fijas por rol, sin URLs arbitrarias suministradas por el usuario.
- API sin sesión/token inválido: 401. Técnico y suplantación por metadatos: 403.
- Rol/estado consultados en la base de datos; correo y user_metadata no elevan privilegios.
- RLS y permisos de escritura/ejecución protegen la asignación de roles.
- Último administrador activo protegido por operación SQL serializada.
- Sin contraseña de prueba ni claves administrativas en las fuentes del frontend.
- Caché de tokens en memoria y respuestas administrativas con Cache-Control no-store.
- Navegación cliente conserva la sesión; acceso directo anónimo no muestra datos privados.

Las comprobaciones normales proceden de las pruebas reales previas del mismo código.
Esta revisión añadió las pruebas de errores/carreras descritas y consultó de nuevo la
configuración remota. No creó usuarios ni cambió sus roles en el proyecto remoto.

## Límites y pendientes

La descarga del ZIP sigue siendo pública. El ejecutable aún no tiene login de Supabase.
No hay recuperación de contraseña ni flujo MFA en la interfaz actual. La credencial
administrativa compartida para pruebas debe cambiarse antes de producción.
Activar MFA para administradores requiere implementar y exigir su verificación en el API.

El cierre de sesión utiliza scope local. No debe confundirse con cerrar todas las sesiones
de una persona o con una garantía de revocación instantánea de cualquier JWT emitido.

Referencias oficiales:
- https://supabase.com/docs/reference/javascript/auth-getuser
- https://supabase.com/docs/reference/javascript/auth-onauthstatechange
- https://supabase.com/docs/guides/auth/server-side/advanced-guide
- https://supabase.com/docs/guides/auth/general-configuration
- https://supabase.com/docs/guides/database/postgres/row-level-security
