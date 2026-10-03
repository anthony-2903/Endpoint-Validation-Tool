import { readFileSync, mkdirSync, writeFileSync, copyFileSync, readdirSync, unlinkSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { resolve, dirname } from "node:path";
import { createHash } from "node:crypto";
import { zipSync } from "fflate";
import { collectSourceFiles, SOURCE_FOLDER } from "./source-package.mjs";

const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const root = resolve(site, "..");
const desktop = resolve(root, SOURCE_FOLDER);
const baseline = JSON.parse(readFileSync(resolve(desktop, "Baseline.json"), "utf8"));
const version = baseline.BaselineVersion;
if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error("BaselineVersion debe tener formato x.y.z");
const files = collectSourceFiles(desktop);
// Una misma versión con los mismos archivos produce el mismo ZIP y hash.
const archive = zipSync(files, { level: 6, mtime: new Date("2020-01-01T00:00:00Z") });
const sha256 = createHash("sha256").update(archive).digest("hex");
const name = `${SOURCE_FOLDER}-${version}-codigo-fuente-${sha256.slice(0, 12)}.zip`;
mkdirSync(resolve(site, "public/downloads"), { recursive: true });
mkdirSync(resolve(site, "public/brand"), { recursive: true });
writeFileSync(resolve(site, "public/downloads", name), archive);
writeFileSync(resolve(site, "public/downloads/Guia-codigo-fuente.txt"), [
  "APPTA — Código fuente del proyecto",
  `Versión de configuración: ${version}`,
  "",
  `Extrae el ZIP para obtener la carpeta ${SOURCE_FOLDER}.`,
  "Incluye fuentes C#, pruebas, configuración, herramientas de desarrollo y audios fuente.",
  "Es una descarga para desarrollo. No contiene una aplicación ejecutable lista para usar.",
  "Consulta README.txt dentro de la carpeta para conocer el proyecto.",
  "Evidence, Logs y los archivos ejecutables se excluyen del paquete.",
  "",
].join("\r\n"));
writeFileSync(resolve(site, "public/downloads", `${name}.sha256`), `${sha256}  ${name}\n`);
writeFileSync(resolve(site, "app/release.json"), JSON.stringify({ version, name, kind: "source", fileCount: Object.keys(files).length, size: `${(archive.length / 1048576).toFixed(1)} MB`, sha256 }, null, 2));
writeFileSync(resolve(site, "app/software-catalog.json"), JSON.stringify(baseline.RequiredSoftware, null, 2));
for (const logo of ["Indra.png", "Chinalco.png", "icon-Appta.png", "iconLH-Appta.png", "iconLH-Appta-Cfondo.png"])
  copyFileSync(resolve(root, "Assets", logo), resolve(site, "public/brand", logo));
// Retira únicamente archivos generados por este empaquetador para no servir ZIP anteriores.
for (const entry of readdirSync(resolve(site, "public/downloads"), { withFileTypes: true })) {
  if (entry.name === name || entry.name === `${name}.sha256` || !entry.isFile()) continue;
  if (/^(?:APPTA-.*-Windows|Endpoint-Validation-Tool-main-.*-codigo-fuente-[0-9a-f]{12})\.zip(?:\.sha256)?$/.test(entry.name) || entry.name === "Guia-APPTA.txt")
    unlinkSync(resolve(site, "public/downloads", entry.name));
}
console.log(`Código fuente listo: ${name} (${Object.keys(files).length} archivos; ${archive.length} bytes)`);
