"""Build with the Windows .NET Framework compiler; no shell scripts required."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--test', action='store_true')
parser.add_argument('--native-smoke', action='store_true')
args = parser.parse_args()
framework = Path(os.environ.get('WINDIR', r'C:\Windows')) / 'Microsoft.NET'
compiler = framework / 'Framework64/v4.0.30319/csc.exe'
if not compiler.exists():
    compiler = framework / 'Framework/v4.0.30319/csc.exe'
references = ['System.Windows.Forms', 'System.Drawing', 'System.Management',
              'System.ServiceProcess', 'System.Web.Extensions']
common = [str(compiler), '/nologo', '/codepage:65001'] + ['/r:' + r + '.dll' for r in references]
sources = [str(ROOT / name) for name in ['EndpointReadinessScanner.cs', 'NativeSecurityChecks.cs', 'ControlDetailsView.cs']]
if args.test or args.native_smoke:
    with tempfile.TemporaryDirectory(prefix='EndpointScannerTests_') as folder:
        output = Path(folder) / 'Tests.exe'
        subprocess.run(common + ['/target:exe', '/main:NativeChecksTests', '/out:' + str(output)]
                       + sources + [str(ROOT / 'Tests' / 'NativeChecksTests.cs')], cwd=ROOT, check=True)
        subprocess.run([str(output)] + (['--native-smoke'] if args.native_smoke else []), cwd=ROOT, check=True)
else:
    output = ROOT / 'EndpointReadinessScanner.exe'
    subprocess.run(common + ['/target:winexe', '/win32manifest:EndpointReadinessScanner.manifest',
                            '/out:' + str(output)] + sources, cwd=ROOT, check=True)
    print('Built:', output)
