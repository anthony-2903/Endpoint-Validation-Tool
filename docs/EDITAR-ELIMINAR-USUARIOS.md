# Editar y eliminar usuarios desde APPTA

El directorio administrativo incorpora Editar y Eliminar en cada fila.
Editar permite cambiar nombre, apellido, rol y acceso activo de una cuenta existente.
El correo identifica la cuenta seleccionada y se muestra en el diálogo. Los cambios
del perfil administrado se utilizan en los próximos escaneos; los reportes anteriores
conservan los datos que tenían al generarse.

Eliminar abre una confirmación con la cuenta elegida. Cancelar no envía una eliminación.
Confirmar elimina esa cuenta de Supabase Auth, sus identidades, sesiones y registro de
rol asociado. El usuario ya no puede iniciar sesión ni verificar su sesión anterior en
APPTA. Los PDF y evidencias guardados previamente en los equipos no se eliminan.

El frontend deshabilita la eliminación de la cuenta de la sesión actual y del último
administrador activo. El servidor aplica esas restricciones independientemente de la
interfaz. Editar permite completar el nombre del último administrador, pero impide
desactivarlo o quitarle su rol. Técnicos y visitantes no pueden gestionar cuentas.

La migración `20261006000400_admin_edit_delete_users.sql` agrega operaciones SQL
ejecutables exclusivamente por service_role. El API toma al actor del usuario verificado,
sin confiar en un actor enviado por el cliente. Ambas operaciones usan el mismo bloqueo
transaccional que los cambios de rol; revalidan al administrador y conservan al menos
uno activo. La edición del perfil y los permisos es atómica. La eliminación también
se realiza dentro de una transacción, con las cascadas de las claves foráneas.
Si la cuenta es propietaria de archivos en Supabase Storage, la eliminación se bloquea
para permitir revisar esos archivos primero; la aplicación no los borra automáticamente.
Un error se devuelve sin afirmar que la cuenta se haya editado o eliminado.

Las credenciales privilegiadas permanecen en Supabase. La identidad del escáner sigue
consultándose contra el servidor y los roles siguen protegidos mediante RLS.
La comprobación programada de disponibilidad no cambia.

Validación: 20 pruebas web, TypeScript, compilación y ensayo de despliegue. El API real
comprobó ediciones, identidad actualizada, permisos de técnicos, RPC directas rechazadas,
protección de la sesión propia/último administrador y rechazo de credenciales eliminadas.
La interfaz se probó con una cuenta temporal a 1440, 900, 390 y 320 px: edición, cancelación
y confirmación de eliminación. Las pruebas retiraron solo sus propias cuentas temporales.
