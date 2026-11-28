# APPTA Endpoint Validation Tool

Repositorio organizado por áreas para desarrollar y auditar el escáner Windows, el portal y sus servicios. La aplicación de escritorio tiene una candidata 1.6.17; el portal conserva la distribución 1.6.16 identificada por su manifiesto y SHA-256.

```text
apps/
  scanner/              Aplicación Windows C# y pruebas
  frontend/             Interfaz Next.js y pruebas de presentación/paquetes
backend/
  download-worker/      API de descarga protegida y tarea programada
  supabase/             Autenticación, funciones administrativas y migraciones
shared/
  config/               Identificadores públicos compartidos
  branding/             Logos fuente
tools/diagnostics/     Verificaciones y auditoría reproducible
docs/                  Arquitectura, seguridad y evidencias históricas
archive/legacy/        Referencias antiguas fuera del flujo de compilación
artifacts/             Salidas y datos locales ignorados por Git
```

Las carpetas `artifacts/` y de dependencias se generan localmente. Código, pruebas, configuración y evidencias de auditoría versionadas se distinguen de los reportes de equipos reales, que no se suben al repositorio.

## Instalación y comprobaciones

Desde la raíz, con Node.js 22.18 o superior y npm compatible con workspaces:

```powershell
npm ci
npm test
npm run typecheck
npm run build
npm run deploy:check
```

Un solo `package-lock.json` fija las dependencias de frontend y Worker. `npm test` ejecuta 7 pruebas del frontend, 6 del Worker y 8 de administración. Las pruebas administrativas simulan el servicio; no demuestran el despliegue efectivo de permisos SQL.

En Windows, con Python y .NET Framework disponibles:

```powershell
npm run test:scanner
npm run build:scanner
python tools/diagnostics/check_standalone_release.py artifacts/scanner/build/ApptaScanner.exe
python tools/diagnostics/check_repository_layout.py
```

Las 360 pruebas del escáner utilizan datos simulados. Compilar genera una candidata bajo `artifacts/scanner/build/`, sin ejecutar el escaneo ni reemplazar el EXE distribuido. Los parámetros de `apps/scanner/build.py` permiten elegir otra salida y generar vistas de prueba.

## Desarrollo y distribución

`npm run dev` inicia el frontend local. `npm run preview` ejecuta el Worker con los recursos de la última compilación; usar esa vista para comprobar descargas protegidas. `npm run deploy:check` prepara una simulación de despliegue. `npm run deploy` publica después de compilar y debe usarse solo cuando corresponda desplegar.

El paquete web toma el EXE de `apps/scanner/releases/` y exige coincidencia con `release.json`, el hash y el baseline. Ese directorio contiene artefactos de distribución; las candidatas están separadas en `artifacts/`. Promover una candidata requiere actualizar expresamente el artefacto y su manifiesto tras validación y firma si corresponde. Compartir fuentes o hashes no constituye una certificación de seguridad.

## Documentación para auditoría

- [Arquitectura y límites reales](docs/ARQUITECTURA.md).
- [Guía de cambios de rutas](docs/REORGANIZACION-2026-11-28.md).
- [Escáner Windows](apps/scanner/README.md).
- [Frontend](apps/frontend/README.md).
- [Worker de descargas](backend/download-worker/README.md).
- [Backend Supabase](backend/supabase/README.md).
- [Correcciones de la candidata 1.6.17](docs/CORRECCIONES-ESCANER-1.6.17.md).
- [Auditoría del escáner](docs/auditoria-escaner-2026-11-15/INFORME.md).
- [Auditoría general](docs/auditoria-seguridad-2026-11-15/INFORME.md).

Los informes históricos conservan sus rutas, fechas y resultados originales; el mapa de reorganización indica sus equivalentes actuales. La separación del repositorio facilita la revisión, pero no implementa por sí sola separación de privilegios del proceso Windows ni resuelve los hallazgos pendientes.

## Controles de seguridad

Implementacion, limites, pruebas, activacion y recuperacion: [guia de seguridad](docs/SEGURIDAD-IMPLEMENTADA-2026-11-28.md). Ejecutar `npm run security:check` antes de integrar cambios.
