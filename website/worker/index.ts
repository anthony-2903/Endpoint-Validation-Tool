import release from "../app/release.json";
import { supabaseConfig } from "../lib/supabase-config";

type Env = { ASSETS: { fetch: (request: Request) => Promise<Response> } };
class AccessError extends Error { constructor(message: string, readonly status: number) { super(message); } }

export async function checkDatabaseHealth(fetcher: typeof fetch = fetch) {
  const response = await fetcher(`${supabaseConfig.url}/rest/v1/appta_service_health?id=eq.1&select=marker&limit=1`, {
    headers: { apikey: supabaseConfig.publishableKey }, cache: "no-store", signal: AbortSignal.timeout(15000),
  });
  if (!response.ok) throw new Error("La comprobación de la base de datos no respondió correctamente.");
  const rows = await response.json() as { marker?: string }[];
  if (!Array.isArray(rows) || rows.length !== 1 || rows[0].marker !== "appta-db-ready")
    throw new Error("La comprobación no encontró el registro técnico esperado.");
}

export async function authorizeDownload(request: Request, fetcher: typeof fetch = fetch) {
  const authorization = request.headers.get("authorization");
  if (!authorization?.startsWith("Bearer ") || authorization.length > 10000) throw new AccessError("Inicia sesión para descargar APPTA.", 401);
  const headers = { apikey: supabaseConfig.publishableKey, Authorization: authorization };
  const identity = await fetcher(`${supabaseConfig.url}/auth/v1/user`, { headers, cache: "no-store", signal: AbortSignal.timeout(15000) });
  if (!identity.ok) throw new AccessError("La sesión no es válida.", identity.status >= 500 ? 503 : 401);
  const user = await identity.json() as { id?: string };
  if (!user.id || !/^[0-9a-f-]{36}$/i.test(user.id)) throw new AccessError("La sesión no es válida.", 401);
  const response = await fetcher(`${supabaseConfig.url}/rest/v1/appta_user_roles?user_id=eq.${user.id}&select=role,active`, { headers, cache: "no-store", signal: AbortSignal.timeout(15000) });
  if (!response.ok) throw new AccessError("No se pudieron verificar tus permisos.", 503);
  const roles = await response.json() as { role: string; active: boolean }[];
  if (roles.length !== 1 || roles[0].active !== true || !["admin", "technician"].includes(roles[0].role)) throw new AccessError("Tu cuenta no tiene permiso para descargar.", 403);
}

export default {
  async scheduled() {
    const started = Date.now();
    try {
      await checkDatabaseHealth();
      console.info(JSON.stringify({ event: "appta_database_health", status: "ok", checkedAt: new Date().toISOString(), durationMs: Date.now() - started }));
    } catch {
      console.error(JSON.stringify({ event: "appta_database_health", status: "failed", checkedAt: new Date().toISOString(), durationMs: Date.now() - started }));
      throw new Error("APPTA: falló la comprobación programada de Supabase.");
    }
  },
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    let path = url.pathname;
    try { for (let i = 0; i < 8 && path.includes("%"); i++) path = decodeURIComponent(path); } catch { return new Response("Ruta inválida", { status: 400 }); }
    if (path.includes("%")) return new Response("Ruta inválida", { status: 400 });
    const protectedAsset = /\.(?:zip|exe)(?:\.sha256)?\/?$/i.test(path) || (path.includes("/downloads/") && path !== "/downloads/Guia-APPTA.txt");
    if (path === "/api/download" || protectedAsset) {
      try {
        if (request.method !== "GET") throw new AccessError("Método no permitido.", 405);
        await authorizeDownload(request);
        const kind = path === "/api/download" ? url.searchParams.get("kind") ?? "exe" : path.endsWith(".sha256") ? "sha256" : "exe";
        if (!["exe", "sha256"].includes(kind)) throw new AccessError("Descarga inválida.", 400);
        const name = release.name + (kind === "sha256" ? ".sha256" : "");
        if (!/^[a-zA-Z0-9._-]+$/.test(name)) throw new AccessError("Paquete inválido.", 503);
        const asset = await env.ASSETS.fetch(new Request(`${url.origin}/downloads/${name}`));
        if (!asset.ok) throw new AccessError("El paquete no está disponible.", 503);
        const headers = new Headers(asset.headers);
        headers.set("Cache-Control", "private, no-store");
        headers.set("Vary", "Authorization");
        headers.set("Content-Disposition", `attachment; filename="${name}"`);
        headers.set("Content-Type", kind === "exe" ? "application/octet-stream" : "text/plain; charset=utf-8");
        headers.set("X-Content-Type-Options", "nosniff");
        return new Response(asset.body, { headers });
      } catch (error) {
        const known = error instanceof AccessError;
        return Response.json({ error: known ? error.message : "No se pudo verificar la descarga." }, { status: known ? error.status : 503, headers: { "Cache-Control": "no-store" } });
      }
    }
    if (path.startsWith("/api/")) return new Response("No encontrado", { status: 404 });
    return env.ASSETS.fetch(request);
  },
};
