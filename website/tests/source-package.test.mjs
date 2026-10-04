import test from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, mkdirSync, readFileSync, writeFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { basename, dirname, resolve } from "node:path";
import { createHash } from "node:crypto";
import { unzipSync, zipSync } from "fflate";
import { collectSourceFiles, SOURCE_FOLDER } from "../scripts/source-package.mjs";

test("Windows download contains the original executable, configuration and guide", () => {
  const site = new URL("../", import.meta.url);
  const release = JSON.parse(readFileSync(new URL("app/release.json", site), "utf8"));
  const archive = readFileSync(new URL(`public/downloads/${release.name}`, site));
  const files = unzipSync(archive);
  assert.equal(release.kind, "windows");
  assert(Buffer.from(files["EndpointReadinessScanner.exe"]).includes(Buffer.from(files["Baseline.json"])), "Executable and baseline must belong to the same release");
  assert.equal(release.fileCount, 3);
  assert.deepEqual(Object.keys(files).sort(), ["Baseline.json", "EndpointReadinessScanner.exe", "README.txt"]);
  assert.equal(createHash("sha256").update(archive).digest("hex"), release.sha256);
  for (const name of Object.keys(files))
    assert.deepEqual(Buffer.from(files[name]), readFileSync(new URL(`../../${SOURCE_FOLDER}/${name}`, import.meta.url)));
  assert.equal(readFileSync(new URL(`public/downloads/${release.name}.sha256`, site), "utf8"), `${release.sha256}  ${release.name}\n`);
});

test("source collection does not include extra binaries, logs or private files placed inside source directories", () => {
  const folder = mkdtempSync(resolve(tmpdir(), "APPTASourceFixture_"));
  try {
    for (const directory of ["src", "Tests", "Tools", "Audio/Camila", "Resources", "src/Evidence", "Logs"])
      mkdirSync(resolve(folder, directory), { recursive: true });
    for (const name of [".editorconfig", ".gitattributes", ".gitignore", "Baseline.json", "README.txt", "build.py", "src/Test.cs", "Tests/Test.cs", "Tools/Test.py", "Audio/Camila/Test.wav", "Audio/Camila/manifest.json", "Resources/APPTA.ico", "Resources/APPTA-logo.png"])
      writeFileSync(resolve(folder, name), "SIMULATED TEST DATA");
    for (const name of ["APPTA.exe", "src/hidden.EXE", "src/hidden.dll", "src/Evidence/result.cs", "src/.env", "Logs/private.log"])
      writeFileSync(resolve(folder, name), "EXCLUDED SIMULATED TEST DATA");
    const files = collectSourceFiles(folder);
    assert.equal(Object.keys(files).length, 13);
    assert(files[`${SOURCE_FOLDER}/src/Test.cs`]);
    assert.deepEqual(zipSync(files, { mtime: new Date("2020-01-01T00:00:00Z") }), zipSync(collectSourceFiles(folder), { mtime: new Date("2020-01-01T00:00:00Z") }));
  } finally {
    assert.equal(dirname(resolve(folder)), resolve(tmpdir()));
    assert(basename(folder).startsWith("APPTASourceFixture_"));
    rmSync(folder, { recursive: true, force: true });
  }
});
