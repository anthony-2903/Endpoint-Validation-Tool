import { readFileSync, mkdirSync, writeFileSync, copyFileSync, readdirSync, unlinkSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { resolve, dirname } from "node:path";
import { createHash } from "node:crypto";


const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const root = resolve(site, "../..");
const desktop = resolve(root, "apps/scanner");
const release = JSON.parse(readFileSync(resolve(desktop, "releases/release.json"), "utf8"));
const baselineBytes = readFileSync(resolve(desktop, "Baseline.json"));
const baseline = JSON.parse(baselineBytes.toString("utf8"));
const version = release.version;
if (release.baselineVersion !== baseline.BaselineVersion) throw new Error("La política no coincide con la versión distribuida.");
if (!/^\d+\.\d+\.\d+(?:-candidate\.[1-9]\d*)?$/.test(version)) throw new Error("BaselineVersion debe tener formato x.y.z");
const executableName = release.file;
if (!/^ApptaScanner(?:-\d+\.\d+\.\d+-candidate\.[1-9]\d*)?\.exe$/.test(executableName)) throw new Error("Nombre de ejecutable distribuido inválido.");
const executable = readFileSync(resolve(desktop, "releases", executableName));
if (executable[0] !== 0x4d || executable[1] !== 0x5a) throw new Error("El ejecutable no es una aplicación de Windows válida");
if (!executable.includes(baselineBytes)) throw new Error("El ejecutable no contiene el baseline de esta versión. Compila la aplicación antes de empaquetar; firma después de compilar.");
const sha256 = createHash("sha256").update(executable).digest("hex");
const name = `ApptaScanner-${version}-${sha256.slice(0, 12)}-Windows.exe`;
if (sha256 !== release.sha256 || name !== release.name) throw new Error("El EXE no coincide con el manifiesto de distribución.");
mkdirSync(resolve(site, "public/downloads"), { recursive: true });
mkdirSync(resolve(site, "public/brand"), { recursive: true });
writeFileSync(resolve(site, "public/downloads", name), executable);
copyFileSync(resolve(desktop, "README.txt"), resolve(site, "public/downloads/Guia-APPTA.txt"));
writeFileSync(resolve(site, "public/downloads", `${name}.sha256`), `${sha256}  ${name}\n`);
writeFileSync(resolve(site, "app/release.json"), JSON.stringify({ version, name, channel: release.channel ?? "stable", signatureStatus: release.signatureStatus ?? "NotSigned", kind: "windows-exe", fileCount: 1, size: `${(executable.length / 1048576).toFixed(1)} MB`, sha256 }, null, 2));
writeFileSync(resolve(site, "app/software-catalog.json"), JSON.stringify(baseline.RequiredSoftware, null, 2));
for (const logo of ["Indra.png", "Chinalco.png", "icon-Appta.png", "iconLH-Appta.png", "iconLH-Appta-Cfondo.png"])
  copyFileSync(resolve(root, "shared/branding", logo), resolve(site, "public/brand", logo));
// Retira únicamente archivos generados por este empaquetador para no servir paquetes anteriores.
for (const entry of readdirSync(resolve(site, "public/downloads"), { withFileTypes: true })) {
  if (entry.name === name || entry.name === `${name}.sha256` || !entry.isFile()) continue;
  if (/^(?:APPTA|ApptaScanner)-.*-Windows\.(?:zip|exe)(?:\.sha256)?$/.test(entry.name) || /^Endpoint-Validation-Tool-main-.*-codigo-fuente-[0-9a-f]{12}\.zip(?:\.sha256)?$/.test(entry.name) || entry.name === "Guia-codigo-fuente.txt")
    unlinkSync(resolve(site, "public/downloads", entry.name));
}
console.log(`Ejecutable Windows listo: ${name} (${executable.length} bytes)`);
