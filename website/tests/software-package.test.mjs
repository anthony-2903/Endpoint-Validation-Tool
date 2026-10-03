import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { strFromU8, strToU8, unzipSync, zipSync } from "fflate";
import { combineSoftware, createSoftwarePackage, sha256, validateSoftware } from "../lib/software-package.ts";

const base = [{ Name: "Google Chrome", MinimumVersion: "130.0", Required: true }];
const addition = { Name: "Notepad++", MinimumVersion: "8.7.1", Required: true };

test("additional software cannot replace or weaken the original requirements", () => {
  assert.throws(() => combineSoftware(base, [{ Name: " google chrome ", MinimumVersion: "", Required: false }]), /ya está incluido/);
  assert.throws(() => combineSoftware(base, [addition, { ...addition, Name: "NOTEPAD++" }]), /ya está incluido/);
  const combined = combineSoftware(base, [addition]);
  assert.deepEqual(combined[0], base[0]);
  combined[0].Required = false;
  assert.equal(base[0].Required, true);
});

test("versions match the numeric format accepted by the Windows scanner", () => {
  for (const MinimumVersion of ["", "1.2", "1.2.3", "1.2.3.4", "2147483647.0"])
    assert.equal(validateSoftware({ ...addition, MinimumVersion }), null);
  for (const MinimumVersion of ["1", "v1.2", "1.2-beta", "1.2.3.4.5", "2147483648.0", "1.-2"])
    assert.ok(validateSoftware({ ...addition, MinimumVersion }));
  assert.ok(validateSoftware({ ...addition, Name: "Example\nApp" }));
  assert.throws(() => combineSoftware(base, Array.from({ length: 41 }, (_, i) => ({ ...addition, Name: `App ${i}` }))), /hasta 40/);
});

test("custom ZIP keeps a simulated executable and all non-software requirements unchanged", async () => {
  // Fixture de la función pausada: estos bytes no son un ejecutable real.
  const baseline = JSON.parse(readFileSync(new URL("../../Endpoint-Validation-Tool-main/Baseline.json", import.meta.url), "utf8"));
  const source = zipSync({ "APPTA.exe": strToU8("SIMULATED TEST DATA"), "Baseline.json": strToU8(JSON.stringify(baseline)), "README.txt": strToU8("Simulated guide") });
  const original = unzipSync(source);
  const oldBaseline = JSON.parse(strFromU8(original["Baseline.json"]));
  const result = await createSoftwarePackage(source, [addition, { Name: "Example Optional App", MinimumVersion: "", Required: false }], await sha256(source));
  const customized = unzipSync(result.archive);
  assert.deepEqual(customized["APPTA.exe"], original["APPTA.exe"]);
  assert.deepEqual(customized["README.txt"], original["README.txt"]);
  const newBaseline = JSON.parse(strFromU8(customized["Baseline.json"]));
  for (const key of Object.keys(oldBaseline).filter(key => !["BaselineVersion", "RequiredSoftware"].includes(key)))
    assert.deepEqual(newBaseline[key], oldBaseline[key], `Original ${key} must be preserved`);
  assert.deepEqual(newBaseline.RequiredSoftware.slice(0, oldBaseline.RequiredSoftware.length), oldBaseline.RequiredSoftware);
  assert.deepEqual(newBaseline.RequiredSoftware.at(-2), addition);
  assert.equal(newBaseline.RequiredSoftware.at(-1).Required, false);
  assert.match(newBaseline.BaselineVersion, /-personalizado-[0-9a-f]{12}$/);
  assert.equal(result.softwareCount, oldBaseline.RequiredSoftware.length + 2);
  assert.match(strFromU8(customized["Software-personalizado.txt"]), /Notepad\+\+/);
});

test("outdated or incomplete downloads are rejected before creating a custom ZIP", async () => {
  const source = zipSync({ "Baseline.json": strToU8(JSON.stringify({ BaselineVersion: "1.0.0", RequiredSoftware: base })) });
  await assert.rejects(createSoftwarePackage(source, [], "outdated-hash"), /Recarga la página/);
  await assert.rejects(createSoftwarePackage(source, [], await sha256(source)), /incompleto/);
});
