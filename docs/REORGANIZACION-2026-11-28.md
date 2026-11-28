# Reorganización del repositorio para auditoría

La reorganización del 28 de noviembre de 2026 separa áreas y actualiza sus herramientas. Se conservan los bytes del EXE distribuido, la candidata previa, el baseline y las evidencias históricas. No se publica ni ejecuta el escáner real y no se aplican migraciones remotas.

| Ruta anterior | Ruta actual |
| --- | --- |
| `Endpoint-Validation-Tool-main/` | `apps/scanner/` |
| `Endpoint-Validation-Tool-main/Tests/` | `apps/scanner/tests/` |
| `Endpoint-Validation-Tool-main/Tools/` | `apps/scanner/tools/` |
| `Endpoint-Validation-Tool-main/Resources/` | `apps/scanner/resources/` |
| `Endpoint-Validation-Tool-main/Audio/` | `apps/scanner/audio/` |
| `Endpoint-Validation-Tool-main/ApptaScanner.exe` | `apps/scanner/releases/ApptaScanner.exe` |
| `Endpoint-Validation-Tool-main/candidates/` | `artifacts/scanner/candidates/` |
| `Endpoint-Validation-Tool-main/Evidence` y `Logs` | `artifacts/local/scanner/` |
| `website/` | `apps/frontend/` |
| `website/worker/index.ts` | `backend/download-worker/src/index.ts` |
| Pruebas Worker en `website/tests/` | `backend/download-worker/tests/` |
| Pruebas administrativas en `website/tests/` | `backend/supabase/tests/` |
| `supabase/` | `backend/supabase/` |
| `Assets/` | `shared/branding/` |
| `Tools/Diagnostics/` | `tools/diagnostics/` |
| `Baseline.json` y `README.txt` de raíz | `archive/legacy/` |
| `website/package-lock.json` | `package-lock.json` raíz con workspaces |

El antiguo `src/EndpointReadinessScanner.cs` se divide mecánicamente en modelos (`domain/ScanModels.cs`), controles (`presentation/Controls.cs`), punto de entrada (`application/Program.cs`) y formulario (`presentation/ScannerForm.cs`). Los tipos y el namespace se conservan. El resto de fuentes se agrupa en application, presentation, infrastructure y properties.

Se conserva el EXE distribuido con SHA-256 `43fe8d72214f2fb3846f164417cc1467b775dc2987c871d4acbd715505652dc3` y la candidata previa con SHA-256 `30b38a4201de5d8113442090466d9834956a6007584d8c77035fad5dcada94d9`. El nuevo manifiesto de distribución evita que la versión de las fuentes o de una candidata determine silenciosamente qué EXE se descarga.

Los comandos activos se documentan en README y en cada área. Los comandos y rutas de los informes históricos corresponden al checkout original; deben interpretarse mediante este mapa o mediante su commit original.

El build predeterminado y `prepare_release.ps1` preparan candidatas en `artifacts/`; la promoción del ejecutable distribuido es explícita. El instalador apunta al artefacto distribuido y su versión indicada es 1.6.16. Esta organización facilita revisión y reproducción, pero no certifica seguridad ni cierra por sí sola los hallazgos pendientes.

## Ajustes de CI y hosting

Las herramientas externas que usen `website` como directorio de trabajo deben pasar a la raíz del repositorio. La instalación es `npm ci`, la compilación es `npm run build` y la exportación está en `apps/frontend/out`. El Worker se despliega mediante `npm run deploy` o el `wrangler.jsonc` de raíz. Supabase se opera con `--workdir backend`. No se han cambiado ajustes de paneles remotos ni publicado servicios como parte de esta reorganización.

## Validación local

La migración se comprobó con instalación limpia, 360 pruebas de escritorio, 21 pruebas separadas de frontend y backend, tipos de ambos workspaces, compilación estática, dos simulaciones de despliegue y verificación de las entradas del compilador. Los informes de auditoría históricos conservan su contenido original.
