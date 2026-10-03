import { strFromU8, strToU8, unzipSync, zipSync } from "fflate";

export type SoftwareRule = { Name: string; MinimumVersion: string; Required: boolean };

export const MAX_ADDITIONS = 40;

export function softwareKey(name: string) {
  return name.trim().normalize("NFKC").toLocaleLowerCase("es");
}

export function validateSoftware(rule: SoftwareRule): string | null {
  const name = rule.Name.trim();
  if (name.length < 2 || name.length > 120 || /[\u0000-\u001f\u007f]/.test(name))
    return "Escribe un nombre de entre 2 y 120 caracteres, sin saltos de línea.";
  const version = rule.MinimumVersion.trim();
  if (version && (!/^\d+(\.\d+){1,3}$/.test(version) || version.split(".").some(part => Number(part) > 2147483647)))
    return "La versión debe tener entre 2 y 4 números separados por puntos, por ejemplo 1.2 o 1.2.3.4.";
  if (typeof rule.Required !== "boolean") return "Indica si la aplicación es obligatoria.";
  return null;
}

export function combineSoftware(base: SoftwareRule[], additions: SoftwareRule[]): SoftwareRule[] {
  if (!Array.isArray(base) || !base.length) throw new Error("El paquete no contiene una lista de software base válida.");
  if (additions.length > MAX_ADDITIONS) throw new Error(`Puedes agregar hasta ${MAX_ADDITIONS} aplicaciones adicionales.`);
  const names = new Set(base.map(rule => softwareKey(rule.Name)));
  const extras = additions.map(rule => {
    const error = validateSoftware(rule);
    if (error) throw new Error(error);
    const key = softwareKey(rule.Name);
    if (names.has(key)) throw new Error(`${rule.Name.trim()} ya está incluido en la selección.`);
    names.add(key);
    return { Name: rule.Name.trim(), MinimumVersion: rule.MinimumVersion.trim(), Required: rule.Required };
  });
  // Preserve the original rules and their minimum versions. Additions cannot replace them.
  return [...base.map(rule => ({ ...rule })), ...extras];
}

export async function sha256(bytes: Uint8Array) {
  const digest = await crypto.subtle.digest("SHA-256", new Uint8Array(bytes).buffer);
  return Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, "0")).join("");
}

export async function createSoftwarePackage(source: Uint8Array, additions: SoftwareRule[], expectedHash: string) {
  if (await sha256(source) !== expectedHash) throw new Error("El paquete de descarga cambió. Recarga la página y vuelve a preparar el ZIP.");
  const files = unzipSync(source);
  if (!files["APPTA.exe"] || !files["Baseline.json"] || !files["README.txt"])
    throw new Error("El paquete está incompleto. Vuelve a intentarlo más tarde.");
  const baseline = JSON.parse(strFromU8(files["Baseline.json"]));
  const rules = combineSoftware(baseline.RequiredSoftware, additions);
  const originalVersion = baseline.BaselineVersion;
  const profile = (await sha256(strToU8(JSON.stringify({ ...baseline, RequiredSoftware: rules })))).slice(0, 12);
  baseline.RequiredSoftware = rules;
  baseline.BaselineVersion = `${originalVersion}-personalizado-${profile}`;
  files["Baseline.json"] = strToU8(JSON.stringify(baseline, null, 2) + "\n");
  files["Software-personalizado.txt"] = strToU8([
    "APPTA · Selección de software para este paquete",
    `Configuración: ${baseline.BaselineVersion}`,
    "",
    ...rules.map(rule => `${rule.Required ? "OBLIGATORIO" : "OPCIONAL"} · ${rule.Name} · ${rule.MinimumVersion ? `Versión mínima: ${rule.MinimumVersion}` : "Sin versión mínima"}`),
    "",
    "Extrae todos los archivos juntos antes de ejecutar APPTA.exe.",
    "Esta selección indica qué aplicaciones comprobar; no incluye sus instaladores.",
    "Los demás requisitos de Baseline.json deben revisarse antes del uso operativo.",
    "Las copias ya descargadas no se actualizan con esta selección.",
    "",
  ].join("\r\n"));
  return {
    archive: zipSync(files, { level: 6, mtime: new Date("2020-01-01T00:00:00Z") }),
    name: `APPTA-${originalVersion}-personalizado-${profile}.zip`,
    baselineVersion: baseline.BaselineVersion,
    softwareCount: rules.length,
  };
}
