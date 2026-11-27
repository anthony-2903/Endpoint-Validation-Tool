"""Run isolated security probes against the released scanner and current sources.

No endpoint scan, login, network request or registry write is performed. The
probe uses reflection and synthetic inventories to characterize actual behavior;
exit zero means probes completed, not that the scanner is free of security risks.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
DESKTOP = ROOT / "Endpoint-Validation-Tool-main"
PROBE = Path(__file__).with_name("ScannerSecurityProbe.cs")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    output = args.output_dir.resolve()
    output.mkdir(parents=True, exist_ok=True)
    framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET"
    compiler = framework / "Framework64/v4.0.30319/csc.exe"
    if not compiler.is_file():
        compiler = framework / "Framework/v4.0.30319/csc.exe"

    def run(command, log):
        result = subprocess.run([str(arg) for arg in command], cwd=ROOT,
                                capture_output=True, encoding="utf-8", errors="replace", timeout=180)
        (output / log).write_text(result.stdout + result.stderr, encoding="utf-8")
        if result.returncode:
            raise RuntimeError(f"Audit step failed ({result.returncode}); see {output / log}")
        return result.stdout

    results = {}
    with tempfile.TemporaryDirectory(prefix="ApptaIsolatedSecurityAudit_") as directory:
        temporary = Path(directory).resolve()
        # Cleanup is confined to the explicitly allocated temporary directory.
        if temporary.parent != Path(tempfile.gettempdir()).resolve() or not temporary.name.startswith("ApptaIsolatedSecurityAudit_"):
            raise RuntimeError("Unexpected audit temporary path")
        harness = temporary / "ScannerSecurityProbe.exe"
        run([compiler, "/nologo", "/codepage:65001", "/target:exe", "/r:System.Windows.Forms.dll",
             "/r:System.Web.Extensions.dll", "/out:" + str(harness), PROBE], "probe-compilation.log")
        source_exe = temporary / "CurrentSource.exe"
        run([sys.executable, DESKTOP / "build.py", "--output", source_exe], "source-compilation.log")
        for label, executable in [("released", DESKTOP / "ApptaScanner.exe"), ("current_sources", source_exe)]:
            fixture = temporary / label
            fixture.mkdir()
            stdout = run([harness, executable.resolve(), fixture], label + "-probe.log")
            record = json.loads(stdout)
            record["sha256"] = hashlib.sha256(executable.read_bytes()).hexdigest()
            results[label] = record
    run([sys.executable, DESKTOP / "build.py", "--test"], "desktop-regression.log")
    (output / "scanner-probes.json").write_text(json.dumps(results, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(results, ensure_ascii=False, indent=2))
    print("Existing desktop regression suite also completed successfully.")


if __name__ == "__main__":
    main()
