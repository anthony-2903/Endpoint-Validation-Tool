# Endpoint Validation Tool

Appta Scanner 1.6.16 es una aplicación Windows de consultas de preparación del equipo.
Refuerza la conexión de autenticación, limita sus respuestas y rota los diagnósticos
sin cambiar las reglas de los siete controles. Consulta [Refuerzos de seguridad](docs/SEGURIDAD-1.6.16.md).
Administradores exige solo cuentas locales y que `4dm0ns1t3` sea una de ellas;
cualquier cuenta o grupo de dominio falla. Consulta [Regla de administradores](docs/ADMINISTRADORES-LOCALES-1.6.15.md).
La red `MCP-INT-TEMP` se acepta con o sin cifrado; `MCP_INT_CORP` mantiene cifrado
obligatorio. Consulta [Regla de Wi-Fi temporal](docs/WIFI-TEMP-1.6.14.md).
El EXE descargado puede iniciar el escaneo y revalidar sin un `Baseline.json` externo:
utiliza la configuración integrada de su versión. Consulta [Corrección de descarga](docs/DESCARGA-EXE-1.6.13.md).
La consulta Wi-Fi verifica los datos exigidos por su configuración, evitando una consulta
WLAN completa innecesaria. Consulta [Revisión Wi-Fi](docs/WIFI-1.6.12.md).
La nueva consulta Wi-Fi usa la API de SSID recomendada por Microsoft, Windows Update
lista título/KB de todas las pendientes e Intel EMA utiliza la versión del servicio instalado.
Consulta [Wi-Fi, pendientes y EMA](docs/WIFI-UPDATE-EMA-1.6.11.md).
Se corrigió la detección de agentes y se agregó MCP-INT-TEMP como Wi-Fi alternativa.
Consulta [Detección de seguridad y Wi-Fi](docs/DETECCION-SEGURIDAD-WIFI-1.6.10.md).
Nombre y apellido del operador se registran desde el panel administrativo y aparecen
en el PDF. Cloudflare comprueba la base de datos a las 07:00, 15:00 y 23:00 de Perú.
Consulta [Comprobación automática y operadores](docs/COMPROBACION-SUPABASE-Y-OPERADORES-1.6.9.md).
La web permite descargar a usuarios activos y administrar cuentas únicamente al rol admin.
La información pública no requiere login; las descargas pasan por un Cloudflare Worker.
Consulta [Acceso web y administración](docs/SUPABASE-WEB.md).
El código principal está en `Endpoint-Validation-Tool-main/src/` y la web en `website/`.
Esta versión evalúa las reglas configuradas; la aprobación de TI es opcional y no bloquea
OK o APTO. El software base incluye 11 aplicaciones obligatorias.
El escritorio 1.6.8 identifica al operador mediante Supabase antes de escanear y lo
incluye en el PDF y las evidencias. Consulta [Login de escritorio](docs/LOGIN-ESCRITORIO-1.6.8.md).

```text
Endpoint-Validation-Tool/
├── Endpoint-Validation-Tool-main/   Aplicación de escritorio
│   ├── src/                       Fuentes C# y manifiesto de Windows
│   ├── Tests/                     Pruebas del escritorio
│   ├── Resources/                 Icono APPTA y logos integrados (ICO/PNG)
│   ├── Audio/Camila/              Grabaciones y manifiesto de hashes
│   ├── Tools/                     Desarrollo y firma del ejecutable
│   ├── build.py                   Compilación y pruebas
│   ├── Baseline.json              Baseline integrado en la compilación
│   ├── ApptaScanner.exe
│   ├── Tools/ApptaScanner.iss     Instalador Inno Setup sin PowerShell
│   └── README.txt                 Guía distribuida con la descarga
├── website/                       Web y descarga del EXE para Windows
├── Assets/                        Logos usados por la web
├── Tools/Diagnostics/             Comparación estática de versiones
├── docs/                          Arquitectura, auditorías y firma
├── Baseline.json                  Referencia heredada; no se distribuye
├── README.txt                     Referencia heredada; no se distribuye
└── wrangler.jsonc                 Configuración de Cloudflare desde la raíz
```

