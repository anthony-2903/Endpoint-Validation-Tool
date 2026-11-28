[CmdletBinding()]
param(
    [ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$Thumbprint,
    [string]$TimestampServer
)
$ErrorActionPreference = 'Stop'
$scannerProject = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$scannerRepository = (Resolve-Path -LiteralPath (Join-Path $scannerProject '..\..')).Path
$scannerSigningScript = Join-Path $PSScriptRoot 'sign_release.ps1'
$scannerExecutable = Join-Path $scannerRepository 'artifacts\scanner\build\ApptaScanner.exe'
if ($TimestampServer -and -not $Thumbprint) { throw 'TimestampServer requiere un certificado con Thumbprint.' }
if ($Thumbprint -and -not $TimestampServer) { throw 'La candidata firmada requiere un servidor de sello de tiempo aprobado.' }
if ($TimestampServer -and $TimestampServer -notmatch '^https?://[^\s]+$') { throw 'El sello de tiempo debe usar HTTP o HTTPS.' }
if ($Thumbprint) { & $scannerSigningScript -Thumbprint $Thumbprint -ValidateOnly | Out-Null }
$scannerPython = Get-Command python -CommandType Application -ErrorAction Stop | Select-Object -First 1
function Invoke-ScannerBuildStep {
    param([string[]]$ScannerArguments)
    & $scannerPython.Source @ScannerArguments
    if ($LASTEXITCODE -ne 0) { throw ('Falló la preparación de la candidata: código ' + $LASTEXITCODE) }
}
Push-Location -LiteralPath $scannerRepository
try {
    Invoke-ScannerBuildStep -ScannerArguments @('apps/scanner/build.py', '--test')
    Invoke-ScannerBuildStep -ScannerArguments @('apps/scanner/build.py')
    Invoke-ScannerBuildStep -ScannerArguments @('tools/diagnostics/check_standalone_release.py', $scannerExecutable)
    if ($Thumbprint) {
        $scannerSignParameters = @{ Thumbprint = $Thumbprint; Executable = $scannerExecutable }
        if ($TimestampServer) { $scannerSignParameters.TimestampServer = $TimestampServer }
        & $scannerSigningScript @scannerSignParameters
    }
    $scannerSignature = Get-AuthenticodeSignature -LiteralPath $scannerExecutable
    if ($Thumbprint -and $scannerSignature.Status -ne 'Valid') { throw 'La firma no pudo verificarse.' }
    if (-not $Thumbprint -and $scannerSignature.Status -ne 'NotSigned') { throw 'Estado inesperado de firma.' }
    Write-Output ('Candidata: ' + $scannerExecutable)
    Write-Output ('Firma: ' + $scannerSignature.Status)
    Get-FileHash -Algorithm SHA256 -LiteralPath $scannerExecutable
    Write-Output 'La distribución aprobada no fue reemplazada. Promover una candidata requiere actualizar releases/release.json y verificar el paquete.'
} finally { Pop-Location }
