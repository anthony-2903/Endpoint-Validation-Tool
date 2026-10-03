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
├── website/                       Web, documentación y descarga de fuentes
├── Assets/                        Logos usados por la web
├── Tools/Diagnostics/             Comparación estática de versiones
├── docs/                          Arquitectura y diagnóstico
├── Baseline.json                  Configuración heredada de la distribución anterior
├── README.txt                     Guía heredada de la distribución anterior
├── README.md                      Mapa del repositorio
└── wrangler.jsonc                 Configuración de Cloudflare desde la raíz
```

Consulta [la arquitectura](docs/ARQUITECTURA.md) para las responsabilidades de
cada módulo. La web conserva su diseño. El código del checklist y del formulario
se conserva, pero está temporalmente oculto en la página.

La descarga web es un ZIP del código fuente de `Endpoint-Validation-Tool-main/`.
Incluye `src/`, `Tests/`, `Tools/`, `Audio/Camila/`, la configuración, la guía y
`build.py`, conservando esa carpeta como raíz del archivo. Los ejecutables,
Evidence y Logs se excluyen. La web indica expresamente que es un paquete de
desarrollo, sin una aplicación ejecutable lista para usar.

El empaquetado ya no utiliza el `APPTA.exe`, `Baseline.json` ni `README.txt`
de la raíz. Los dos archivos de texto heredados se conservan como referencia
de la distribución anterior; los cambios del escritorio deben realizarse en
la carpeta principal. El ejecutable local no se modifica ni se incluye en el ZIP.
