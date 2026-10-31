# Red temporal sin cifrado: 1.6.14

El usuario confirmó que `MCP-INT-TEMP` debe aceptarse incluso cuando Windows informa que no tiene cifrado. La versión anterior detectaba correctamente esa conexión y fallaba porque `RequireSecurity=true` se aplicaba a todas las redes aceptadas.

| Conexión activa | Cifrado | Resultado de Wi-Fi |
| --- | --- | --- |
| MCP_INT_CORP | Habilitado | OK |
| MCP_INT_CORP | Deshabilitado | FALLA |
| MCP_INT_CORP | No verificable | NO EVALUADO |
| MCP-INT-TEMP | Habilitado o deshabilitado | OK |
| Otra red | Cualquiera | FALLA |
| TEMP guardada/desconectada | Cualquiera | FALLA |
| Consulta de la conexión denegada | No verificable | NO EVALUADO |

El baseline mantiene `RequireSecurity=true` y añade `AllowUnencryptedSsids=["MCP-INT-TEMP"]`. La excepción requiere pertenecer a la lista de SSID aceptados y no admite duplicados ni coincidencias por prefijo, mayúsculas distintas o patrones. La validación del baseline y la evaluación rechazan excepciones inválidas.

El lector de perfiles y la evaluación aplican la excepción al mismo SSID y adaptador conectado. Se conserva la comprobación de 802.1X y nombre de perfil si se configuran. Se mantiene la descarga en un solo EXE y la protección del baseline integrado de 1.6.13.

El requisito mostrado explica que TEMP permite conexión sin cifrado. Los valores detectados siguen mostrando `Seguridad: False` cuando así lo informa Windows; la aprobación no se presenta como si la conexión estuviera cifrada. Esto se conserva también en el PDF y los archivos de evidencia.

Pasaron 254 pruebas de escritorio, incluidas 20 nuevas comprobaciones de la excepción: TEMP abierta/cifrada, CORP abierta/cifrada/desconocida, otras redes, nombres parecidos, desconexión, errores de acceso, perfil, 802.1X, configuración inválida y compatibilidad de reglas sin excepciones. Los casos se verifican con datos simulados; no se modificaron permisos, conexiones ni la configuración Wi-Fi del equipo.
