# Herramientas de diagnóstico

Estas utilidades verifican artefactos y fuentes; no forman parte del programa instalado en los endpoints.

```powershell
python tools/diagnostics/check_repository_layout.py
python tools/diagnostics/check_standalone_release.py
python tools/diagnostics/audit_scanner_security.py --output-dir artifacts/audits/NUEVA_REVISION
```

La primera comprueba áreas, entradas del compilador, separación de importaciones y hash del EXE distribuido. La segunda verifica su política integrada sin iniciar sesión ni escanear hardware. La tercera utiliza escenarios simulados sobre el EXE distribuido y una compilación temporal de las fuentes, y ejecuta las regresiones.

`compare_release_binaries.py` consulta archivos de commits históricos. Sus rutas Git antiguas son intencionales y no deben traducirse al árbol actual. Los informes históricos en `docs/` también conservan sus rutas originales.

Guardar nuevas salidas locales bajo `artifacts/`. Ningún resultado equivale a una certificación de seguridad o a una aprobación de TI/SOC.
