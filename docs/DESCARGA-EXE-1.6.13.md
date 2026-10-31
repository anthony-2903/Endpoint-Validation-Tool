# Escaneo desde el EXE descargado: 1.6.13

El ejecutable de producción 1.6.12 tenía el SHA-256 esperado y coincidía con el local. El registro del 30 de octubre mostraba `No existe Baseline.json` al iniciar el escaneo. La distribución se había cambiado a un solo EXE, pero el escaneo y la revalidación aún exigían un JSON junto al ejecutable. Las pruebas anteriores del empaquetado verificaban que los bytes del baseline estuvieran integrados, sin comprobar que el programa pudiera utilizarlos sin un archivo externo.

`SecurityPolicy.ReadBaseline` unifica ahora ambos caminos:

- Sin JSON externo, lee los bytes del recurso integrado en el ejecutable.
- Con JSON externo, comprueba su SHA-256 contra ese mismo recurso. Si no coincide o no puede leerse, conserva el error.
- Tanto el escaneo completo como la revalidación usan este lector y mantienen las validaciones de reglas y contexto. No cambia el requisito de permisos de Windows ni la autenticación del operador.
- No escribe un JSON en Descargas ni modifica evidencia existente.

La versión es 1.6.13. Las reglas del baseline siguen siendo las mismas; solo cambia su versión. Se conserva la corrección de Wi-Fi de 1.6.12.

Se añadieron ocho comprobaciones de regresión: configuración integrada sin archivo externo, versión/hash/validación, ausencia de archivos creados, archivo externo idéntico, alterado, de otra versión, bloqueado y revalidación sin JSON. El total de escritorio es 234 pruebas.

`python Tools/Diagnostics/check_standalone_release.py` copia el EXE real a una carpeta temporal que no contiene ningún JSON. Un comprobador carga únicamente el lector de configuración de esa compilación, verifica el hash y las reglas, y repite la lectura para la revalidación. No abre la interfaz ni ejecuta comprobaciones contra el equipo. Se incorpora también a `prepare_release.ps1` para verificar futuras entregas antes de firmar y publicar.
