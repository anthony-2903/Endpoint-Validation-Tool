import { lstatSync, readFileSync, readdirSync } from "node:fs";
import { extname, resolve } from "node:path";

export const SOURCE_FOLDER = "apps/scanner";
const rootFiles = [".editorconfig", ".gitattributes", ".gitignore", "Baseline.json", "README.md", "README.txt", "build.py"];
const sourceDirectories = [
  ["src", new Set([".cs", ".manifest"])],
  ["tests", new Set([".cs"])],
  ["tools", new Set([".py", ".ps1", ".iss"])],
  ["audio/Camila", new Set([".wav", ".json"])],
  ["resources", new Set([".ico", ".png"])],
];
const excludedDirectories = new Set(["evidence", "logs", ".git", "node_modules", "__pycache__", "bin", "obj"]);

export function collectSourceFiles(desktop) {
  const files = Object.create(null);
  if (!lstatSync(desktop).isDirectory() || lstatSync(desktop).isSymbolicLink())
    throw new Error("La carpeta del código fuente debe ser un directorio local.");
  function add(relative) {
    const path = resolve(desktop, relative);
    const stat = lstatSync(path);
    if (stat.isSymbolicLink() || !stat.isFile()) throw new Error(`Archivo fuente inválido: ${relative}`);
    files[`${SOURCE_FOLDER}/${relative}`] = new Uint8Array(readFileSync(path));
  }
  function walk(relative, extensions) {
    const directory = resolve(desktop, relative);
    const stat = lstatSync(directory);
    if (stat.isSymbolicLink() || !stat.isDirectory()) throw new Error(`Directorio fuente inválido: ${relative}`);
    for (const entry of readdirSync(directory, { withFileTypes: true }).sort((a, b) => a.name < b.name ? -1 : a.name > b.name ? 1 : 0)) {
      if (excludedDirectories.has(entry.name.toLowerCase())) continue;
      const child = `${relative}/${entry.name}`;
      if (entry.isSymbolicLink()) throw new Error(`No se incluyen enlaces simbólicos: ${child}`);
      if (entry.isDirectory()) walk(child, extensions);
      else if (entry.isFile() && extensions.has(extname(entry.name).toLowerCase())) add(child);
    }
  }
  for (const name of rootFiles) add(name);
  for (const [directory, extensions] of sourceDirectories) walk(directory, extensions);
  return files;
}
