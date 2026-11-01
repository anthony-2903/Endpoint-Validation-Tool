# Administradores locales: 1.6.15

El usuario solicitó que Administradores contenga únicamente cuentas locales de usuario y que `4dm0ns1t3` sea administrador local. No se impone un nombre al operador que inicia el programa ni se crea o modifica una cuenta de Windows.

| Estado del grupo | Resultado |
| --- | --- |
| Solo usuarios locales, incluido 4dm0ns1t3 | OK |
| Solo el usuario local 4dm0ns1t3 | OK |
| Otro usuario local adicional | OK, salvo lista permitida más restrictiva |
| Una cuenta o grupo de dominio | FALLA |
| Una cuenta de nube que no corresponde al SAM local | FALLA |
| No existe el usuario local 4dm0ns1t3 | FALLA |
| Existe, pero no pertenece directamente a Administradores | FALLA |
| Cuenta de dominio llamada 4dm0ns1t3 | FALLA; no sustituye a la cuenta local |
| Identidad sin resolver o consulta incompleta | NO EVALUADO; nunca OK |

La configuración mantiene `AllowedMembers=[]` y añade `RequireLocalAccountsOnly=true` y `RequiredLocalUsers=["4dm0ns1t3"]`. No se restringe el grupo exclusivamente a los dos nombres de la captura. Una lista `AllowedMembers` adicional, si se configura, también se aplica. El origen y la pertenencia se comprueban aunque el modo corporativo global sea opcional.

## Identificación y lectura

El grupo se localiza mediante el SID estable `S-1-5-32-544`, sin depender de que Windows lo llame Administrators o Administradores. `NetLocalGroupGetMembers` devuelve los SID y tipos de sus miembros directos. Se leen todas las páginas y se liberan los búferes nativos incluso ante errores. Un error de acceso, falta de avance o duplicación de SID durante la enumeración impide dar por completo el inventario.

Los usuarios locales se consultan mediante `Win32_UserAccount WHERE LocalAccount=True`. Un miembro solo se reconoce como usuario local si su SID coincide con uno de ese inventario. Un nombre que parezca local, o un usuario de dominio con el mismo nombre, no basta. Los grupos no sustituyen a cuentas locales de usuario. No se enumeran todos los usuarios del dominio ni se expanden los grupos de dominio.

Las cuentas locales deshabilitadas se señalan en el detalle; la regla comprueba pertenencia y origen. No añade una obligación de habilitar el Administrator integrado. El detalle y el PDF muestran las cuentas locales administradoras, las no administradoras y los miembros externos o no identificados.

## Verificación

Pasaron 290 pruebas de escritorio, incluidas 36 nuevas comprobaciones de esta política, SID, cuentas homónimas, dominios, nube, grupos, usuarios requeridos, inventario incompleto, nombres localizados, paginación y errores nativos. La consulta real de este equipo finalizó con inventario completo: nueve cuentas locales y seis miembros administrativos. La política devolvió FALLA según el estado actual; no se alteró ninguna cuenta o grupo. El escaneo completo, la evidencia histórica y las sesiones de usuario no se ejecutaron ni modificaron durante esa comprobación.

Se conserva la excepción Wi-Fi de TEMP de 1.6.14 y el funcionamiento del EXE sin JSON externo de 1.6.13.

Referencias oficiales:

- [NetLocalGroupGetMembers](https://learn.microsoft.com/en-us/windows/win32/api/lmaccess/nf-lmaccess-netlocalgroupgetmembers).
- [LOCALGROUP_MEMBERS_INFO_2 y SID_NAME_USE](https://learn.microsoft.com/en-us/windows/win32/api/lmaccess/ns-lmaccess-localgroup_members_info_2).
- [Win32_UserAccount, LocalAccount y SID](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-useraccount).
