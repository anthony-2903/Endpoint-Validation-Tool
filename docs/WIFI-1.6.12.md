# Revisión Wi-Fi de Appta Scanner 1.6.12

La captura muestra que `MCP-INT-TEMP` ya es aceptada. `NO EVALUADO (Access is denied)` significa que Windows denegó la consulta; no demuestra que se esté usando una red incorrecta. Microsoft documenta que `WlanQueryInterface` con `wlan_intf_opcode_current_connection` puede exigir consentimiento de ubicación.

En 1.6.11 ya se consultaba primero `NetworkInformation/GetConnectedSsid` y se relacionaba el SSID y la seguridad por el GUID del mismo adaptador conectado. Sin embargo, incluso con `RequireOneX=false`, se descartaban esos datos cuando no se podía identificar la autenticación. Eso llevaba a una consulta WLAN completa innecesaria, susceptible de devolver código 5.

En 1.6.12 se solicitan los datos que exigen las reglas:

- Con SSID y cifrado verificados, una autenticación desconocida no obliga a otra consulta si 802.1X no es obligatorio.
- Si se exige 802.1X, sigue siendo obligatorio comprobarlo. Si se exige un nombre de perfil WLAN, se conserva la consulta nativa completa.
- Se reconocen `Wpa3Enterprise` y `RsnUseGroup`, valores documentados por Microsoft que antes quedaban desconocidos.
- Un perfil desconectado, sin SSID o con error no sustituye una consulta válida. El perfil debe corresponder al GUID de la misma interfaz conectada.
- Una conexión abierta falla cuando se exige seguridad. Un dato requerido no verificable permanece `NO EVALUADO`.

Las reglas se mantienen: `MCP_INT_CORP` y `MCP-INT-TEMP`, seguridad obligatoria, sin exigir 802.1X ni un nombre de perfil concreto. La única modificación del baseline es su versión. No se cambian permisos, políticas, conexiones ni claves. **Revisar permisos de ubicación** abre Configuración para que el operador revise el consentimiento; con otras credenciales UAC corresponden los permisos de la cuenta que ejecuta el programa.

Se añadieron diez pruebas de selección de consulta, seguridad, autenticación, perfiles desconectados y acceso denegado. Las 226 pruebas del escritorio pasan. La comprobación nativa de esta máquina encontró una interfaz Wi-Fi sin conexión activa; no certifica una conexión a las redes corporativas. Esa conexión debe revalidarse en el equipo afectado. No se realizó un escaneo completo ni se modificó evidencia existente.

Esta corrección se preparó en la rama `codex/wifi-required-data`, desde `a45bbf4`, preservando el cambio simultáneo de nombre a Appta Scanner y su distribución. No se publicó en Cloudflare.

Referencias oficiales:

- [Acceso Wi-Fi y ubicación](https://learn.microsoft.com/es-es/windows/win32/nativewifi/wi-fi-access-location-changes).
- [Autenticación, incluido WPA3 Enterprise](https://learn.microsoft.com/en-us/uwp/api/windows.networking.connectivity.networkauthenticationtype).
- [Cifrado, incluido RsnUseGroup](https://learn.microsoft.com/en-us/uwp/api/windows.networking.connectivity.networkencryptiontype).
