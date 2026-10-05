// Public identifiers for the SPA. Administrative credentials belong in the API.
export const authConfig = {
  domain: "dev-vskh1dfhggvrupc0.us.auth0.com",
  clientId: "Ntwmi0Vq3C12MaTFpapvif88GQ1AQXqW",
  productionOrigin: "https://endpoint-validation-tool.anthony-janampa.workers.dev",
} as const;

export const allowedAuthOrigins: readonly string[] = [
  authConfig.productionOrigin,
  "http://127.0.0.1:4179",
  "http://127.0.0.1:3000",
  "http://localhost:3000",
];

export function authRedirectUri(origin: string): string {
  if (!allowedAuthOrigins.includes(origin)) {
    throw new Error("Abre APPTA desde su dirección oficial o desde la vista previa local para iniciar sesión.");
  }
  return `${origin}/`;
}

export function safeAuthReturnPath(value: unknown, origin: string): string {
  if (typeof value !== "string" || !value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return "/";
  try {
    const target = new URL(value, origin);
    return target.origin === origin ? `${target.pathname}${target.hash}` : "/";
  } catch {
    return "/";
  }
}

export function authErrorMessage(error: unknown): string {
  const code = typeof error === "object" && error !== null && "error" in error ? error.error : undefined;
  if (code === "access_denied") return "El inicio de sesión fue cancelado o tu cuenta no tiene acceso. Vuelve a intentarlo o consulta al administrador.";
  return "No se pudo completar el inicio de sesión. Vuelve a intentarlo; si continúa, revisa las URLs permitidas y la conexión de usuarios en Auth0.";
}
