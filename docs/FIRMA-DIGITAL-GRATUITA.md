# Firma de APPTA con herramientas gratuitas

La firma Authenticode identifica al editor y detecta modificaciones del ejecutable.
No demuestra ausencia de vulnerabilidades ni garantiza cero avisos de SmartScreen o EDR.
La versión preparada aquí todavía está sin firmar: no se creó ni instaló ningún
certificado en el equipo corporativo durante la implementación.

## Preparación automatizada de la versión

Desde la raíz del repositorio, el siguiente comando ejecuta las pruebas aisladas,
compila el EXE, firma con el certificado seleccionado y genera la web con el ZIP:

```powershell
.\Endpoint-Validation-Tool-main\Tools\prepare_release.ps1 -Thumbprint 'THUMBPRINT_DEL_CERTIFICADO'
```

Para el certificado gratuito de laboratorio del ejemplo:

```powershell
.\Endpoint-Validation-Tool-main\Tools\prepare_release.ps1 -Thumbprint $scannerCert.Thumbprint
```

La comprobación del certificado ocurre antes de compilar. Si falta la clave privada,
el certificado está fuera de vigencia o no sirve para firma de código, se detiene antes
de reemplazar el EXE existente. Después de firmar no vuelve a compilar: compara el hash
del EXE antes y después del empaquetado y verifica el SHA-256 del ZIP exportado.

Sin `-Thumbprint`, prepara un paquete **sin firma** y lo indica expresamente. No crea
certificados, no instala confianza y no publica en GitHub ni Cloudflare. Solo ejecuta
pruebas con datos simulados; no inicia un escaneo completo del equipo.

```powershell
.\Endpoint-Validation-Tool-main\Tools\prepare_release.ps1
```

Para comprobar un certificado sin firmar ni compilar:

```powershell
.\Endpoint-Validation-Tool-main\Tools\sign_release.ps1 -Thumbprint 'THUMBPRINT_DEL_CERTIFICADO' -ValidateOnly
```

`-TimestampServer` es opcional y debe apuntar a un servidor aprobado por TI. La preparación
no incorpora un servidor público por defecto. Una firma NotTrusted se señala como tal:
no se transforma en Valid mediante cambios al almacén de confianza.

## Opción para uso corporativo

Solicita a TI un certificado de firma de código de su autoridad certificadora existente,
si la organización tiene ese servicio. Puede no requerir comprar un certificado nuevo.
TI debe administrar su confianza y aprobar la versión y el piloto. Un certificado interno
no se convierte automáticamente en confiable para usuarios externos a la organización.

## Opción gratuita para pruebas

En un equipo de laboratorio autorizado, abre Windows PowerShell 5.1 y crea un certificado
solo en el almacén personal del usuario. Utiliza tu identidad real; el ejemplo no declara
que Chinalco o Indra respalden el software.

```powershell
$scannerCert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=APPTA - Pruebas de desarrollo' -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(1)
$scannerCert.Thumbprint
```

Si una política corporativa bloquea los comandos o el script, solicita a TI que firme mediante su proceso autorizado; no uses ExecutionPolicy Bypass ni desactives controles. No ejecutes estas instrucciones en equipos administrados sin aprobación de TI. El certificado
es gratuito, pero autofirmado: Windows no confía en él de forma automática. Esta guía no
incluye importarlo en raíces de confianza, desactivar protecciones o cambiar políticas.
No compartas claves privadas ni las guardes en Git.

Después de compilar, desde la raíz del repositorio:

```powershell
python Endpoint-Validation-Tool-main/build.py
.\Endpoint-Validation-Tool-main\Tools\sign_release.ps1 -Thumbprint $scannerCert.Thumbprint
npm run build --prefix website
```

El script usa un certificado que tú seleccionas en `CurrentUser\My`. No crea certificados,
no instala confianza y no ejecuta el scanner. Con un certificado corporativo aprobado usa
su thumbprint. Si TI proporciona un servidor de sello de tiempo, puedes añadir:

```powershell
.\Endpoint-Validation-Tool-main\Tools\sign_release.ps1 -Thumbprint $scannerCert.Thumbprint -TimestampServer 'https://SERVIDOR-APROBADO-POR-TI'
```

El sello de tiempo hace una conexión de red; sin ese parámetro no se solicita un sello.
Sin sello de tiempo, la validez de la firma queda limitada por la vigencia del certificado.
La confianza y la validación pueden requerir acceso a los servicios de certificados según
las políticas del equipo.

Verificación:

```powershell
Get-AuthenticodeSignature -LiteralPath '.\Endpoint-Validation-Tool-main\EndpointReadinessScanner.exe'
Get-FileHash -Algorithm SHA256 -LiteralPath '.\Endpoint-Validation-Tool-main\EndpointReadinessScanner.exe'
```

Con certificado autofirmado puede aparecer `NotTrusted`. Comprueba también la identidad
del certificado: disponer de una firma y confiar en el editor son condiciones diferentes.
No recompiles después de firmar: compilar reemplaza el ejecutable y elimina la firma.
Genera el ZIP después de la firma para que su hash corresponda a los bytes distribuidos.

La confianza pública para una descarga general no se obtiene simplemente creando un
certificado autofirmado. La vía de Microsoft Store con MSIX tiene su propio proceso de
publicación y certificación; no equivale a firmar gratis este EXE elevado distribuido en ZIP.

Referencias oficiales:
- [Opciones de firma](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options)
- [New-SelfSignedCertificate](https://learn.microsoft.com/powershell/module/pki/new-selfsignedcertificate)
- [Set-AuthenticodeSignature](https://learn.microsoft.com/powershell/module/microsoft.powershell.security/set-authenticodesignature)

## Otras vías gratuitas sujetas a evaluación

Microsoft Store firma sin costo los paquetes MSIX que aprueba. Requiere adaptar el empaquetado
 y verificar la compatibilidad del funcionamiento y la elevación; no firma automáticamente este
 EXE del ZIP. Si se publica un instalador EXE/MSI en Store, el editor sigue siendo responsable
 de su firma Authenticode.

SignPath Foundation ofrece firma gratuita a proyectos de código abierto que acepta. No encontré
 un archivo LICENSE del proyecto en este repositorio; publicar el código en GitHub por sí solo
 no satisface su requisito de licencia OSI. Su política también limita herramientas de diagnóstico
 de vulnerabilidades: por el alcance de APPTA, su elegibilidad debe confirmarse con ellos.
 No se promete aceptación ni se cambió la licencia del proyecto.

- [Condiciones de SignPath Foundation](https://signpath.org/terms)