La web publica `ApptaScanner.exe` con el baseline integrado y un SHA-256 por versión.
Para despliegue corporativo sin PowerShell, `Tools/ApptaScanner.iss` genera un instalador
silencioso compatible con Intune.
La versión 1.6.8 exige un proceso con permisos de administrador: conserva UAC y verifica
el token antes de abrir el escáner. Admite cualquier cuenta administradora, local o de dominio.
Si faltan permisos o no pueden verificarse, bloquea el inicio sin escanear ni crear evidencia.
Los reportes se generan en `%LOCALAPPDATA%\ApptaScanner\Evidence`, con
historial por validación. Los logs están en la misma raíz de datos. No se incluyen en el ZIP.

Las comparaciones corporativas y las versiones mínimas son opcionales por defecto. El ejecutable
utiliza el baseline integrado si no hay archivo externo, y exige coincidencia si lo hay; para cambiarlo se debe recompilar
una nueva versión. Integrarlo no demuestra que TI lo haya aprobado ni reemplaza la firma.
El código del configurador web personalizado se conserva oculto: sus ZIP modificados no son
compatibles con este control del baseline.

Desde la raíz del repositorio:

```powershell
python Endpoint-Validation-Tool-main/build.py --test
python Endpoint-Validation-Tool-main/build.py
npm test --prefix website
npm run build --prefix website
```

La compilación del escritorio no ejecuta el escáner. Las pruebas utilizan datos simulados.
Si se va a firmar una versión, el orden es definir baseline, compilar, verificar, firmar y
empaquetar la web. No recompiles el EXE después de firmar.

- [Acceso exclusivo con permisos de administrador en 1.6.8](docs/ACCESO-ADMINISTRADOR-1.6.8.md)
- [Requisitos opcionales y software base de 1.6.6](docs/REQUISITOS-OPCIONALES-1.6.6.md)
- [Corrección histórica de Windows / KB y Windows Update en 1.6.1](docs/CORRECCIONES-WINDOWS-1.6.1.md)
- [Correcciones y pendientes de 1.6.0](docs/CORRECCIONES-SEGURIDAD-1.6.0.md)
- [Firma digital con herramientas gratuitas](docs/FIRMA-DIGITAL-GRATUITA.md)
- [Arquitectura](docs/ARQUITECTURA.md)
- [Web y despliegue](website/README.md)
- [Inicio de sesión web con Supabase](docs/SUPABASE-WEB.md)

Preparación de una versión en un solo comando (sin publicar):

```powershell
.\Endpoint-Validation-Tool-main\Tools\prepare_release.ps1 -Thumbprint 'THUMBPRINT_DEL_CERTIFICADO'
```

Sin Thumbprint genera el paquete sin firma y lo informa. El certificado se valida antes de
compilar; el empaquetado verifica que el EXE no haya cambiado después de firmarlo.

En 1.6.6 `RequireCorporateStandard=false` permite inventariar administradores y Windows
sin criterios corporativos y validar instalación/servicio de agentes sin versión mínima.
Las reglas configuradas siguen siendo obligatorias. Windows Update puede dar OK con
una consulta local completada si `RequireFreshCatalog=false`; el detalle aclara que la
vigencia del catálogo no se verificó. Pendientes y errores siguen impidiendo APTO.
Se retiraron SketchUp Viewer, Adobe AIR y Webex. No se activa una búsqueda online por defecto.

La versión 1.6.2 integra el logo de APPTA en el ejecutable y la ventana. Resources/APPTA.ico
contiene tamaños de 16 a 256 px. Tools/generate_app_icon.py lo convierte desde Assets/icon-Appta.png
con Pillow; compilar usa el ICO incluido y no requiere Pillow ni iconos externos en la descarga.

La versión 1.6.5 sitúa APPTA a la izquierda del título y mantiene Chinalco e Indra
a la derecha de la cabecera. Los PNG de Resources se integran al compilar;
el ZIP de Windows conserva sus tres archivos.
`python Endpoint-Validation-Tool-main/build.py --ui-preview RUTA_DE_SALIDA` permite revisar
la interfaz en tamaño mínimo, normal, Full HD y 4K con datos simulados, sin escanear el equipo.
La cabecera redibuja su fondo completo al cambiar de tamaño y mover los logos.
