[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$Thumbprint,
    [string]$Executable = (Join-Path $PSScriptRoot '..\EndpointReadinessScanner.exe'),
    [string]$TimestampServer,
    [switch]$ValidateOnly
)
$ErrorActionPreference = 'Stop'
$scannerSigningCert = Get-Item -LiteralPath ("Cert:\CurrentUser\My\" + $Thumbprint)
if (-not $scannerSigningCert.HasPrivateKey) { throw 'El certificado no tiene una clave privada disponible.' }
if ($scannerSigningCert.NotBefore -gt (Get-Date) -or $scannerSigningCert.NotAfter -le (Get-Date)) { throw 'El certificado no está vigente.' }
$scannerSigningEku = @($scannerSigningCert.EnhancedKeyUsageList | ForEach-Object { [string]$_.ObjectId })
if ($scannerSigningEku -notcontains '1.3.6.1.5.5.7.3.3') { throw 'Se requiere un certificado de firma de código.' }
if ($ValidateOnly) {
    $scannerSigningCert | Select-Object Thumbprint, Subject, NotBefore, NotAfter
    return
}
$scannerSigningPath = (Resolve-Path -LiteralPath $Executable).Path
if ((Split-Path -Leaf $scannerSigningPath) -notmatch '(?i)\.exe$') { throw 'Indica el ejecutable que deseas firmar.' }
$scannerSigningArgs = @{ LiteralPath = $scannerSigningPath; Certificate = $scannerSigningCert; HashAlgorithm = 'SHA256' }
if ($TimestampServer) {
    if ($TimestampServer -notmatch '^https?://[^\s]+$') { throw 'El servidor de sello de tiempo debe usar HTTP o HTTPS.' }
    $scannerSigningArgs.TimestampServer = $TimestampServer
}
$scannerSignature = Set-AuthenticodeSignature @scannerSigningArgs
$scannerVerifiedSignature = Get-AuthenticodeSignature -LiteralPath $scannerSigningPath
if (-not $scannerVerifiedSignature.SignerCertificate -or $scannerVerifiedSignature.SignerCertificate.Thumbprint -ne $scannerSigningCert.Thumbprint) { throw 'No se pudo confirmar la firma del archivo.' }
$scannerVerifiedSignature | Select-Object Status, StatusMessage, SignerCertificate
if ($scannerVerifiedSignature.Status -notin @('Valid', 'NotTrusted')) { throw ('No se pudo validar la integridad de la firma: ' + $scannerVerifiedSignature.StatusMessage) }
if ($scannerVerifiedSignature.Status -ne 'Valid') { Write-Warning 'La firma no es confiable en este equipo. Un certificado autofirmado necesita confianza administrada por TI; este script no instala raíces ni cambia políticas.' }
Get-FileHash -Algorithm SHA256 -LiteralPath $scannerSigningPath
Write-Output 'La firma cambia el hash del ejecutable. Vuelve a generar el ZIP con npm run build --prefix website, sin recompilar después de firmar.'
