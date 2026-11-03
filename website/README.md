# Web de APPTA

El paquete 1.6.16 incorpora TLS gestionado por Windows, respuestas de autenticación
limitadas y rotación de diagnósticos, conservando los criterios de los controles.
Consulta [Refuerzos de seguridad](../docs/SEGURIDAD-1.6.16.md).

La descarga 1.6.15 exige solo cuentas locales de usuario en Administradores y la
pertenencia de `4dm0ns1t3`. No cambia cuentas ni permisos.
Consulta [Administradores locales](../docs/ADMINISTRADORES-LOCALES-1.6.15.md).

La descarga 1.6.14 admite `MCP-INT-TEMP` sin cifrado como excepción explícita;
`MCP_INT_CORP` conserva el cifrado obligatorio. Consulta [Regla Wi-Fi](../docs/WIFI-TEMP-1.6.14.md).

La descarga 1.6.13 corrige el inicio del escaneo y la revalidación desde el EXE solo.
Usa el baseline integrado cuando no existe un JSON externo; si se suministra uno,
debe coincidir con esa versión. Consulta [Corrección de descarga](../docs/DESCARGA-EXE-1.6.13.md).

La descarga actual 1.6.11 mejora Wi-Fi, lista las actualizaciones pendientes con títulos
y KB e identifica la versión del servicio EMA instalado. Consulta [Detalles](../docs/WIFI-UPDATE-EMA-1.6.11.md).

La descarga 1.6.10 corrige la detección de agentes de seguridad y acepta MCP-INT-TEMP
como red alternativa. Consulta [Detalles de detección](../docs/DETECCION-SEGURIDAD-WIFI-1.6.10.md).

El directorio administrativo incluye Editar (nombre, apellido, rol y acceso) y Eliminar
con confirmación. Consulta [Gestión de usuarios](../docs/EDITAR-ELIMINAR-USUARIOS.md).

La versión 1.6.9 requiere nombre y apellido al crear cuentas y muestra esos datos en
el directorio y el PDF del escáner. El Worker comprueba Supabase tres veces al día.
Consulta [Comprobación y operadores](../docs/COMPROBACION-SUPABASE-Y-OPERADORES-1.6.9.md).

Next.js + Tailwind CSS para la interfaz, Supabase para las cuentas y un Cloudflare Worker para autorizar las descargas. La información es pública; el EXE requiere una cuenta activa y la administración requiere el rol admin.

## Desarrollo

Desde `website`, ejecuta `npm ci` y `npm run dev`. Abre http://localhost:3000.

## Cloudflare Workers (despliegue con Wrangler)

Si el registro muestra `npx wrangler deploy`, estás usando Workers Builds. Para ejecutar desde la raíz del repositorio, configura Settings > Build con:

- Directorio raíz: `/` (raíz del repositorio; deja el campo vacío si Cloudflare lo representa así)
- Comando de compilación: `npm ci --prefix website && npm run build --prefix website`
- Comando de despliegue: `npx wrangler deploy`
- Node.js: 22 o superior (`NODE_VERSION=22`)

El `wrangler.jsonc` de la raíz publica `website/out`. La compilación debe ejecutarse antes del despliegue. Si solo aparece «Executing user deploy command» en el registro, revisa que el comando de compilación se haya guardado. No cambies el directorio de assets a `website/public`: allí no está la página compilada.

También puedes ejecutar directamente desde `website` con esta configuración alternativa:

- Directorio raíz: `website`
- Comando de compilación: `npm run build`
- Comando de despliegue: `npm run deploy` (también funciona `npx wrangler deploy`)
- Node.js: 22 o superior (`NODE_VERSION=22`)

El archivo `wrangler.jsonc` publica `out` junto con el Worker de autorización. No necesita un servidor Next ni el adaptador OpenNext. El nombre configurado es `endpoint-validation-tool`: Wrangler exige nombres en minúsculas. Comprueba que coincida con el nombre del Worker en Cloudflare (no solamente el nombre del repositorio). Si renombras el Worker, actualiza también `name`. Workers Builds instala las dependencias en el directorio raíz del proyecto antes de compilar.

El empaquetado necesita `website`, `Assets` y los fuentes de `Endpoint-Validation-Tool-main`, incluidos configuración, pruebas, herramientas y audios. Requiere Endpoint-Validation-Tool-main/ApptaScanner.exe. No subas node_modules, out, Evidence ni Logs.

Comprobación local sin publicar: desde `website`, ejecuta `npm ci`, `npm run build` y `npm run deploy:check`.

Comprobación desde la raíz, sin publicar: ejecuta `npm ci --prefix website`, `npm run build --prefix website` y `npm exec --prefix website -- wrangler deploy --config ./wrangler.jsonc --dry-run`.

