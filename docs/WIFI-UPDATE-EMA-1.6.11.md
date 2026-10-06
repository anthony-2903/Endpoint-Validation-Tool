# Wi-Fi, actualizaciones pendientes y EMA - 1.6.11

La captura del operador confirmó que MCP-INT-TEMP ya estaba entre las redes aceptadas.
El fallo era Access is denied al consultar wlan_intf_opcode_current_connection, no un
SSID rechazado. Microsoft documenta que esa consulta puede requerir consentimiento
de ubicación en versiones recientes de Windows.

WifiProfileReader utiliza primero NetworkInformation/GetConnectedSsid, recomendado
para obtener solo el SSID. La conexión y seguridad provienen del mismo adaptador GUID.
Se descartan perfiles guardados/desconectados y Ethernet. Las consultas no incluyen
BSSID, coordenadas, claves, búsquedas de redes cercanas ni cambios de conexión.
La autenticación enterprise conserva el requisito 802.1X cuando está configurado.
Un cifrado desconocido no produce OK; una red abierta sigue fallando si exige seguridad.
Si se exige un nombre de perfil WLAN específico, se mantiene la consulta nativa completa.

Si no se logra verificar la conexión, permanece NO EVALUADO. Acceso denegado (5) explica
el bloqueo y muestra campos de seguridad como No disponible. Revisar permisos de
ubicación abre únicamente ms-settings:privacy-location mediante el escritorio sin
elevación. El operador decide los permisos de Windows; la aplicación no los cambia.
Si usa otras credenciales administrativas, debe comprobar los permisos de esa cuenta.
Una configuración administrada por la organización requiere revisión de su administrador.

Windows Update ya consultaba títulos, pero limitaba la lista a diez y el resumen de
problemas mostraba solo cantidad. Ahora lista todas las actualizaciones que devuelve
la búsqueda con título, KB publicadas e IsDownloaded cuando sea consultable. La lista
se incluye en Valores detectados y Problemas, además de PDF/JSON. Los controladores
sin KB aparecen como KB no informada. Los campos inaccesibles se indican, sin inventar
datos. Se liberan los objetos COM de la consulta. No se instalan ni descargan actualizaciones.
La fuente y Online=false actuales se conservan: el catálogo local no certifica vigencia
de los servidores de actualización.

La captura Intel(R) EMA Agent Installer informa Running y New Service v1.7.0 (64bit).
New Service describe el archivo del instalador; no prueba la versión instalada.
EMA conserva servicio, registro de producto y aliases aprobados. Además lee ImagePath
del servicio identificado y FileVersion/ProductVersion de EmaAgent.exe. Solo acepta
un archivo local con ese nombre aprobado, sin ejecutar argumentos ni el binario.
Esa versión del servicio se prioriza frente a otra versión de instalador/servidor
en el inventario. Un valor DWORD del registro no se interpreta mediante una fórmula
no documentada. El servicio requerido debe seguir Running y los mínimos definidos
siguen aplicándose. No se acredita comunicación con la consola EMA ni aprovisionamiento AMT.

Validación: 216 pruebas de escritorio. La API real GetConnectedSsid leyó la conexión y
cifrado de esta máquina. La búsqueda real de Windows Update terminó correctamente y
encontró cero pendientes aquí; títulos/KB/descarga y listas de más de diez se probaron
con datos simulados. Esta máquina no tiene EMA corporativo instalado: versión de archivo,
prioridad del origen y rechazo de instaladores/rutas remotas se comprobaron con pruebas.
Los detalles de Wi-Fi y Windows Update se revisaron mediante vistas de la interfaz.

Fuentes: [Wi-Fi y ubicación de Microsoft](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes),
[Title de Windows Update](https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-get_title),
[KBArticleIDs](https://learn.microsoft.com/en-us/windows/win32/api/wuapi/nf-wuapi-iupdate-get_kbarticleids),
[Intel EMA](https://cdrdv2-public.intel.com/841791/Intel_EMA_1_14_5_0_Administration_Usage_Guide.pdf).
