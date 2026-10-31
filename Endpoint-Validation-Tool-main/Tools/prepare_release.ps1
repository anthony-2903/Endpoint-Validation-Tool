[CmdletBinding()]
param(
    [ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$Thumbprint,
    [string]$TimestampServer
)
$ErrorActionPreference = 'Stop'
$scannerProject = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$scannerRepository = (Resolve-Path -LiteralPath (Join-Path $scannerProject '..')).Path
$scannerSigningScript = Join-Path $PSScriptRoot 'sign_release.ps1'
$scannerExecutable = Join-Path $scannerProject 'ApptaScanner.exe'
if ($TimestampServer -and -not $Thumbprint) { throw 'TimestampServer requiere seleccionar un certificado con Thumbprint.' }
if ($TimestampServer -and $TimestampServer -notmatch '^https?://[^\s]+$') { throw 'El servidor de sello de tiempo debe usar HTTP o HTTPS.' }
# Validate signing material before compiling, so a missing certificate does not replace an existing signed EXE.
if ($Thumbprint) { & $scannerSigningScript -Thumbprint $Thumbprint -ValidateOnly | Out-Null }
$scannerPython = Get-Command python -CommandType Application -ErrorAction Stop | Select-Object -First 1
$scannerNpm = Get-Command npm.cmd -CommandType Application -ErrorAction Stop | Select-Object -First 1
function Invoke-ScannerBuildStep {
    param([string]$ScannerCommand, [string[]]$ScannerArguments)
    & $ScannerCommand @ScannerArguments
    if ($LASTEXITCODE -ne 0) { throw ('Falló la preparación de la versión: ' + $ScannerCommand + ', código ' + $LASTEXITCODE) }
}
Push-Location -LiteralPath $scannerRepository
try {
    Invoke-ScannerBuildStep -ScannerCommand $scannerPython.Source -ScannerArguments @('Endpoint-Validation-Tool-main/build.py', '--test')
    Invoke-ScannerBuildStep -ScannerCommand $scannerPython.Source -ScannerArguments @('Endpoint-Validation-Tool-main/build.py')
    Invoke-ScannerBuildStep -ScannerCommand $scannerPython.Source -ScannerArguments @('Tools/Diagnostics/check_standalone_release.py')
    if ($Thumbprint) {
        $scannerSignParameters = @{ Thumbprint = $Thumbprint; Executable = $scannerExecutable }
        if ($TimestampServer) { $scannerSignParameters.TimestampServer = $TimestampServer }
        & $scannerSigningScript @scannerSignParameters
    }
    $scannerSignatureBeforePackaging = Get-AuthenticodeSignature -LiteralPath $scannerExecutable
    if ($Thumbprint -and $scannerSignatureBeforePackaging.Status -notin @('Valid', 'NotTrusted')) { throw 'La firma no pudo verificarse; no se preparará el ZIP.' }
    if (-not $Thumbprint -and $scannerSignatureBeforePackaging.Status -ne 'NotSigned') { throw 'Estado inesperado de firma después de compilar.' }
    $scannerExecutableHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $scannerExecutable).Hash
    Invoke-ScannerBuildStep -ScannerCommand $scannerNpm.Source -ScannerArguments @('test', '--prefix', 'website')
    Invoke-ScannerBuildStep -ScannerCommand $scannerNpm.Source -ScannerArguments @('run', 'build', '--prefix', 'website')
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $scannerExecutable).Hash -ne $scannerExecutableHash) { throw 'El ejecutable cambió durante el empaquetado.' }
    $scannerRelease = Get-Content -LiteralPath (Join-Path $scannerRepository 'website\app\release.json') -Raw | ConvertFrom-Json
    $scannerPackage = Join-Path (Join-Path $scannerRepository 'website\out\downloads') $scannerRelease.name
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $scannerPackage).Hash -ne $scannerRelease.sha256) { throw 'El hash del ZIP exportado no coincide.' }
    Write-Output ('Versión preparada: ' + $scannerRelease.version)
    Write-Output ('Firma: ' + $scannerSignatureBeforePackaging.Status)
    Write-Output ('ZIP: ' + $scannerPackage)
    Write-Output ('SHA-256 del ZIP: ' + $scannerRelease.sha256)
    if (-not $Thumbprint) { Write-Warning 'Se preparó un paquete SIN FIRMA. Para firmarlo selecciona un certificado y repite este comando con -Thumbprint.' }
    if ($scannerSignatureBeforePackaging.Status -eq 'NotTrusted') { Write-Warning 'La firma está presente, pero no es confiable para este equipo. El paquete es para pruebas; no demuestra confianza pública.' }
} finally { Pop-Location }
