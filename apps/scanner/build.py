"""Build with the Windows .NET Framework compiler; no shell scripts required."""
import argparse
import os
import json
import hashlib
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
SOURCE_DIR = ROOT / 'src'
parser = argparse.ArgumentParser()
parser.add_argument('--pdf-preview', type=Path)
parser.add_argument('--ui-preview', type=Path, help='Render the interface with sample data, without scanning the computer')
parser.add_argument('--test', action='store_true')
parser.add_argument('--native-smoke', action='store_true')
parser.add_argument('--audio-smoke', action='store_true', help='Play a short voice sample and adjust its stream volume live')
parser.add_argument('--admins-smoke', action='store_true', help='Read local administrator membership and local account identities without changing accounts')
parser.add_argument('--updates-smoke', action='store_true', help='Read the local Windows Update catalog without installing or downloading updates')
parser.add_argument('--auth-live', action='store_true', help='Verify desktop authentication with process environment credentials; no scan')
parser.add_argument('--auth-settings-smoke', action='store_true', help='Verify TLS to public authentication settings without credentials or a scan')
parser.add_argument('--voice-preview', type=Path, help='Render a sample announcement to a WAV file, without playing audio')
parser.add_argument('--output', type=Path, help='Build the executable at a different path when the current scanner is open')
args = parser.parse_args()
framework = Path(os.environ.get('WINDIR', r'C:\Windows')) / 'Microsoft.NET'
compiler = framework / 'Framework64/v4.0.30319/csc.exe'
if not compiler.exists():
    compiler = framework / 'Framework/v4.0.30319/csc.exe'
references = ['System.Windows.Forms', 'System.Drawing', 'System.Management',
              'System.ServiceProcess', 'System.Web.Extensions', 'Microsoft.CSharp', 'System.Net.Http']
common = [str(compiler), '/nologo', '/codepage:65001'] + ['/r:' + r + '.dll' for r in references]
speech_candidates = list((framework / 'assembly' / 'GAC_MSIL' / 'System.Speech').glob('v4.0_*/System.Speech.dll'))
if not speech_candidates:
    raise RuntimeError('System.Speech.dll from .NET Framework 4.x is required to compile the application.')
common += ['/r:' + str(speech_candidates[0])]
sources = [str(SOURCE_DIR / name) for name in ['domain/ScanModels.cs', 'presentation/Controls.cs', 'application/Program.cs', 'presentation/ScannerForm.cs', 'infrastructure/windows/NativeSecurityChecks.cs', 'infrastructure/windows/WifiProfileReader.cs', 'infrastructure/windows/WindowsUpdateDetails.cs', 'infrastructure/windows/AgentInspection.cs', 'infrastructure/windows/SoftwareVerification.cs', 'infrastructure/windows/LocalAdminInspection.cs', 'presentation/ControlDetailsView.cs', 'presentation/ScanVoiceAnnouncer.cs', 'presentation/RecordedVoicePack.cs', 'application/ScanWorkflow.cs', 'infrastructure/reporting/PdfReportWriter.cs', 'infrastructure/desktop/PdfReportOpener.cs', 'application/SecurityPolicy.cs', 'infrastructure/reporting/EvidenceStore.cs', 'infrastructure/reporting/DiagnosticLog.cs', 'infrastructure/desktop/DesktopLauncher.cs', 'infrastructure/desktop/NativeWavePlayer.cs', 'infrastructure/windows/StartupAccess.cs', 'infrastructure/authentication/OperatorAuthentication.cs', 'presentation/OperatorLoginForm.cs', 'properties/AssemblyInfo.cs']]
common.append('/resource:' + str(ROOT / 'Baseline.json') + ',EndpointReadinessScanner.ApprovedBaseline.json')
icon_path = ROOT / 'resources' / 'APPTA.ico'
if not icon_path.is_file():
    raise RuntimeError('resources/APPTA.ico is required to build the application.')
common += ['/win32icon:' + str(icon_path), '/resource:' + str(icon_path) + ',EndpointReadinessScanner.AppIcon.ico']
for filename in ['APPTA-logo.png', 'Chinalco-logo.png', 'Indra-logo.png']:
    path = ROOT / 'resources' / filename
    if not path.is_file():
        raise RuntimeError('resources/' + filename + ' is required to build the application.')
    common.append('/resource:' + str(path) + ',EndpointReadinessScanner.Brand.' + filename)
voice_dir = ROOT / 'audio' / 'Camila'
manifest = json.loads((voice_dir / 'manifest.json').read_text(encoding='utf-8'))
if len(manifest['clips']) != 49:
    raise RuntimeError('The complete 49-clip neural voice pack is required before building.')
for key, clip in manifest['clips'].items():
    path = voice_dir / (key + '.wav')
    if hashlib.sha256(path.read_bytes()).hexdigest() != clip['sha256']:
        raise RuntimeError('Voice recording hash mismatch: ' + key)
    common.append('/resource:' + str(path) + ',EndpointReadinessScanner.Voice.' + key + '.wav')
if args.test or args.audio_smoke or args.native_smoke or args.admins_smoke or args.updates_smoke or args.auth_live or args.auth_settings_smoke or args.voice_preview or args.pdf_preview or args.ui_preview:
    with tempfile.TemporaryDirectory(prefix='EndpointScannerTests_') as folder:
        output = Path(folder) / 'Tests.exe'
        subprocess.run(common + ['/target:exe', '/main:NativeChecksTests', '/out:' + str(output)]
                       + sources + [str(ROOT / 'tests' / name) for name in ['NativeChecksTests.cs', 'ScanVoiceTests.cs', 'WorkflowTests.cs', 'SecurityTests.cs', 'OperatorAuthTests.cs', 'AgentInspectionTests.cs', 'MetadataDiagnosticsTests.cs', 'WifiPolicyTests.cs', 'LocalAdminTests.cs', 'HardeningTests.cs', 'ScannerCorrectionTests.cs']], cwd=ROOT, check=True)
        command = [str(output)] + (['--native-smoke'] if args.native_smoke else [])
        if args.audio_smoke:
            command += ['--audio-smoke']
        if args.admins_smoke:
            command += ['--admins-smoke']
        if args.auth_live:
            command += ['--auth-live']
        if args.auth_settings_smoke:
            command += ['--auth-settings-smoke']
        if args.updates_smoke:
            command += ['--updates-smoke']
        if args.voice_preview:
            command += ['--voice-preview', str(args.voice_preview.resolve())]
        if args.pdf_preview:
            command += ['--pdf-preview', str(args.pdf_preview.resolve())]
        if args.ui_preview:
            command += ['--ui-preview', str(args.ui_preview.resolve())]
        subprocess.run(command, cwd=ROOT, check=True)
else:
    output = args.output.resolve() if args.output else ROOT.parents[1] / 'artifacts' / 'scanner' / 'build' / 'ApptaScanner.exe'
    output.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(common + ['/target:winexe', '/win32manifest:' + str(SOURCE_DIR / 'properties/EndpointReadinessScanner.manifest'),
                            '/out:' + str(output)] + sources, cwd=ROOT, check=True)
    print('Built:', output)
