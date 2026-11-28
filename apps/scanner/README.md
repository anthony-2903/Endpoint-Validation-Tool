# Aplicación Windows APPTA Scanner

Esta área contiene las fuentes y pruebas del escáner. El namespace C# se mantiene como `EndpointReadinessScanner`; las carpetas organizan responsabilidades y el compilador utiliza una lista explícita de fuentes.

| Carpeta | Contenido |
| --- | --- |
| `src/domain` | Modelos de política, equipo, software y resultados |
| `src/application` | Entrada del programa, política y coordinación del flujo |
| `src/presentation` | Windows Forms, controles, login y anuncios de voz |
| `src/infrastructure/windows` | Consultas Windows, agentes, software, Wi-Fi y privilegios |
| `src/infrastructure/authentication` | Transporte y sesión Supabase del operador |
| `src/infrastructure/reporting` | Almacenamiento privado, PDF, hashes y diagnósticos |
| `src/infrastructure/desktop` | Apertura de reportes mediante el escritorio sin elevación |
| `src/properties` | Versión del ensamblado y manifiesto UAC |
| `tests` | Regresiones del escritorio |
| `resources`, `audio` | Recursos integrados al compilar |
| `tools` | Preparación, firma e instalador |
| `releases` | EXE de distribución y manifiesto verificable |

Desde la raíz del repositorio:

```powershell
python apps/scanner/build.py --test
python apps/scanner/build.py
python tools/diagnostics/check_standalone_release.py artifacts/scanner/build/ApptaScanner.exe
```

La salida predeterminada de compilación es `artifacts/scanner/build/ApptaScanner.exe`. `--output` permite otra ubicación. La candidata previa permanece en `artifacts/scanner/candidates/`; el EXE distribuido está en `releases/ApptaScanner.exe` y no se reemplaza al compilar.

`Baseline.json` conserva los bytes de la política integrada. La versión del programa y la de la política son independientes. `README.txt` es la guía que acompaña a la distribución existente. Los reportes de ejecución siguen en `%LOCALAPPDATA%\ApptaScanner`, con el historial privado de cada validación.

La reorganización separa archivos y responsabilidades, pero `ScannerForm` todavía coordina consultas y la interfaz sigue elevada. No se presenta como una separación completa de capas o procesos. Consulte los límites pendientes en la arquitectura y en las auditorías.

`tools/prepare_release.ps1` prepara y opcionalmente firma una candidata bajo `artifacts/`; no publica ni promueve automáticamente la distribución. El instalador se construye desde `tools/ApptaScanner.iss` y utiliza el artefacto de `releases/`.
