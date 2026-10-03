"""Build with the Windows .NET Framework compiler; no shell scripts required."""
import argparse
import os
import json
import hashlib
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--pdf-preview', type=Path)
parser.add_argument('--test', action='store_true')
parser.add_argument('--native-smoke', action='store_true')
parser.add_argument('--voice-preview', type=Path, help='Render a sample announcement to a WAV file, without playing audio')
parser.add_argument('--output', type=Path, help='Build the executable at a different path when the current scanner is open')
args = parser.parse_args()
framework = Path(os.environ.get('WINDIR', r'C:\Windows')) / 'Microsoft.NET'
compiler = framework / 'Framework64/v4.0.30319/csc.exe'
if not compiler.exists():
    compiler = framework / 'Framework/v4.0.30319/csc.exe'
references = ['System.Windows.Forms', 'System.Drawing', 'System.Management',
              'System.ServiceProcess', 'System.Web.Extensions']
common = [str(compiler), '/nologo', '/codepage:65001'] + ['/r:' + r + '.dll' for r in references]
speech_candidates = list((framework / 'assembly' / 'GAC_MSIL' / 'System.Speech').glob('v4.0_*/System.Speech.dll'))
if not speech_candidates:
    raise RuntimeError('System.Speech.dll from .NET Framework 4.x is required to compile the application.')
common += ['/r:' + str(speech_candidates[0])]
for brand in ['Indra', 'Chalco']:
    common.append('/resource:' + str(ROOT / 'Assets' / (brand + '.png'))
                  + ',EndpointReadinessScanner.Brand.' + brand + '.png')
sources = [str(ROOT / name) for name in ['EndpointReadinessScanner.cs', 'NativeSecurityChecks.cs', 'ControlDetailsView.cs', 'ScanVoiceAnnouncer.cs', 'RecordedVoicePack.cs', 'ScanWorkflow.cs', 'PdfReportWriter.cs', 'PdfReportOpener.cs']]
voice_dir = ROOT / 'Audio' / 'Camila'
manifest = json.loads((voice_dir / 'manifest.json').read_text(encoding='utf-8'))
if len(manifest['clips']) != 49:
    raise RuntimeError('The complete 49-clip neural voice pack is required before building.')
for key, clip in manifest['clips'].items():
    path = voice_dir / (key + '.wav')
    if hashlib.sha256(path.read_bytes()).hexdigest() != clip['sha256']:
        raise RuntimeError('Voice recording hash mismatch: ' + key)
    common.append('/resource:' + str(path) + ',EndpointReadinessScanner.Voice.' + key + '.wav')
if args.test or args.native_smoke or args.voice_preview or args.pdf_preview:
    with tempfile.TemporaryDirectory(prefix='EndpointScannerTests_') as folder:
        output = Path(folder) / 'Tests.exe'
        subprocess.run(common + ['/target:exe', '/main:NativeChecksTests', '/out:' + str(output)]
                       + sources + [str(ROOT / 'Tests' / name) for name in ['NativeChecksTests.cs', 'ScanVoiceTests.cs', 'WorkflowTests.cs']], cwd=ROOT, check=True)
        command = [str(output)] + (['--native-smoke'] if args.native_smoke else [])
        if args.voice_preview:
            command += ['--voice-preview', str(args.voice_preview.resolve())]
        if args.pdf_preview:
            command += ['--pdf-preview', str(args.pdf_preview.resolve())]
        subprocess.run(command, cwd=ROOT, check=True)
else:
    output = args.output.resolve() if args.output else ROOT / 'APPTA.exe'
    output.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(common + ['/target:winexe', '/win32manifest:EndpointReadinessScanner.manifest',
                            '/out:' + str(output)] + sources, cwd=ROOT, check=True)
    print('Built:', output)
