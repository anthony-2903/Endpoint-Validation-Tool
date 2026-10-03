# Comparación de versiones — 3 de octubre de 2026

Repositorio local: `C:\Users\aajanampa\Documents\GitHub\Endpoint-Validation-Tool`.
Referencia actual revisada: `1b4d39e`. Versión que el usuario confirma funcional:
`362811c379c237f04e89f75240a0b4fa4f198a80`.

## Hallazgos comprobados

- Los hashes de ambos ejecutables almacenados en Git coinciden con los aportados por el usuario. Se leyeron como bytes en memoria, sin escribir ni ejecutar los binarios.
- Anterior: 5.574.144 bytes; SHA-256 `89fa9392c1c3c23013b89fca72b21e7d4f08a31fa571095794c805b52aa0dc97`.
- Actual: 5.829.632 bytes; SHA-256 `80ac4d364f2c9290106303c011776aa92563609aa020cf042657f59b4f0988c0`.
- Ambos carecen de tabla de certificados PE (no contienen firma Authenticode integrada). Esto no identifica la causa de la detección ni comprueba firmas por catálogo.
- El cambio de escritorio introduce el nombre APPTA, una cabecera con logos y textos de marca en el PDF y las evidencias. La compilación agrega Indra.png y Chalco.png como recursos y cambia el nombre de salida.
- El código de consultas de los siete controles no cambia entre las referencias. Tampoco cambia el manifiesto que solicita privilegios de administrador. El fallback a `manage-bde.exe` ya existía.
- Un hash distinto demuestra que son binarios distintos; no demuestra que los logos, el nombre o alguna consulta causen la detección. No se ha probado correspondencia completa entre cada binario y su código fuente mediante recompilación.
- `git status` muestra `D APPTA.exe`: el archivo sigue en el commit actual, pero falta en el disco. No se ha registrado una eliminación en Git.
- La consulta del registro Application de Windows entre 10:35 y 11:05 no devolvió eventos de CrowdStrike/Falcon o APPTA. Esa ausencia no descarta registros en otros canales o en Falcon.

## Validación efectuada

`python Tools\Diagnostics\compare_release_binaries.py` compara tamaño,
hash, encabezados PE, tabla de certificados y secciones. No requiere dependencias externas.
Es análisis estático: no es un escaneo real ni una prueba con resultados simulados.
No se ejecutó el scanner, no se recompiló ni restauró ningún ejecutable, no se alteró
Evidence ni se inició el servidor web. La web y su checklist conservan su código.

## Corrección pendiente de evidencia

No hay todavía una causa demostrada que permita afirmar una corrección del bloqueo.
Hace falta el nombre/ID de detección, la regla, el proceso padre, la línea de comando y
la actividad registrada en los incidentes de 10:43 y 10:52 (hora de Lima). Si la alerta
es previa a la ejecución, debe investigarse el artefacto; si es de comportamiento,
debe relacionarse con la llamada concreta. Una firma válida y metadatos de versión
son mejoras de distribución, pero no garantizan aceptación por CrowdStrike.

Cambiar el nombre para intentar superar la cuarentena no resuelve la causa. Se mantiene
APPTA y no se generan variantes renombradas. No se deshabilitan protecciones ni se
agregan exclusiones. No se publicó una descarga nueva ni se modificó el repositorio remoto.