Los cambios locales no llegan a Cloudflare hasta guardarlos en un commit y publicarlos en la rama de GitHub conectada al Worker. Comprueba que el despliegue use ese commit, no uno anterior.

El error «Could not detect a directory containing static files» ocurre si se intenta desplegar desde el directorio equivocado sin configuración o si todavía no se ha generado `out`. Los comandos de compilación y despliegue son pasos separados en Workers Builds.

## Protección de las descargas

Ambas configuraciones Wrangler incluyen el binding `ASSETS` y `run_worker_first=true`.
El Worker verifica la identidad y el rol activo antes de servir el EXE o su SHA-256,
incluso por rutas directas o codificadas. La guía y las páginas informativas son públicas.
Publicar solamente `out` en Pages o un servidor estático omite esta protección.

## Identidad visual

Los logos originales de APPTA se guardan en `Assets`. El símbolo `icon-Appta.png` se utiliza en la cabecera, la vista de ejemplo y el icono PNG del navegador (`app/icon.png`). La portada utiliza `iconLH-Appta-Cfondo.png`; el pie de página presenta `iconLH-Appta.png` sin fondo sobre una superficie clara para conservar el contraste. No se alteran las imágenes. El proceso de compilación copia los logos a `public/brand`.

## Descarga para Windows

La descarga principal publica un EXE `ApptaScanner.exe` generado desde
`Endpoint-Validation-Tool-main`, con `Baseline.json` integrado en sus recursos.
No requiere descargar ese JSON por separado. Si el operador proporciona uno junto al
EXE, el escritorio comprueba que sea idéntico al integrado antes de escanear o revalidar.
No incluye Evidence ni Logs. La web ofrece la guía y el SHA-256 del ejecutable.

`npm run build` genera el EXE antes de exportar la web. El nombre incluye la
versión del baseline y un identificador de contenido. El ejecutable debe estar
incluido en Git para que la compilación de Cloudflare pueda empaquetarlo.

## Descarga personalizada (pausada)

Se conserva `components/DownloadConfigurator.tsx`, su lógica en
`lib/software-package.ts` y sus pruebas para poder recuperar la personalización.
La página actual no importa ni muestra ese componente. Un ZIP personalizado no es compatible con el baseline integrado: el escáner lo rechazará. Para cambiar requisitos hay que definirlos y recompilar. El siguiente apartado
describe el funcionamiento conservado, actualmente fuera de la interfaz.

La sección de descarga incluye un checklist de software adicional y un formulario para agregar aplicaciones con nombre, versión mínima opcional y obligatoriedad. El software predeterminado proviene de `Baseline.json`, se muestra bloqueado y se conserva íntegro. Las sugerencias adicionales están en `components/DownloadConfigurator.tsx`.

La web verifica el SHA-256 del ZIP estándar, lo abre en el navegador y genera un nuevo ZIP con `RequiredSoftware` ampliado. Conserva el ejecutable, la guía y todas las demás reglas. La versión de configuración incluye `-personalizado-` y un identificador de contenido para distinguirla en los reportes; también agrega `Software-personalizado.txt`. El formulario rechaza duplicados, nombres inválidos y versiones incompatibles con `System.Version` (entre 2 y 4 componentes numéricos). Permite hasta 40 aplicaciones adicionales.

Los datos del formulario no se envían a un servidor ni se guardan para otros usuarios. El paquete personalizado no contiene instaladores y no actualiza copias existentes. La interfaz actual requiere JavaScript e iniciar sesión para descargar el EXE estándar mediante el Worker.

Verificación: `npm test` comprueba la descarga de Windows real y la función
pausada de personalización con bytes simulados, sin utilizar ejecutables reales.
`npm run build` verifica la compilación de la web y la exportación estática.

## Actualizar el paquete

Mantén el ejecutable, Baseline.json y README.txt en `Endpoint-Validation-Tool-main` y los logos en
`Assets`. `npm run build` genera el EXE para Windows, su SHA-256, la guía y
los datos de descarga antes de exportar la web. El nombre contiene la versión
y un identificador de contenido. Retira los paquetes antiguos generados del
directorio público. Los archivos generados se excluyen de Git.

La versión visible procede del `BaselineVersion` de la carpeta de escritorio;
describe su configuración y no certifica un ejecutable. El EXE incluye esa
configuración sin modificarla. Evidence y Logs nunca se incluyen en la descarga.

Validación local: `npm run build` y `npm run typecheck`. Para verificar interfaz y descargas protegidas: `npm run preview` y abre `http://127.0.0.1:4179/`. Detén la vista previa antes de recompilar en Windows para liberar `out`. El servidor Next de desarrollo no ejecuta la API del Worker.

