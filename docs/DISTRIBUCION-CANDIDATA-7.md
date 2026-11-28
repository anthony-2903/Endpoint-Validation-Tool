# Distribución de 1.6.17-candidate.7

El manifiesto de distribución selecciona `apps/scanner/releases/ApptaScanner-1.6.17-candidate.7.exe`. La web y el Worker consumen el mismo manifiesto y entregan el mismo archivo verificado por SHA-256.

- Versión de producto: `1.6.17-candidate.7`.
- Política integrada: `1.6.16`, sin cambios de requisitos.
- SHA-256: `ce7de8d1883d58474913af0e6974e1b5bcf06d555d593c7df2701a3fea55b3d1`.
- Firma: `NotSigned`. La web identifica la descarga como candidata de pruebas sin firma corporativa.
- El EXE histórico `apps/scanner/releases/ApptaScanner.exe` se conserva intacto y su respaldo fue verificado antes de cambiar el manifiesto.

Los nombres de candidatas permitidos son archivos simples dentro de `releases`; no se aceptan rutas de carpetas, enlaces web ni recorridos de directorios. La publicación falla si el hash, nombre de descarga o política integrada no coincide.

Los respaldos utilizan el nombre canónico `ApptaScanner.exe` dentro del paquete y ajustan únicamente ese campo en la copia del manifiesto. Esto permite recuperar tanto distribuciones históricas como candidatas con las mismas herramientas.

Para actualizar el sitio se necesita compilar el frontend y desplegar el Worker autenticado en la cuenta Cloudflare correspondiente. Subir el código a GitHub no demuestra por sí solo que el sitio esté actualizado. Verificar después la versión visible y la descarga con una cuenta activa de APPTA.
