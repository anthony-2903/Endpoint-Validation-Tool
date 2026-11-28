# Backend de descargas

Cloudflare Worker que verifica identidad y rol activo antes de servir el ejecutable o su SHA-256. También ejecuta una consulta programada de disponibilidad de la base de datos. La página informativa estática sigue siendo pública.

- `src/index.ts`: endpoints y tarea programada.
- `tests/`: autorización, rutas directas/codificadas, configuración y comprobación programada.
- `wrangler.jsonc`: despliegue desde esta área; usa los recursos compilados del frontend.
- `tsconfig.json`: comprobación de tipos independiente del frontend.

Desde la raíz:

```powershell
npm run test:worker
npm run typecheck
npm run build
npm run deploy:check
npm run preview
```

El `wrangler.jsonc` de la raíz apunta a la misma implementación para herramientas que despliegan desde el repositorio. Las pruebas comprueban en ambas configuraciones `run_worker_first`, binding de recursos y programación. El manifiesto del artefacto vive en `apps/scanner/releases/release.json`; los identificadores públicos de Supabase están en `shared/config`.

No existe una ruta de servidor Next.js en este despliegue. La descarga se autoriza aquí y no por ocultar un botón del frontend. Las pruebas usan respuestas simuladas de Supabase y no sustituyen la verificación de sus permisos remotos.
