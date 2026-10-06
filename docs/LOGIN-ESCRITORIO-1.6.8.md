# Login de escritorio e identificación del operador - 1.6.8

Este documento describe la entrega inicial 1.6.8. En 1.6.9, el nombre del PDF se toma
exclusivamente de nombre/apellido administrados en app_metadata y se ignoran los
nombres editables de user_metadata. Consulta [Cambios 1.6.9](COMPROBACION-SUPABASE-Y-OPERADORES-1.6.9.md).

El ejecutable exige primero elevación de Windows y después una cuenta activa de APPTA.
Usa el mismo proyecto Supabase y las mismas cuentas de la web. Tanto admin como
technician pueden revisar equipos; el escritorio no permite administrar usuarios.

`OperatorLoginForm` presenta correo y contraseña antes de abrir el escáner. Los campos
se vacían al finalizar el intento y al cerrar. `OperatorSession` conserva tokens solo
en memoria y renueva la sesión si es necesario. La conexión HTTPS tiene timeout y
no sigue redirecciones. Se usa exclusivamente la clave publishable, nunca claves
privilegiadas ni la conexión PostgreSQL. Los errores no exponen respuestas del servidor.

Se consulta `/auth/v1/user` y el propio registro RLS de `appta_user_roles`. Se comprueban
UUID, rol conocido y active=true al iniciar, antes de cada escaneo/revalidación y antes
de generar evidencia. Un fallo de conexión o autorización bloquea la operación y
descarta la sesión; se debe reiniciar e iniciar sesión nuevamente. No hay modo offline.
La identidad no puede cambiar durante una revisión. Cerrar sesión cierra el programa.

El escaneo completo genera un UUID de revisión. Las revalidaciones mantienen ese ID
y el operador original, mientras conservan los reportes anteriores. PDF y Resultado.json
incluyen correo, ID de cuenta, rol inicial, nombre de perfil si existe y fecha UTC de la
verificación inicial. Resumen.txt y Auditoria.log incluyen correo e IDs para correlación.
El PDF distingue estos datos de la cuenta administrativa de Windows y muestra la zona
horaria del equipo. La fecha de los controles y la última validación corresponden al
reloj del equipo. Los tokens y contraseñas no forman parte del reporte.

El nombre se toma de full_name/name del perfil Supabase y se muestra como dato de perfil;
no es una certificación del nombre legal. Si no está registrado, se indica expresamente.
El UUID y correo provienen del usuario autenticado, sin formularios para suplantar al
operador. El reporte conserva el manifiesto local de hashes; este cambio no añade una
firma digital del PDF ni sube evidencia o inventario a Supabase.

Se compiló el ejecutable 1.6.8 con su baseline integrado y se actualizó el paquete de
distribución. La web genera el ZIP junto con la compilación y valida que el ejecutable
contenga exactamente el baseline de esa versión.
La única modificación del baseline es BaselineVersion, sin alterar las reglas evaluadas.
Pasaron 166 pruebas de escritorio y el transporte de Auth se comprobó con una cuenta
real, sin ejecutar controles contra el equipo.
Las comprobaciones incluyen regresión de escritorio, login/rol inactivo/suplantación,
renovación, logout y ausencia de secretos en evidencia, conexión de Auth real sin escanear
el equipo y revisión visual del login y del PDF de muestra.

```powershell
python Endpoint-Validation-Tool-main/build.py --test
python Endpoint-Validation-Tool-main/build.py
npm run build --prefix website
```

Prueba real sin escaneo: `build.py --auth-live`, con APPTA_QA_EMAIL y APPTA_QA_PASSWORD
en variables temporales del proceso. No escribir las credenciales en código ni archivos.

Para probar manualmente: extraer el ZIP, aceptar UAC, iniciar sesión con una cuenta activa,
ejecutar el escaneo y abrir el PDF. Su correo e ID deben aparecer como operador; al
desactivar su cuenta desde la web, una nueva operación debe quedar bloqueada.

Referencia: [Supabase Auth REST](https://github.com/supabase/auth/blob/master/openapi.yaml).
