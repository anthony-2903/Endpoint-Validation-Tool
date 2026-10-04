# Endpoint Validation Tool

APPTA 1.6.5 es una aplicación Windows de consultas de preparación del equipo.
El código principal está en `Endpoint-Validation-Tool-main/src/` y la web en `website/`.
Esta versión incorpora correcciones de seguridad; sigue preparada para piloto y requiere
el baseline aprobado por TI, firma y validación con las políticas corporativas.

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
│   ├── EndpointReadinessScanner.exe
│   └── README.txt                 Guía distribuida en el ZIP
├── website/                       Web y descarga del ZIP para Windows
├── Assets/                        Logos usados por la web
├── Tools/Diagnostics/             Comparación estática de versiones
├── docs/                          Arquitectura, auditorías y firma
├── Baseline.json                  Referencia heredada; no se distribuye
├── README.txt                     Referencia heredada; no se distribuye
└── wrangler.jsonc                 Configuración de Cloudflare desde la raíz
```

El ZIP web contiene el EXE, Baseline.json y README.txt de la carpeta de escritorio.
Los reportes se generan en `%LOCALAPPDATA%\EndpointReadinessScanner\Evidence`, con
historial por validación. Los logs están en la misma raíz de datos. No se incluyen en el ZIP.

Windows y los agentes requeridos con estándares pendientes no se aprueban. El ejecutable
verifica que el baseline externo coincida con el integrado; para cambiarlo se debe recompilar
una versión aprobada. Integrarlo no demuestra que TI lo haya aprobado ni reemplaza la firma.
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
Si se va a firmar una versión, el orden es aprobar baseline, compilar, verificar, firmar y
empaquetar la web. No recompiles el EXE después de firmar.

- [Corrección de Windows / KB y Windows Update en 1.6.1](docs/CORRECCIONES-WINDOWS-1.6.1.md)
- [Correcciones y pendientes de 1.6.0](docs/CORRECCIONES-SEGURIDAD-1.6.0.md)
- [Firma digital con herramientas gratuitas](docs/FIRMA-DIGITAL-GRATUITA.md)
- [Arquitectura](docs/ARQUITECTURA.md)
- [Web y despliegue](website/README.md)

Preparación de una versión en un solo comando (sin publicar):

```powershell
.\Endpoint-Validation-Tool-main\Tools\prepare_release.ps1 -Thumbprint 'THUMBPRINT_DEL_CERTIFICADO'
```

Sin Thumbprint genera un ZIP sin firma y lo informa. El certificado se valida antes de
compilar; el empaquetado verifica que el EXE no haya cambiado después de firmarlo.

En 1.6.1 Windows / KB conserva el inventario aunque falte el estándar de TI; se marca
ADVERTENCIA y muestra la información detectada. Windows Update distingue una consulta
local completada con vigencia pendiente de una consulta fallida (NO EVALUADO).
Ambas advertencias siguen impidiendo APTO. No se activa una búsqueda en línea por defecto.

La versión 1.6.2 integra el logo de APPTA en el ejecutable y la ventana. Resources/APPTA.ico
contiene tamaños de 16 a 256 px. Tools/generate_app_icon.py lo convierte desde Assets/icon-Appta.png
con Pillow; compilar usa el ICO incluido y no requiere Pillow ni iconos externos en la descarga.

La versión 1.6.5 sitúa APPTA a la izquierda del título y mantiene Chinalco e Indra
a la derecha de la cabecera. Los PNG de Resources se integran al compilar;
el ZIP de Windows conserva sus tres archivos.
`python Endpoint-Validation-Tool-main/build.py --ui-preview RUTA_DE_SALIDA` permite revisar
la interfaz en tamaño mínimo, normal, Full HD y 4K con datos simulados, sin escanear el equipo.
La cabecera redibuja su fondo completo al cambiar de tamaño y mover los logos.
