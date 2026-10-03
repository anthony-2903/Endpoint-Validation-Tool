# Endpoint Validation Tool

El código principal de escritorio está en `Endpoint-Validation-Tool-main/src/`.
La base conservada es la versión `362811c`; esta reorganización cambia las
rutas de los fuentes y las referencias de compilación, sin cambiar los controles.

```text
Endpoint-Validation-Tool/
├── Endpoint-Validation-Tool-main/   Aplicación de escritorio
│   ├── src/                       Fuentes C# y manifiesto de Windows
│   ├── Tests/                     Pruebas del escritorio
│   ├── Audio/Camila/              Grabaciones y manifiesto de hashes
│   ├── Tools/                     Herramientas de desarrollo del escritorio
│   ├── Evidence/                  Evidencias locales, excluidas de Git
│   ├── Logs/                      Registros locales, excluidos de Git
│   ├── build.py                   Entrada de compilación y pruebas
│   ├── Baseline.json              Configuración usada por el escritorio
│   ├── EndpointReadinessScanner.exe
│   └── README.txt                 Guía del escritorio
├── website/                       Web, documentación y descarga estándar
├── Assets/                        Logos usados por la web
├── Tools/Diagnostics/             Comparación estática de versiones
├── docs/                          Arquitectura y diagnóstico
├── Baseline.json                  Entrada del empaquetado web actual
├── README.txt                     Guía del empaquetado web actual
├── README.md                      Mapa del repositorio
└── wrangler.jsonc                 Configuración de Cloudflare desde la raíz
```

Consulta [la arquitectura](docs/ARQUITECTURA.md) para las responsabilidades de
cada módulo. La web conserva su diseño. El código del checklist y del formulario
se conserva, pero está temporalmente oculto en la página.

`Baseline.json` y `README.txt` de la raíz se conservan como entradas del
empaquetado web actual, que todavía espera `APPTA.exe` en la raíz.
Estos dos archivos se mantienen como entradas de distribución de la web hasta
la siguiente etapa. Las modificaciones del escritorio deben hacerse en la
carpeta principal; no se mantienen fuentes de escritorio duplicados en la raíz.

Esta reorganización no reemplaza el ejecutable de la descarga. `APPTA.exe`
ya faltaba del disco antes de la limpieza; por ello el empaquetado web local
sigue sin poder completarse. La web y sus funciones no se han modificado ni
se ha realizado un despliegue. La conexión del futuro ZIP con la web está
pendiente y no forma parte de esta reorganización.
