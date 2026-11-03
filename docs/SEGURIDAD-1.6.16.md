# Refuerzos de seguridad de APPTA 1.6.16

Preparación local del 3 de noviembre de 2026. Estas mejoras conservan todas las
condiciones de aprobación de la versión 1.6.15; no habilitan MFA ni cambian permisos
de Windows o de Supabase. Su publicación es un paso independiente.

## Reglas conservadas

- `4dm0ns1t3` es un nombre de usuario, no una contraseña. Debe ser una cuenta local
  y pertenecer a Administradores; las cuentas y grupos de dominio siguen fallando.
  No se solicita ni verifica la contraseña de esa cuenta.
- `MCP-INT-TEMP` sigue admitiéndose sin cifrado. `MCP_INT_CORP` conserva su requisito
  de cifrado. No se añade un requisito de certificado, 802.1X ni perfil gestionado.
- El resto de requisitos de los siete controles permanece igual. El baseline solo
  cambia su número de versión y conserva el pin del recurso integrado.

## Conexión de autenticación

`SupabaseAuthTransport.ConfigureTls()` configura los switches de criptografía
fuerte y TLS del sistema antes de inicializar System.Net. Esto importa en esta
compilación de .NET Framework: activar SystemDefault después de que se hayan
almacenado los valores de compatibilidad puede impedir conectar. El inicio normal
y el ejecutor de pruebas usan la misma inicialización temprana.

Se usa `SecurityProtocolType.SystemDefault`. Windows elige la versión negociada
según su configuración y capacidades; no se garantiza TLS 1.3 en todos los equipos.
Se conserva la validación de certificados del sistema y no hay reintento con un
protocolo más débil. El cliente sigue limitado al origen Supabase configurado,
sin redirecciones automáticas; ya no almacena ni envía cookies.

`HttpClient.MaxResponseContentBufferSize` limita cada respuesta a 1 MiB,
incluyendo respuestas sin Content-Length. El flujo normal de contraseña,
consulta de identidad, rol y renovación se mantiene. Una respuesta excesiva o
fallida no autoriza acceso y la verificación elimina la sesión en memoria.

## Diagnósticos

`DiagnosticLog` solo escribe `Scanner.log` y `StartupErrors.log` dentro de Logs.
Usa permisos privados y comprueba enlaces y destinos antes de rotar archivos.
Cada log rota al superar 1 MiB, conservando tres archivos anteriores (`.1` a `.3`).
Las entradas tienen longitud limitada y sus caracteres de control se sustituyen
para evitar inyección de líneas. Los nuevos mensajes de error incluyen únicamente
el tipo de excepción y su código; no vuelcan mensajes, stack traces ni rutas
personales. Los eventos de evidencia guardan el ID de revisión, no su ruta completa.
La identidad del operador y del equipo sigue formando parte de la evidencia.

Un fallo de diagnóstico, por ejemplo un archivo bloqueado, no cambia el veredicto
ni impide generar evidencia. La rotación no borra PDF, Resultado.json,
Integrity.json, Auditoria.log ni reportes anteriores. No se reescriben los logs
históricos: sus contenidos permanecen hasta que la rotación los retire; un archivo
antiguo que ya superaba el límite puede conservar ese tamaño mientras sea archivo
histórico. Los logs y las ACL no protegen frente a un administrador local hostil.

## Validación

- 315 pruebas de regresión: las 290 anteriores más 25 de TLS, transporte, límites,
  sesión rechazada, privacidad, rotación, archivos bloqueados y evidencia conservada.
- La prueba de conexión consulta solo `/auth/v1/settings` con el transporte real
  y TLS del sistema. No usa contraseñas, inicia sesión ni escanea el equipo.
- La configuración pública respondió con el registro abierto desactivado. Esto
  no demuestra que las políticas RLS estén correctamente desplegadas: esa revisión
  sigue requiriendo acceso autorizado al backend y pruebas por rol.
- El EXE final carga y valida dos veces su baseline integrado sin un JSON externo.
- Las 20 pruebas web y la compilación Next de producción pasaron. El paquete
  generado contiene los mismos bytes que el EXE de escritorio y su SHA-256 coincide.

```powershell
python Endpoint-Validation-Tool-main/build.py --test --auth-settings-smoke
python Endpoint-Validation-Tool-main/build.py
python Tools/Diagnostics/check_standalone_release.py
npm test --prefix website
npm run build --prefix website
```

## MFA: siguiente etapa, todavía sin activar

MFA añade a la cuenta APPTA un segundo factor: tras correo y contraseña, el operador
introduce un código temporal generado en su aplicación autenticadora. La vinculación
inicial se realiza mediante un QR. No corresponde a la contraseña del usuario local
de Windows `4dm0ns1t3`.

Para incorporarlo se necesitan configuración y desvinculación del autenticador,
pantallas para introducir el código en web y escritorio, un procedimiento de
recuperación de acceso y comprobación de `aal2` por el servidor/RLS en las
operaciones protegidas. Mostrar un campo de código solo en la interfaz no basta.
Se recomienda comenzar con las cuentas administradoras de APPTA, probar el flujo
completo y después definir su extensión a técnicos. No se aplicó una exigencia
remota que pudiera bloquear las versiones de escritorio existentes.

Siguen pendientes la firma confiable del EXE y un registro central de evidencia
con identidad y fecha del servidor, sin edición o borrado por operadores. Ese
registro permite detectar cambios posteriores; no certifica la verdad de datos
enviados por un cliente alterado. El manifiesto de hashes local continúa sin firma.

Referencias: [TLS en .NET Framework](https://learn.microsoft.com/en-us/dotnet/framework/network-programming/tls),
[límite de respuestas HttpClient](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.maxresponsecontentbuffersize?view=netframework-4.8.1),
[MFA de Supabase](https://supabase.com/docs/guides/auth/auth-mfa),
[autenticador TOTP](https://supabase.com/docs/guides/auth/auth-mfa/totp).
