# Detección de agentes y Wi-Fi - 1.6.10

La revisión encontró errores que podían provocar falsos faltantes:

El operador confirmó Cortex XDR y el nombre exacto ManageEngine UEMS - Agent.
Ese último es ahora el nombre visible del requisito; se conserva compatibilidad con
las denominaciones anteriores de Endpoint Central. Cortex admite nombres que incluyan
la versión y muestra DisplayVersion del inventario, sin introducir un mínimo no definido.

- Cortex XDR buscaba pmpsys en vez del núcleo cyserver/CyveraService.
- El inventario no reconocía la denominación actual de Endpoint Central, ManageEngine UEMS - Agent.
- Intel EMA se consultaba como EMAService y dependía de una entrada de desinstalación,
  aunque su agente puede registrar su producto en SOFTWARE\Intel\EmaAgent.
- Cualquier InvalidOperationException al consultar un servicio se trataba como ausencia,
  incluso si envolvía un error de permisos. Los errores al leer el registro se omitían.

AgentInspection consulta explícitamente las vistas de registro de 32 y 64 bits, HKLM
y HKCU. Conserva errores de inventario y muestra el origen de cada detección. Para EMA
también consulta únicamente el registro de producto aprobado y Version: no lee MeshId,
certificados ni otras configuraciones privadas. Una versión DWORD no se convierte en
una versión de producto inventada; si se configura un mínimo y no hay versión textual,
la comparación sigue pendiente.

Los servicios se identifican mediante nombres internos o nombres visibles exactos del
baseline. Los auxiliares Health Checker/Remote Control no reemplazan al agente principal.
Se consulta el estado, sin iniciar, detener ni ejecutar servicios. Solo el error nativo
1060 implica servicio ausente; otros errores se consideran no verificables.

Cada agente se evalúa por separado y muestra estado, versión disponible, fuente de
registro y servicio detectado. Un error en una consulta no suprime los otros controles.
Si falta una entrada con inventario incompleto, no se afirma NO INSTALADO. Un servicio
Running sin registro de producto suficiente no produce un OK inventado. Los fallos
conocidos siguen siendo FALLA; errores no resueltos en agentes requeridos son NO EVALUADO.

Antivirus y firewall conservan sus consultas nativas de salud/perfiles en uso. No se
aprueban a partir de la sola presencia de Cortex. Los resultados comprueban instalación,
servicio y requisitos configurados; no acreditan comunicación con las consolas del fabricante.
La aprobación de TI y los mínimos no configurados siguen siendo opcionales.

CorporateWifi mantiene Ssid=MCP_INT_CORP y agrega AlternativeSsids=[MCP-INT-TEMP].
Se acepta cualquiera de esas redes si la misma interfaz está conectada y satisface
seguridad, perfil y 802.1X configurados. El SSID compara bytes exactos, respetando mayúsculas.
Una red guardada/desconectada, abierta cuando se exige seguridad, o de nombre distinto
no pasa. No se cambian conexiones, perfiles ni contraseñas Wi-Fi.

Validación: 197 pruebas de regresión, incluyendo nombres de Cortex con versiones, servicios actuales/legacy, aliases exactos,
rechazo de auxiliares, errores envueltos de permisos, inventario parcial y redes alternativas.
Las APIs reales de registro, servicios, antivirus, firewall y WLAN se consultaron sin
modificar el equipo. Esta máquina no tiene los agentes corporativos para comprobar su
estado instalado real; esa validación requiere el detalle de un endpoint corporativo.
El ejecutable y su baseline deben distribuirse juntos en el ZIP de esta versión.

Referencias oficiales: [Cortex XDR](https://docs-cortex.paloaltonetworks.com/r/Cortex-XDR/9.1/Cortex-XDR-Agent-Administrator-Guide/Troubleshooting-resources-for-Windows),
[Endpoint Central](https://www.manageengine.jp/support/kb/Endpoint_Central_Cloud/?p=1222),
[Intel EMA](https://cdrdv2-public.intel.com/841791/Intel_EMA_1_14_5_0_Administration_Usage_Guide.pdf).
