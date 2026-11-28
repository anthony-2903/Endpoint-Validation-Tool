# Recursos compartidos

`config/supabase-public.ts` contiene la URL y clave publicable del proyecto que consumen frontend y Worker. Son identificadores públicos, no credenciales administrativas. Los mensajes de presentación permanecen en el frontend.

`branding/` conserva los logos fuente usados para recursos web y el generador de iconos del escritorio. Las imágenes integradas en el EXE están en `apps/scanner/resources/`.

No agregar claves privadas, service_role, contraseñas ni tokens a esta área. La configuración compartida no implica compartir secretos entre los componentes.
