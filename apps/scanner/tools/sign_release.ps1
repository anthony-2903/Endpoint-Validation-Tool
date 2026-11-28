[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$Thumbprint,
    [string]$Executable = (Join-Path $PSScriptRoot '..\..\..\artifacts\scanner\build\ApptaScanner.exe'),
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
if (-not $TimestampServer) { throw 'Indica un servidor de sello de tiempo aprobado por la organizacion.' }
$scannerSigningArgs = @{ LiteralPath = $scannerSigningPath; Certificate = $scannerSigningCert; HashAlgorithm = 'SHA256' }
if ($TimestampServer) {
    if ($TimestampServer -notmatch '^https?://[^\s]+$') { throw 'El servidor de sello de tiempo debe usar HTTP o HTTPS.' }
    $scannerSigningArgs.TimestampServer = $TimestampServer
}
$scannerSignature = Set-AuthenticodeSignature @scannerSigningArgs
$scannerVerifiedSignature = Get-AuthenticodeSignature -LiteralPath $scannerSigningPath
if (-not $scannerVerifiedSignature.SignerCertificate -or $scannerVerifiedSignature.SignerCertificate.Thumbprint -ne $scannerSigningCert.Thumbprint) { throw 'No se pudo confirmar la firma del archivo.' }
$scannerVerifiedSignature | Select-Object Status, StatusMessage, SignerCertificate
if ($scannerVerifiedSignature.Status -ne 'Valid') { throw ('La firma debe ser valida y confiable: ' + $scannerVerifiedSignature.StatusMessage) }
if (-not $scannerVerifiedSignature.TimeStamperCertificate) { throw 'La distribucion requiere un sello de tiempo verificable.' }
Get-FileHash -Algorithm SHA256 -LiteralPath $scannerSigningPath
Write-Output 'Firma verificada. Conserve el EXE firmado sin recompilar y prepare su manifiesto antes de promoverlo.'
