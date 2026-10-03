# Web de APPTA

Next.js + Tailwind CSS. Sitio estático con documentación y descarga del código fuente.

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

El archivo `wrangler.jsonc` publica los archivos estáticos de `out`. No necesita un servidor ni el adaptador OpenNext. El nombre configurado es `endpoint-validation-tool`: Wrangler exige nombres en minúsculas. Comprueba que coincida con el nombre del Worker en Cloudflare (no solamente el nombre del repositorio). Si renombras el Worker, actualiza también `name`. Workers Builds instala las dependencias en el directorio raíz del proyecto antes de compilar.

El empaquetado necesita `website`, `Assets` y los fuentes de `Endpoint-Validation-Tool-main`, incluidos configuración, pruebas, herramientas y audios. No requiere un ejecutable. No subas node_modules, out, Evidence ni Logs.

Comprobación local sin publicar: desde `website`, ejecuta `npm ci`, `npm run build` y `npm run deploy:check`.

Comprobación desde la raíz, sin publicar: ejecuta `npm ci --prefix website`, `npm run build --prefix website` y `npm exec --prefix website -- wrangler deploy --config ./wrangler.jsonc --dry-run`.

Los cambios locales no llegan a Cloudflare hasta guardarlos en un commit y publicarlos en la rama de GitHub conectada al Worker. Comprueba que el despliegue use ese commit, no uno anterior.

El error «Could not detect a directory containing static files» ocurre si se intenta desplegar desde el directorio equivocado sin configuración o si todavía no se ha generado `out`. Los comandos de compilación y despliegue son pasos separados en Workers Builds.

## Cloudflare Pages (alternativa)

Conecta este repositorio y utiliza:

- Directorio raíz: `website`
- Comando de compilación: `npm run build`
- Directorio de salida: `out`
- Node.js: 22 o superior (`NODE_VERSION=22`)

No necesita servidor Next.js ni credenciales de ServiceDesk.

## Identidad visual

Los logos originales de APPTA se guardan en `Assets`. El símbolo `icon-Appta.png` se utiliza en la cabecera, la vista de ejemplo y el icono PNG del navegador (`app/icon.png`). La portada utiliza `iconLH-Appta-Cfondo.png`; el pie de página presenta `iconLH-Appta.png` sin fondo sobre una superficie clara para conservar el contraste. No se alteran las imágenes. El proceso de compilación copia los logos a `public/brand`.

## Descarga del código fuente

La página muestra `components/DownloadSection.tsx`, con descarga de fuentes,
guía del proyecto y archivo SHA-256. El checklist y el formulario están ocultos.
El empaquetado toma exclusivamente la selección de fuentes y recursos de
`Endpoint-Validation-Tool-main`, conservando esa carpeta dentro del ZIP.

Se incluyen `src`, `Tests`, las herramientas Python de `Tools`, los WAV y
manifiestos de `Audio/Camila`, `build.py`, `Baseline.json`, `README.txt` y la
configuración del proyecto. Se excluyen los ejecutables, Evidence, Logs,
dependencias, carpetas de compilación y archivos fuera de las extensiones
permitidas. El archivo es para desarrollo, no para ejecutar directamente APPTA.

## Descarga personalizada (pausada)

Se conserva `components/DownloadConfigurator.tsx`, su lógica en
`lib/software-package.ts` y sus pruebas para poder recuperar la personalización.
La página actual no importa ni muestra ese componente. El siguiente apartado
describe el funcionamiento conservado, actualmente fuera de la interfaz.

La sección de descarga incluye un checklist de software adicional y un formulario para agregar aplicaciones con nombre, versión mínima opcional y obligatoriedad. El software predeterminado proviene de `Baseline.json`, se muestra bloqueado y se conserva íntegro. Las sugerencias adicionales están en `components/DownloadConfigurator.tsx`.

La web verifica el SHA-256 del ZIP estándar, lo abre en el navegador y genera un nuevo ZIP con `RequiredSoftware` ampliado. Conserva el ejecutable, la guía y todas las demás reglas. La versión de configuración incluye `-personalizado-` y un identificador de contenido para distinguirla en los reportes; también agrega `Software-personalizado.txt`. El formulario rechaza duplicados, nombres inválidos y versiones incompatibles con `System.Version` (entre 2 y 4 componentes numéricos). Permite hasta 40 aplicaciones adicionales.

Los datos del formulario no se envían a un servidor ni se guardan para otros usuarios. El paquete personalizado no contiene instaladores y no actualiza copias existentes. Sigue siendo un sitio estático compatible con Cloudflare Workers. Sin JavaScript, se mantiene disponible el ZIP estándar.

Verificación: `npm test` comprueba la descarga de fuentes real y la función
pausada de personalización con bytes simulados, sin utilizar ejecutables reales.
`npm run build` verifica la compilación de la web y la exportación estática.

## Actualizar el paquete

Mantén los fuentes y recursos en `Endpoint-Validation-Tool-main` y los logos en
`Assets`. `npm run build` genera el ZIP del código fuente, su SHA-256, la guía y
los datos de descarga antes de exportar la web. El nombre contiene la versión
y un identificador de contenido. Retira los paquetes antiguos generados del
directorio público. Los archivos generados se excluyen de Git.

La versión visible procede del `BaselineVersion` de la carpeta de escritorio;
describe su configuración y no certifica un ejecutable. El ZIP incluye esa
configuración sin modificarla. Evidence y Logs nunca se incluyen en la descarga.

Validación local: `npm run build` y `npm run typecheck`. Para previsualizar el resultado estático: `npx serve out`.

Documentación: https://nextjs.org/docs/app/guides/static-exports y https://developers.cloudflare.com/pages/framework-guides/nextjs/deploy-a-static-nextjs-site/
