# Inicio de sesión de APPTA con Auth0

La web estática Next.js integra `@auth0/auth0-react` con un proveedor cliente,
inicio de sesión por redirección, un diálogo de cuenta y cierre de sesión.
Auth0 procesa las contraseñas. El sitio no almacena listas de usuarios ni claves
administrativas. El SDK gestiona PKCE, state, nonce y el intercambio del código.
Los tokens utilizan caché en memoria; no se configura persistencia en localStorage
ni se solicita un refresh token. El SDK conserva su estado temporal de transacción
en sessionStorage para completar la redirección. El diálogo muestra nombre y correo,
sin tokens ni objetos de sesión completos.

## Configuración pública

`website/lib/auth-config.ts` contiene los identificadores públicos proporcionados:

- Domain: `dev-vskh1dfhggvrupc0.us.auth0.com`
- Client ID web: `Ntwmi0Vq3C12MaTFpapvif88GQ1AQXqW`
- Producción: `https://endpoint-validation-tool.anthony-janampa.workers.dev`

La aplicación registrada debe ser una Single Page Application. La página del ejemplo
de Vite en el puerto 5173 no es el proyecto de APPTA. No se usa el SDK Next.js de
servidor porque la web actual se exporta estáticamente.

## URLs que debes guardar en Auth0

En Applications > Applications > Appta Web > Settings configura:

**Allowed Callback URLs** y **Allowed Logout URLs** (los mismos cuatro valores):

```text
https://endpoint-validation-tool.anthony-janampa.workers.dev/
http://127.0.0.1:4179/
http://127.0.0.1:3000/
http://localhost:3000/
```

**Allowed Web Origins** (sin barra final):

```text
https://endpoint-validation-tool.anthony-janampa.workers.dev
http://127.0.0.1:4179
http://127.0.0.1:3000
http://localhost:3000
```

Guarda los cambios y habilita la conexión de usuarios para Appta Web. Para cuentas
creadas exclusivamente por el administrador, activa Disable Sign Ups en la conexión
Database y habilita solo las conexiones de identidad previstas. Ocultar un botón
de registro en la web no impide por sí solo el registro en el proveedor.

## Alcance y siguientes pasos

Este cambio integra la sesión de la web. La descarga estática actual sigue siendo
pública y no queda protegida por mostrar u ocultar controles de interfaz.
El panel de administración y la autorización de operaciones requieren la API
protegida en Workers, sus permisos y credenciales de Management API en secretos.
No se incorporan esas credenciales a la web ni al ejecutable.

El inicio de sesión del escritorio requiere otra aplicación Auth0 de tipo Native,
habilitada para la misma conexión de usuarios. Su Client ID es independiente.
La autorización de APPTA no concede permisos administrativos de Windows.

La prueba con una cuenta real necesita que el propietario configure las URLs y la
conexión en su tenant. Las pruebas locales no crean cuentas, no introducen contraseñas
y no publican cambios en Cloudflare.

Referencias oficiales:
- https://auth0.com/docs/quickstart/spa/react
- https://auth0.com/docs/get-started/authentication-and-authorization-flow/authorization-code-flow-with-pkce
- https://support.auth0.com/center/s/article/Disable-Signups-at-Connection-Level

## Validación local

Pasaron 9 pruebas web y TypeScript. La exportación estática compiló correctamente.
Se comprobaron la cabecera y la descarga a 1440, 390 y 320 px sin desbordamiento.
El SDK generó solicitudes Authorization Code con PKCE S256, state, nonce y el
callback local correcto; el destino se interceptó en la prueba, sin introducir
credenciales. Una redirección con código/state inventados se rechazó y limpió la URL,
sin crear una sesión. Sin JavaScript siguen visibles el contenido público y la descarga,
y se muestra la indicación para activar JavaScript al iniciar sesión.

El inicio/cierre de sesión con una cuenta real queda pendiente de guardar las URLs
permitidas y habilitar la conexión de usuarios en el tenant.
