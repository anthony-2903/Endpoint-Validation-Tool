"""Read-only checks of source areas, release integrity and deployment paths."""
import ast
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def read_json(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8"))


def main():
    areas = ["apps/scanner", "apps/frontend", "backend/download-worker", "backend/supabase", "shared/config", "shared/branding", "tools/diagnostics", "docs", "archive/legacy"]
    for area in areas:
        require((ROOT / area).is_dir(), "Missing area: " + area)
    package = read_json("package.json")
    for workspace in package["workspaces"]:
        require((ROOT / workspace / "package.json").is_file(), "Missing workspace package: " + workspace)
    require(not (ROOT / "apps/frontend/package-lock.json").exists(), "Install dependencies from the root lockfile")

    scanner = ROOT / "apps/scanner"
    tree = ast.parse((scanner / "build.py").read_text(encoding="utf-8"))
    assignment = next(node for node in tree.body if isinstance(node, ast.Assign) and any(isinstance(target, ast.Name) and target.id == "sources" for target in node.targets))
    names = ast.literal_eval(assignment.value.generators[0].iter)
    actual = {path.relative_to(scanner / "src").as_posix() for path in (scanner / "src").rglob("*.cs")}
    require(set(names) == actual, "Explicit scanner build list differs from its source tree")
    if (ROOT / ".git").exists():
        ignored = subprocess.run(["git", "check-ignore", "--no-index", "--stdin"], cwd=ROOT,
                                 input="\n".join("apps/scanner/src/" + name for name in names) + "\n",
                                 capture_output=True, text=True)
        require(ignored.returncode in (0, 1) and not ignored.stdout.strip(), "Scanner sources match ignore rules: " + ignored.stdout.strip())
    require((scanner / "src/properties/EndpointReadinessScanner.manifest").is_file(), "Missing UAC manifest")
    models = (scanner / "src/domain/ScanModels.cs").read_text(encoding="utf-8")
    require("System.Windows.Forms" not in models, "Domain data models should not import Windows Forms")

    release = read_json("apps/scanner/releases/release.json")
    require(re.fullmatch(r"ApptaScanner(?:-\d+\.\d+\.\d+-candidate\.[1-9]\d*)?\.exe", release["file"]) is not None, "Unexpected release filename")
    executable = (scanner / "releases" / release["file"]).read_bytes()
    digest = hashlib.sha256(executable).hexdigest()
    require(digest == release["sha256"], "Released executable differs from its declared hash")
    baseline = (scanner / "Baseline.json").read_bytes()
    require(baseline in executable, "Released EXE does not contain the exact policy bytes")
    require(json.loads(baseline)["BaselineVersion"] == release["baselineVersion"], "Release and policy versions differ")

    configs = [(ROOT, read_json("wrangler.jsonc")), (ROOT / "backend/download-worker", read_json("backend/download-worker/wrangler.jsonc"))]
    for directory, config in configs:
        require((directory / config["main"]).resolve() == ROOT / "backend/download-worker/src/index.ts", "Deployment must use the backend Worker")
        require((directory / config["assets"]["directory"]).resolve() == ROOT / "apps/frontend/out", "Deployment assets must be the frontend export")
        require(config["assets"]["run_worker_first"] is True and config["assets"]["binding"] == "ASSETS", "Protected assets must pass through the Worker")
    require(configs[0][1]["triggers"] == configs[1][1]["triggers"], "Deployment schedules differ")
    require(configs[0][1]["ratelimits"] == configs[1][1]["ratelimits"], "Deployment rate limit bindings differ")
    require({item["name"] for item in configs[0][1]["ratelimits"]} == {"DOWNLOAD_LIMITER", "REPORT_LIMITER"}, "Missing security rate limit binding")
    for area in ["app", "components", "lib"]:
        for source in (ROOT / "apps/frontend" / area).rglob("*"):
            if source.suffix not in {".ts", ".tsx"}:
                continue
            for specifier in re.findall(r'from\s+["\']([^"\']+)["\']', source.read_text(encoding="utf-8")):
                if specifier.startswith("."):
                    target = (source.parent / specifier).resolve()
                    require(not target.is_relative_to(ROOT / "backend"), "Frontend imports backend implementation: " + str(source))

    print(json.dumps({"status": "ok", "areas": areas, "scanner_source_files": len(names), "released_scanner_sha256": digest,
                      "checks": ["workspace layout", "explicit scanner inputs", "release/policy integrity", "matching deployment targets", "frontend/backend source boundary"]}, indent=2))


if __name__ == "__main__":
    main()
