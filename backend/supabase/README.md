# Backend Supabase

Configuración local, migraciones SQL y función administrativa de APPTA. El código del navegador y del Worker no reside en esta carpeta.

- `functions/appta-user-admin/`: altas y administración de usuarios con validación del actor en servidor.
- `migrations/`: tablas, RLS y operaciones SQL administrativas.
- `tests/`: simulaciones de creación, edición, eliminación y control de roles.
- `config.toml`: configuración para desarrollo y herramientas Supabase; no es una exportación del estado de producción.

Desde la raíz:

```powershell
npm run test:admin
supabase --workdir backend status
```

Los comandos de Supabase se ejecutan con `backend` como directorio de trabajo porque contiene la carpeta `supabase/` requerida por su CLI. Publicar funciones o aplicar migraciones es un paso separado; la reorganización no ejecuta ninguna operación remota.

La función obtiene `SUPABASE_SERVICE_ROLE_KEY` del entorno del servidor. No colocar ese valor en frontend, recursos compartidos, fuentes del EXE o archivos versionados. Las pruebas actuales simulan el SDK; falta validar permisos efectivos y migraciones en una base de laboratorio autorizada.
