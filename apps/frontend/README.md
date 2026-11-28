# Frontend APPTA

Interfaz Next.js 16.4.6 con exportación estática. Esta área contiene páginas, componentes, sesión del navegador y preparación de recursos públicos. Los endpoints de descarga están en `backend/download-worker`; las funciones administrativas están en `backend/supabase`.

| Carpeta | Responsabilidad |
| --- | --- |
| `app` | Rutas y estilos de Next.js |
| `components` | Presentación, login, administración y descarga |
| `lib` | Adaptadores del navegador y utilidades de la interfaz |
| `scripts` | Preparación del paquete y verificaciones de desarrollo |
| `tests` | Pruebas del frontend y del contenido de los paquetes |
| `public` | Recursos públicos; marcas y descargas se generan al preparar |

Instalar desde la raíz con `npm ci`. No hay un lockfile independiente en esta carpeta.

```powershell
npm run dev
npm run test:frontend
npm run typecheck
npm run build
npm run preview
```

Estos comandos se ejecutan desde la raíz. `next dev` sirve la interfaz, pero no implementa la protección del Worker. Para probar descargas use `npm run preview` después de compilar.

`scripts/package-release.mjs` lee `apps/scanner/releases/release.json`, verifica el hash y el baseline del EXE y genera los recursos del frontend. El Worker consume el mismo manifiesto de distribución. La página pública no requiere login; descargar requiere una cuenta activa validada por el servidor.

El cliente Supabase recibe únicamente identificadores públicos desde `shared/config/supabase-public.ts`. Las claves administrativas permanecen en el entorno del backend. Los tokens del navegador se conservan en memoria, sin persistencia local de sesión.

El configurador personalizado y sus utilidades siguen fuera del flujo visible. No debe presentarse un ZIP con baseline modificado como compatible con la política integrada sin una compilación correspondiente.

## Guía para cambios del frontend

Modern Web Guidance está instalada localmente en `.agents/skills/modern-web-guidance/` y vinculada desde `AGENTS.md`. Su origen es [GoogleChrome/modern-web-guidance](https://github.com/GoogleChrome/modern-web-guidance); `skills-lock.json` conserva la revisión instalada. Las guías se consultan para HTML, CSS, accesibilidad y APIs del navegador antes de implementar cambios, junto con la documentación de Next.js.

Para actualizar o volver a instalar la skill, ejecutar desde esta carpeta:

```powershell
npx modern-web-guidance@latest install
```

Las guías de terceros conservan su contenido original. El proyecto de origen documenta las licencias de su código y documentación en [su información de licencia](https://github.com/GoogleChrome/modern-web-guidance#license). Esta instalación incorpora instrucciones de desarrollo, no una dependencia del código servido al navegador.
