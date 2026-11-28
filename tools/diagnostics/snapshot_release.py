"""Preserve a verified release bundle without replacing the distributed executable."""
import argparse
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def snapshot(repository=ROOT, destination=None):
    scanner = repository / "apps/scanner"
    manifest = json.loads((scanner / "releases/release.json").read_text(encoding="utf-8"))
    if manifest["file"] != "ApptaScanner.exe":
        raise ValueError("Unexpected release filename")
    executable = scanner / "releases" / manifest["file"]
    baseline = scanner / "Baseline.json"
    data = executable.read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    if digest != manifest["sha256"] or baseline.read_bytes() not in data:
        raise ValueError("Release hash or embedded baseline mismatch")
    if json.loads(baseline.read_text(encoding="utf-8"))["BaselineVersion"] != manifest["baselineVersion"]:
        raise ValueError("Release policy mismatch")
    folder = (destination or repository / "artifacts/scanner/release-history") / (manifest["version"] + "-" + digest)
    files = {"ApptaScanner.exe": data, "Baseline.json": baseline.read_bytes(),
             "release.json": (scanner / "releases/release.json").read_bytes(),
             "README.txt": (scanner / "README.txt").read_bytes()}
    files["SHA256SUMS.json"] = json.dumps({name: hashlib.sha256(content).hexdigest() for name, content in files.items()}, indent=2).encode("utf-8")
    if folder.exists():
        for name, expected in files.items():
            if (folder / name).read_bytes() != expected:
                raise ValueError("Existing backup differs; refusing to overwrite: " + name)
        return folder
    folder.parent.mkdir(parents=True, exist_ok=True)
    staging = folder.with_name(folder.name + ".incomplete")
    staging.mkdir()  # Never reuse an unfinished or conflicting snapshot.
    for name, content in files.items():
        (staging / name).write_bytes(content)
    staging.rename(folder)
    return folder


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--destination", type=Path)
    options = parser.parse_args()
    print(snapshot(destination=options.destination))
