import { readFileSync, mkdirSync, writeFileSync, copyFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { resolve, dirname } from "node:path";
import { createHash } from "node:crypto";
import { zipSync } from "fflate";

const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const root = resolve(site, "..");
const baseline = JSON.parse(readFileSync(resolve(root, "Baseline.json"), "utf8"));
const version = baseline.BaselineVersion;
if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error("BaselineVersion debe tener formato x.y.z");
const files = {};
for (const name of ["APPTA.exe", "Baseline.json", "README.txt"]) files[name] = new Uint8Array(readFileSync(resolve(root, name)));
if (files["APPTA.exe"][0] !== 77 || files["APPTA.exe"][1] !== 90) throw new Error("APPTA.exe no es un ejecutable Windows válido");
// Una misma versión con los mismos archivos produce el mismo ZIP y hash.
const archive = zipSync(files, { level: 6, mtime: new Date("2020-01-01T00:00:00Z") });
const name = `APPTA-${version}-Windows.zip`;
mkdirSync(resolve(site, "public/downloads"), { recursive: true });
mkdirSync(resolve(site, "public/brand"), { recursive: true });
writeFileSync(resolve(site, "public/downloads", name), archive);
copyFileSync(resolve(root, "README.txt"), resolve(site, "public/downloads/Guia-APPTA.txt"));
const sha256 = createHash("sha256").update(archive).digest("hex");
writeFileSync(resolve(site, "public/downloads", `${name}.sha256`), `${sha256}  ${name}\n`);
writeFileSync(resolve(site, "app/release.json"), JSON.stringify({ version, name, size: `${(archive.length / 1048576).toFixed(1)} MB`, sha256 }, null, 2));
writeFileSync(resolve(site, "app/software-catalog.json"), JSON.stringify(baseline.RequiredSoftware, null, 2));
for (const logo of ["Indra.png", "Chinalco.png", "icon-Appta.png", "iconLH-Appta.png", "iconLH-Appta-Cfondo.png"])
  copyFileSync(resolve(root, "Assets", logo), resolve(site, "public/brand", logo));
console.log(`Paquete listo: ${name} (${archive.length} bytes)`);
