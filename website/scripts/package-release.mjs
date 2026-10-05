import { readFileSync, mkdirSync, writeFileSync, copyFileSync, readdirSync, unlinkSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { resolve, dirname } from "node:path";
import { createHash } from "node:crypto";
import { zipSync } from "fflate";
const SOURCE_FOLDER = "Endpoint-Validation-Tool-main";

const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const root = resolve(site, "..");
const desktop = resolve(root, SOURCE_FOLDER);
const baselineBytes = readFileSync(resolve(desktop, "Baseline.json"));
const baseline = JSON.parse(baselineBytes.toString("utf8"));
const version = baseline.BaselineVersion;
if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error("BaselineVersion debe tener formato x.y.z");
const files = Object.fromEntries(["EndpointReadinessScanner.exe", "Baseline.json", "README.txt"].map(name => [name, new Uint8Array(readFileSync(resolve(desktop, name)))]));
if (files["EndpointReadinessScanner.exe"][0] !== 0x4d || files["EndpointReadinessScanner.exe"][1] !== 0x5a) throw new Error("El ejecutable no es una aplicación de Windows válida");
if (!Buffer.from(files["EndpointReadinessScanner.exe"]).includes(baselineBytes)) throw new Error("El ejecutable no contiene el baseline de esta versión. Compila la aplicación antes de empaquetar; firma después de compilar.");
// Una misma versión con los mismos archivos produce el mismo ZIP y hash.
const archive = zipSync(files, { level: 6, mtime: new Date("2020-01-01T00:00:00Z") });
const sha256 = createHash("sha256").update(archive).digest("hex");
const name = `APPTA-${version}-${sha256.slice(0, 12)}-Windows.zip`;
mkdirSync(resolve(site, "public/downloads"), { recursive: true });
mkdirSync(resolve(site, "public/brand"), { recursive: true });
writeFileSync(resolve(site, "public/downloads", name), archive);
copyFileSync(resolve(desktop, "README.txt"), resolve(site, "public/downloads/Guia-APPTA.txt"));
writeFileSync(resolve(site, "public/downloads", `${name}.sha256`), `${sha256}  ${name}\n`);
writeFileSync(resolve(site, "app/release.json"), JSON.stringify({ version, name, kind: "windows", fileCount: Object.keys(files).length, size: `${(archive.length / 1048576).toFixed(1)} MB`, sha256 }, null, 2));
writeFileSync(resolve(site, "app/software-catalog.json"), JSON.stringify(baseline.RequiredSoftware, null, 2));
for (const logo of ["Indra.png", "Chinalco.png", "icon-Appta.png", "iconLH-Appta.png", "iconLH-Appta-Cfondo.png"])
  copyFileSync(resolve(root, "Assets", logo), resolve(site, "public/brand", logo));
// Retira únicamente archivos generados por este empaquetador para no servir ZIP anteriores.
for (const entry of readdirSync(resolve(site, "public/downloads"), { withFileTypes: true })) {
  if (entry.name === name || entry.name === `${name}.sha256` || !entry.isFile()) continue;
  if (/^(?:APPTA-.*-Windows|Endpoint-Validation-Tool-main-.*-codigo-fuente-[0-9a-f]{12})\.zip(?:\.sha256)?$/.test(entry.name) || entry.name === "Guia-codigo-fuente.txt")
    unlinkSync(resolve(site, "public/downloads", entry.name));
}
console.log(`Paquete Windows listo: ${name} (${Object.keys(files).length} archivos; ${archive.length} bytes)`);
