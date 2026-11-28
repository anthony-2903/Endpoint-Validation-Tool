# Arquitectura y límites de APPTA

La organización separa el escáner Windows, la interfaz web y los servicios de servidor. Es un monorepo con una instalación npm para frontend y Worker, y una compilación C# independiente para el escritorio.

## Áreas y dependencias

| Área | Entrada | Depende de | Salida |
| --- | --- | --- | --- |
| Escáner Windows | `apps/scanner/src/application/Program.cs` | APIs Windows, .NET Framework, Supabase Auth | Evidencias locales y EXE candidato |
| Frontend | `apps/frontend/app` | Componentes del navegador, configuración pública | Exportación estática en `apps/frontend/out` |
| Backend de descarga | `backend/download-worker/src/index.ts` | Supabase Auth/REST, manifiesto de distribución | Descargas autorizadas y comprobación programada |
| Backend administrativo | `backend/supabase/functions/appta-user-admin` | Supabase Auth y operaciones SQL privilegiadas | Administración validada de cuentas |
| Recursos compartidos | `shared` | Configuración pública y marcas | Entradas comunes sin secretos |
| Diagnóstico | `tools/diagnostics` | Fuentes/artefactos del repositorio | Resultados de verificaciones |

El frontend no importa implementaciones del backend. Invoca servicios mediante sus APIs. El Worker importa identificadores públicos y el manifiesto de un artefacto distribuido, y sirve recursos estáticos mediante ASSETS. Las claves privilegiadas pertenecen al entorno del servidor.

## Organización del escritorio

`domain/ScanModels.cs` contiene los modelos de política, dispositivo y resultados. `application/` contiene la entrada, política y flujo. `infrastructure/` agrupa integración Windows, autenticación, evidencia y apertura de archivos. `presentation/` contiene formularios, controles y voz. `properties/` conserva versión y manifiesto UAC. `build.py` enumera explícitamente las fuentes de esas áreas.

Esta separación es de archivos y responsabilidades dentro del mismo ensamblado y namespace. **No es una arquitectura de capas aisladas completamente:** ScannerForm todavía contiene coordinación de consultas y la política utiliza helpers de infraestructura. La interfaz continúa en el proceso elevado. Extraer servicios de consulta y un helper con privilegios limitados sigue siendo trabajo pendiente; no se atribuye a una reorganización de carpetas una reducción de privilegios que no se implementó.

Las consultas conservan sus límites de tiempo y sus reglas actuales. La autenticación se verifica al iniciar y antes de generar evidencia. El baseline se integra como recurso y cualquier archivo externo debe coincidir por hash. La publicación local de evidencias nuevas usa una carpeta provisional y una marca de finalización.

## Compilación y artefactos

El código del escáner es 1.6.17 candidata y su baseline sigue siendo 1.6.16. `apps/scanner/releases/` contiene la distribución 1.6.16 existente y su manifiesto. El build predeterminado genera `artifacts/scanner/build/ApptaScanner.exe`; las candidatas, verificaciones y datos locales no son fuentes ni se incluyen automáticamente en una descarga.

El empaquetador web solo usa el artefacto declarado en `release.json`, verifica su hash y baseline, y genera el nombre público por versión y contenido. Firmar o recompilar cambia los bytes y exige actualizar expresamente el manifiesto tras la aprobación correspondiente. Los hashes y el marcador de evidencia no sustituyen firma, custodia central ni autorización de TI/SOC.

Un único lockfile raíz fija la resolución de frontend y Worker. La instalación se realiza con `npm ci`. `wrangler.jsonc` de raíz y el de `backend/download-worker/` apuntan al mismo Worker y recursos; una prueba verifica su configuración de seguridad.

## Pruebas por área

- `apps/scanner/tests`: 360 comprobaciones simuladas de escritorio.
- `apps/frontend/tests`: 7 pruebas de frontend y empaquetado.
- `backend/download-worker/tests`: 6 pruebas del Worker.
- `backend/supabase/tests`: 8 pruebas de administración simulada.
- `tools/diagnostics/check_repository_layout.py`: entradas de compilación, límites de importación, rutas de despliegue y hash del artefacto distribuido.

Las pruebas simuladas no acreditan salud en consolas, RLS remoto, respuesta de Cortex ni instalaciones corporativas reales. Consultar los informes de seguridad para los pendientes de laboratorio y aprobación.

## Auditoría e historia

Los informes bajo `docs/auditoria-*` conservan las rutas, fechas y evidencias originales. No se reescriben para hacerlos parecer posteriores a la reorganización. [El mapa de migración](REORGANIZACION-2026-11-28.md) traduce esas rutas al árbol actual.

Los archivos heredados de la raíz están en `archive/legacy` y no participan en el producto. Dependencias, compilaciones y datos reales de endpoints están excluidos de Git. Los reportes producidos por el escáner siguen en `%LOCALAPPDATA%\ApptaScanner`; únicamente las carpetas locales que ya estaban dentro del checkout se conservaron bajo `artifacts/local/scanner`.

## Responsabilidades de seguridad

Las reglas de permisos se aplican en el backend y en SQL. El frontend revalida la sesion sin decidir autorizaciones. El Worker aplica cabeceras compartidas a todas las respuestas y separa la recepcion de reportes en `src/security-reports.ts`. El escaner comparte una regla de aprobacion entre pantalla, PDF y voz; las herramientas de respaldo no publican versiones. Detalle: [controles implementados](SEGURIDAD-IMPLEMENTADA-2026-11-28.md).
