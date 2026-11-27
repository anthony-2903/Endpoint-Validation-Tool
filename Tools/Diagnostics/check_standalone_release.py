"""Check the released EXE's configuration loader in an EXE-only download folder.

Loads only the configuration type, without opening the UI, authenticating, scanning
hardware, changing Windows settings or generating user evidence.
"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

REPOSITORY = Path(__file__).resolve().parents[2]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('executable', nargs='?', type=Path,
                    default=REPOSITORY / 'Endpoint-Validation-Tool-main' / 'ApptaScanner.exe')
args = parser.parse_args()
executable = args.executable.resolve(strict=True)
framework = Path(os.environ.get('WINDIR', r'C:\Windows')) / 'Microsoft.NET'
compiler = framework / 'Framework64/v4.0.30319/csc.exe'
if not compiler.exists():
    compiler = framework / 'Framework/v4.0.30319/csc.exe'

PROBE = r'''
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

class StandaloneConfigurationCheck {
  static int Main(string[] args) {
    try {
      string file = Path.GetFullPath(args[0]);
      string directory = Path.GetDirectoryName(file);
      if (Directory.GetFiles(directory).Length != 1 || File.Exists(Path.Combine(directory, "Baseline.json")))
        throw new Exception("The download fixture must contain only the released executable.");
      Assembly assembly = Assembly.LoadFile(file);
      Type policy = assembly.GetType("EndpointReadinessScanner.SecurityPolicy", true);
      BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
      MethodInfo load = policy.GetMethod("ReadBaseline", flags);
      if (load == null) throw new Exception("This release does not support EXE-only configuration loading.");
      byte[] bytes = (byte[])load.Invoke(null, new object[] { directory });
      policy.GetMethod("VerifyBaseline", flags).Invoke(null, new object[] {
        bytes, policy.GetMethod("ApprovedBaselineHash", flags).Invoke(null, null)
      });
      string json = Encoding.UTF8.GetString(bytes).TrimStart('\ufeff');
      var serializer = new JavaScriptSerializer();
      object baseline = serializer.Deserialize(json, assembly.GetType("EndpointReadinessScanner.Baseline", true));
      policy.GetMethod("Validate", flags).Invoke(null, new[] { baseline });
      var values = serializer.Deserialize<Dictionary<string, object>>(json);
      string version = (string)values["BaselineVersion"];
      if (string.IsNullOrWhiteSpace(version)) throw new Exception("The embedded policy has no version.");
      // Scanner fixes can preserve an unchanged policy version. The embedded
      // resource/hash, not equality of these independent versions, pins it.
      byte[] repeated = (byte[])load.Invoke(null, new object[] { directory });
      if (Convert.ToBase64String(bytes) != Convert.ToBase64String(repeated))
        throw new Exception("The revalidation loader returned different configuration.");
      if (Directory.GetFiles(directory).Length != 1)
        throw new Exception("The loader unexpectedly created companion files.");
      Console.WriteLine("PASS: EXE " + assembly.GetName().Version.ToString(3) + " loads and validates policy " + version + " twice with no external JSON.");
      return 0;
    } catch (Exception error) {
      while (error.InnerException != null) error = error.InnerException;
      Console.Error.WriteLine("FAIL: " + error.Message);
      return 1;
    }
  }
}
'''

with tempfile.TemporaryDirectory(prefix='ApptaStandaloneRelease_') as folder:
    temporary = Path(folder)
    download = temporary / 'download'
    download.mkdir()
    target = download / executable.name
    shutil.copyfile(executable, target)
    source = temporary / 'StandaloneConfigurationCheck.cs'
    source.write_text(PROBE, encoding='utf-8')
    probe = temporary / 'StandaloneConfigurationCheck.exe'
    subprocess.run([str(compiler), '/nologo', '/r:System.Web.Extensions.dll',
                    '/out:' + str(probe), str(source)], check=True)
    subprocess.run([str(probe), str(target)], cwd=download, check=True)
