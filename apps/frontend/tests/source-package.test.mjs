import test from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, mkdirSync, readFileSync, writeFileSync, rmSync, readdirSync } from "node:fs";
import { tmpdir } from "node:os";
import { basename, dirname, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { createHash } from "node:crypto";
import { zipSync } from "fflate";
import { collectSourceFiles, SOURCE_FOLDER } from "../scripts/source-package.mjs";

test("Windows download contains the official executable with the embedded baseline", () => {
  const site = new URL("../", import.meta.url);
  const release = JSON.parse(readFileSync(new URL("app/release.json", site), "utf8"));
  const executable = readFileSync(new URL(`public/downloads/${release.name}`, site));
  assert.equal(release.kind, "windows-exe");
  assert(Buffer.from(executable).includes(readFileSync(new URL(`../../scanner/Baseline.json`, import.meta.url))), "Executable and baseline must belong to the same release");
  assert.equal(release.fileCount, 1);
  assert.equal(createHash("sha256").update(executable).digest("hex"), release.sha256);
  const distribution = JSON.parse(readFileSync(new URL("../../scanner/releases/release.json", import.meta.url), "utf8"));
  assert.equal(release.version, distribution.version);
  assert.deepEqual(executable, readFileSync(new URL(`../../scanner/releases/${distribution.file}`, import.meta.url)));
  assert.equal(readFileSync(new URL(`public/downloads/${release.name}.sha256`, site), "utf8"), `${release.sha256}  ${release.name}\n`);
});

test("source collection does not include extra binaries, logs or private files placed inside source directories", () => {
  const folder = mkdtempSync(resolve(tmpdir(), "APPTASourceFixture_"));
  try {
    for (const directory of ["src", "tests", "tools", "audio/Camila", "resources", "src/Evidence", "Logs"])
      mkdirSync(resolve(folder, directory), { recursive: true });
    for (const name of [".editorconfig", ".gitattributes", ".gitignore", "Baseline.json", "README.md", "README.txt", "build.py", "src/Test.cs", "tests/Test.cs", "tools/Test.py", "tools/ApptaScanner.iss", "audio/Camila/Test.wav", "audio/Camila/manifest.json", "resources/APPTA.ico", "resources/APPTA-logo.png"])
      writeFileSync(resolve(folder, name), "SIMULATED TEST DATA");
    for (const name of ["APPTA.exe", "src/hidden.EXE", "src/hidden.dll", "src/Evidence/result.cs", "src/.env", "Logs/private.log"])
      writeFileSync(resolve(folder, name), "EXCLUDED SIMULATED TEST DATA");
    const files = collectSourceFiles(folder);
    assert.equal(Object.keys(files).length, 15);
    assert(files[`${SOURCE_FOLDER}/src/Test.cs`]);
    assert.deepEqual(zipSync(files, { mtime: new Date("2020-01-01T00:00:00Z") }), zipSync(collectSourceFiles(folder), { mtime: new Date("2020-01-01T00:00:00Z") }));
  } finally {
    assert.equal(dirname(resolve(folder)), resolve(tmpdir()));
    assert(basename(folder).startsWith("APPTASourceFixture_"));
    rmSync(folder, { recursive: true, force: true });
  }
});

test("the real scanner source archive includes every source area required to compile", () => {
  const scanner = fileURLToPath(new URL("../../scanner/", import.meta.url));
  const files = collectSourceFiles(scanner);
  const actual = readdirSync(resolve(scanner, "src"), { recursive: true })
    .filter(name => name.endsWith(".cs"))
    .map(name => `${SOURCE_FOLDER}/src/${name.split(sep).join("/")}`).sort();
  const archived = Object.keys(files).filter(name => name.startsWith(`${SOURCE_FOLDER}/src/`) && name.endsWith(".cs")).sort();
  assert.deepEqual(archived, actual, "No source area may disappear through runtime-data exclusions");
  assert(files[`${SOURCE_FOLDER}/src/infrastructure/reporting/EvidenceStore.cs`]);
  assert(!Object.keys(files).some(name => /\.(exe|log|pfx|p12)$/i.test(name)));
});
