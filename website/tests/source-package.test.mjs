import test from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, mkdirSync, readFileSync, writeFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { basename, dirname, resolve } from "node:path";
import { createHash } from "node:crypto";
import { unzipSync, zipSync } from "fflate";
import { collectSourceFiles, SOURCE_FOLDER } from "../scripts/source-package.mjs";

test("source download preserves project content and excludes executable and execution data", () => {
  const site = new URL("../", import.meta.url);
  const release = JSON.parse(readFileSync(new URL("app/release.json", site), "utf8"));
  const archive = readFileSync(new URL(`public/downloads/${release.name}`, site));
  const files = unzipSync(archive);
  const prefix = `${SOURCE_FOLDER}/`;
  assert.equal(release.kind, "source");
  assert.equal(release.fileCount, Object.keys(files).length);
  assert.equal(createHash("sha256").update(archive).digest("hex"), release.sha256);
  for (const name of Object.keys(files)) {
    assert(name.startsWith(prefix));
    assert(!/\.(exe|dll|msi|com|scr|zip)$/i.test(name), name);
    assert(!/(?:^|\/)(?:Evidence|Logs|node_modules|\.git|__pycache__)(?:\/|$)/i.test(name), name);
  }
  for (const name of ["src/EndpointReadinessScanner.cs", "src/EndpointReadinessScanner.manifest", "Tests/WorkflowTests.cs", "Tools/generate_voice_assets.py", "build.py", "Baseline.json", "README.txt", "Audio/Camila/manifest.json"])
    assert.deepEqual(Buffer.from(files[prefix + name]), readFileSync(new URL(`../../${SOURCE_FOLDER}/${name}`, import.meta.url)));
  const manifest = JSON.parse(Buffer.from(files[prefix + "Audio/Camila/manifest.json"]).toString("utf8"));
  assert.equal(Object.keys(manifest.clips).length, 49);
  for (const [key, clip] of Object.entries(manifest.clips))
    assert.equal(createHash("sha256").update(files[`${prefix}Audio/Camila/${key}.wav`]).digest("hex"), clip.sha256);
});

test("source collection does not include extra binaries, logs or private files placed inside source directories", () => {
  const folder = mkdtempSync(resolve(tmpdir(), "APPTASourceFixture_"));
  try {
    for (const directory of ["src", "Tests", "Tools", "Audio/Camila", "src/Evidence", "Logs"])
      mkdirSync(resolve(folder, directory), { recursive: true });
    for (const name of [".editorconfig", ".gitattributes", ".gitignore", "Baseline.json", "README.txt", "build.py", "src/Test.cs", "Tests/Test.cs", "Tools/Test.py", "Audio/Camila/Test.wav", "Audio/Camila/manifest.json"])
      writeFileSync(resolve(folder, name), "SIMULATED TEST DATA");
    for (const name of ["APPTA.exe", "src/hidden.EXE", "src/hidden.dll", "src/Evidence/result.cs", "src/.env", "Logs/private.log"])
      writeFileSync(resolve(folder, name), "EXCLUDED SIMULATED TEST DATA");
    const files = collectSourceFiles(folder);
    assert.equal(Object.keys(files).length, 11);
    assert(files[`${SOURCE_FOLDER}/src/Test.cs`]);
    assert.deepEqual(zipSync(files, { mtime: new Date("2020-01-01T00:00:00Z") }), zipSync(collectSourceFiles(folder), { mtime: new Date("2020-01-01T00:00:00Z") }));
  } finally {
    assert.equal(dirname(resolve(folder)), resolve(tmpdir()));
    assert(basename(folder).startsWith("APPTASourceFixture_"));
    rmSync(folder, { recursive: true, force: true });
  }
});
