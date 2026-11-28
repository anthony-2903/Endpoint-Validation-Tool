"""Stage a verified historical bundle for review; never replace a live release."""
import argparse
import hashlib
import json
from pathlib import Path


def restore(bundle, destination):
    if bundle.is_symlink():
        raise ValueError("Recovery links are not allowed")
    bundle = bundle.resolve(strict=True)
    if bundle.is_symlink() or destination.exists():
        raise ValueError("Use an existing bundle and a new recovery directory")
    names = {"ApptaScanner.exe", "Baseline.json", "release.json", "README.txt"}
    hashes = json.loads((bundle / "SHA256SUMS.json").read_text(encoding="utf-8"))
    if set(hashes) != names:
        raise ValueError("Unexpected recovery file list")
    files = {}
    for name in names:
        source = bundle / name
        if source.is_symlink():
            raise ValueError("Recovery links are not allowed")
        content = source.read_bytes()
        if hashlib.sha256(content).hexdigest() != hashes[name]:
            raise ValueError("Recovery hash mismatch: " + name)
        files[name] = content
    manifest = json.loads(files["release.json"])
    if manifest["sha256"] != hashlib.sha256(files["ApptaScanner.exe"]).hexdigest() or files["Baseline.json"] not in files["ApptaScanner.exe"]:
        raise ValueError("Recovery manifest or embedded policy mismatch")
    if manifest["baselineVersion"] != json.loads(files["Baseline.json"])["BaselineVersion"]:
        raise ValueError("Recovery policy version mismatch")
    destination.parent.mkdir(parents=True, exist_ok=True)
    staging = destination.with_name(destination.name + ".incomplete")
    staging.mkdir()
    for name, content in files.items():
        (staging / name).write_bytes(content)
    staging.rename(destination)
    return destination


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--bundle", required=True, type=Path)
    parser.add_argument("--destination", required=True, type=Path)
    options = parser.parse_args()
    print(restore(options.bundle, options.destination))