Documentación: https://nextjs.org/docs/app/guides/static-exports y https://developers.cloudflare.com/pages/framework-guides/nextjs/deploy-a-static-nextjs-site/

## Evaluación de la versión 1.6.8

La aprobación de TI es opcional. El paquete incluye 11 aplicaciones base obligatorias;
se retiraron SketchUp Viewer, Adobe AIR y Webex. `RequireCorporateStandard=false` permite
inventario de administradores/Windows y agentes sin un mínimo de versión configurado.
Los requisitos definidos y los errores de consulta siguen aplicándose.
El binario integra y verifica su baseline: modificarlo requiere
compilar una nueva versión. Firma el EXE antes de ejecutar npm run build para
que el ZIP incluya los bytes firmados. No recompiles después de firmar.
La evidencia se conserva en LOCALAPPDATA, con manifiestos de integridad.
Consulta ../docs/FIRMA-DIGITAL-GRATUITA.md y ../docs/CORRECCIONES-SEGURIDAD-1.6.0.md.

Para preparar escritorio y web desde la raíz en una operación, utiliza
Endpoint-Validation-Tool-main/Tools/prepare_release.ps1 -Thumbprint THUMBPRINT.
Comprueba el certificado antes de compilar, ejecuta las pruebas aisladas, firma y
empaqueta. Sin Thumbprint informa que la descarga está sin firma; no publica el sitio.

`WindowsUpdate.RequireFreshCatalog=false` permite OK en una consulta local completada
sin incumplimientos de pendientes/reinicio. El detalle indica que no se comprobó la vigencia
del catálogo; si se exige, una consulta solo local queda pendiente.
Consulta ../docs/REQUISITOS-OPCIONALES-1.6.6.md. Las revisiones 1.6.0 y 1.6.1 son históricas.

## Animaciones por sección

La portada combina entrada del título, movimiento orbital y una luz de escaneo en la
vista de ejemplo. Los controles aparecen en cascada; la guía despliega sus pasos,
los estados usan una entrada con escala, la descarga tiene un barrido de luz y las
preguntas frecuentes animan su apertura. Los logos del pie tienen entrada escalonada.

`components/PageMotion.tsx` observa la entrada en pantalla sin dependencias adicionales.
Las entradas se reproducen una vez y los efectos ambientales se pausan fuera de pantalla.
Se respeta `prefers-reduced-motion`, incluido cambiar esa preferencia durante la visita.
El contenido informativo sigue accesible sin JavaScript o IntersectionObserver y al
navegar con teclado. La descarga necesita JavaScript y una sesión activa.

El fondo compartido (`components/SiteBackground.tsx`) añade luces azules y cian
en movimiento y una cuadrícula desplazándose lentamente detrás de las secciones.
Usa gradientes CSS y transformaciones, sin canvas, imágenes ni librerías adicionales.
Es decorativo, no intercepta clics y se pausa al ocultar la pestaña. En móviles
reduce la intensidad de la cuadrícula; con reducir movimiento queda estático.

La descarga 1.6.8 requiere permisos administrativos efectivos al iniciar. El manifiesto
solicita UAC y el token se verifica antes de abrir la interfaz o escanear. Cualquier
cuenta administradora, local o de dominio, puede usarla con el proceso elevado.
La guía incluida explica el bloqueo de inicio si los permisos faltan o no se verifican.

## Inicio de sesión con Supabase

La cabecera utiliza `components/SupabaseAccount.tsx` y el SDK `@supabase/supabase-js`.
La URL y la clave publishable públicas están en `lib/supabase-config.ts`. El cliente
se inicia en el navegador y conserva la sesión en memoria; recargar exige iniciar sesión
otra vez. Las contraseñas y tokens no se registran ni se incluyen en la descarga.
Consulta [Configuración de Supabase](../docs/SUPABASE-WEB.md) para el estado remoto,
las verificaciones y el alcance del login, administración y escritorio.

El panel `/admin/` utiliza `components/AdminPanel.tsx` y la Edge Function
`appta-user-admin` para administrar cuentas. El API verifica Supabase Auth y el rol
activo en la base de datos en cada petición. Las credenciales privilegiadas permanecen
en el entorno de la función. Las migraciones y el despliegue se documentan en
`docs/SUPABASE-WEB.md`. El escritorio 1.6.8 también exige login con una cuenta activa
y registra al operador en el PDF y las evidencias.

La sesión se coordina mediante `SessionProvider.tsx`. El registro público está desactivado.
El panel permite crear cuentas, asignar roles y activar/desactivar usuarios; el último
administrador activo está protegido. Mi cuenta permite cambiar la contraseña propia.
MFA está aplazado por decisión del propietario.
