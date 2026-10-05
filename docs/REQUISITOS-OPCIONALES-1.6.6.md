# Requisitos opcionales y software base — 1.6.6

5 de octubre de 2026. La aprobación de TI pasa a ser opcional para el resultado del
escáner. Esta configuración sustituye los criterios obligatorios descritos en las
revisiones históricas de 1.6.0 y 1.6.1.

## Software base

Se retiran SketchUp Viewer, Adobe AIR y Webex. Permanecen 11 aplicaciones obligatorias:
Adobe Acrobat Reader, Microsoft 365 / Office, Autodesk DWG TrueView, K-Lite Codec Pack,
Huawei IdeaShare, Google Chrome, Google Earth Pro, Microsoft Teams, Power BI Desktop,
Citrix Workspace y Xerox Workplace Cloud Client. Se compara la versión cuando hay un mínimo.

## Criterios del resultado

| Control | Criterio con la configuración incluida |
| --- | --- |
| Administradores | Inventario completo. Sin AllowedMembers se informa que no se comparó contra una lista. Si se define, los miembros fuera de la lista fallan. |
| Windows / KB | Inventario completo y Windows 10/11. Edition, MinimumBuild, MinimumUBR y ApprovedKB se aplican cuando se configuran. UBR requiere un build de referencia. |
| Agentes | Instalación y servicio Running cuando se exige. MinimumVersion es opcional; si se define, debe poder verificarse y cumplirse. |
| Windows Update | Consulta local completada y cumplimiento de pendientes/reinicio configurados. El reporte indica que no se comprobó la vigencia del catálogo. |
| Otros controles | Se mantienen las reglas de BitLocker, software requerido, antivirus, firewall y Wi-Fi. |

`RequireCorporateStandard=false` es el modo incluido. Con `true`, se exige definir
AllowedMembers, Edition/MinimumBuild y versiones mínimas de los agentes requeridos.
`WindowsUpdate.RequireFreshCatalog=false` permite evaluar pendientes conocidos en local;
con `true`, una búsqueda solo local queda ADVERTENCIA aunque no tenga pendientes conocidos.
No se activa una búsqueda online ni se cambia la fuente de actualizaciones en esta versión.

OK/APTO significa que se cumplen las reglas configuradas. El detalle distingue el inventario
de una comparación contra límites concretos. Los campos vacíos opcionales no implican
homologación corporativa, vigencia de versiones ni verificación del catálogo de parches.
FALLA, ADVERTENCIA y NO EVALUADO siguen impidiendo APTO. Los errores y estados desconocidos
no se convierten en resultados OK.

## Distribución

El baseline integrado, los hashes de evidencia y la revalidación completa antes de APTO
se conservan. Cambiar requisitos requiere recompilar; no se acepta un JSON externo modificado.
La firma del ejecutable es independiente de los estados de los controles.

Validación: 147 pruebas de escritorio con datos simulados y 6 pruebas web; empaquetado
con los bytes originales del EXE y baseline, y compilación estática del sitio.
