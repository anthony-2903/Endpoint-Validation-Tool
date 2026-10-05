# Acceso con permisos de administrador - 1.6.7

La aplicación puede iniciarse con cualquier cuenta administradora, local o de dominio,
si el token del proceso tiene permisos administrativos. No exige un nombre de usuario
específico. Las cuentas que pertenecen al grupo Administradores pero ejecutan un proceso
sin elevación no pasan la comprobación.

El manifiesto conserva `requireAdministrator`, para que Windows gestione la autorización
UAC y solicite credenciales cuando corresponda. Se añade `StartupAccess.cs` como segunda
comprobación al inicio: consulta la identidad real de Windows y comprueba la pertenencia
administrativa efectiva mediante `WindowsPrincipal.IsInRole(Administrator)`.

`Program.Main` realiza la comprobación antes de construir la interfaz, consultar el baseline,
iniciar consultas del escáner o crear evidencia. Si faltan permisos o la comprobación
produce un error, muestra «Acceso denegado» y termina. No intenta elevarse por otra vía.
La cuenta que autorice la ejecución será la propietaria de los reportes en su LOCALAPPDATA.

La autorización de inicio y el control «Administradores locales» son funciones distintas.
Los criterios de evaluación de 1.6.6 se conservan: este cambio no define una lista de
administradores permitidos en el baseline ni modifica las cuentas o grupos del equipo.

Se actualizan a 1.6.7 el ejecutable, sus metadatos, el baseline integrado y la descarga web.
Pasaron 150 pruebas del escritorio con datos simulados, incluidas las comprobaciones de
acceso con permisos concedidos, permisos ausentes y error de consulta. No se ejecutó un
escaneo del equipo. El flujo UAC interactivo debe comprobarse con cuentas de prueba
estándar y administradoras.

También se comprobó el EXE compilado: la primera llamada del punto de entrada verifica
el acceso. Ejecutando solamente esa función, el token real de la sesión sin permisos
administrativos obtuvo acceso denegado, sin iniciar la interfaz ni escanear el equipo.
Pasaron las 6 pruebas web y la compilación estática. Los ZIP de public y out coinciden
por SHA-256 y el EXE empaquetado conserva el manifiesto requireAdministrator.
