import { getSupabaseBrowserClient } from "./supabase-browser";

export type AccountRole = { role: "admin" | "technician"; active: boolean };
export type ManagedUser = AccountRole & { id: string; email: string; firstName: string; lastName: string; createdAt: string; pending?: boolean };
export type UserList = { users: ManagedUser[]; page: number; hasNext: boolean; stats: { total: number; active: number; admins: number; inactive: number } };

export class AdminApiError extends Error {
  constructor(message: string, readonly status: number) { super(message); }
}

export async function readOwnRole(userId: string): Promise<AccountRole | null> {
  const { data, error } = await getSupabaseBrowserClient().from("appta_user_roles")
    .select("role, active").eq("user_id", userId).maybeSingle();
  if (error) throw new Error("No se pudieron verificar los permisos de la cuenta.");
  if (!data || !["admin", "technician"].includes(data.role) || typeof data.active !== "boolean") return null;
  return data as AccountRole;
}

export async function adminRequest<T>(body: Record<string, unknown>, signal?: AbortSignal): Promise<T> {
  const { data, error } = await getSupabaseBrowserClient().functions.invoke("appta-user-admin", { body, signal });
  if (error) {
    let message = "No se pudo completar la operación administrativa. Comprueba tu sesión y vuelve a intentarlo.";
    if ("context" in error && error.context instanceof Response) {
      try {
        const detail = await error.context.json();
        if (typeof detail.error === "string") message = detail.error;
      } catch { /* Use the safe default message. */ }
    }
    throw new AdminApiError(message, "context" in error && error.context instanceof Response ? error.context.status : 503);
  }
  return data as T;
}
