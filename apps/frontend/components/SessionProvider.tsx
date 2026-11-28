"use client";

import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from "react";
import type { User } from "@supabase/supabase-js";
import { discardSupabaseBrowserClient, getSupabaseBrowserClient } from "../lib/supabase-browser";
import { readOwnRole, type AccountRole } from "../lib/admin-api";
import { signInErrorMessage } from "../lib/supabase-config";

type Session = { status: "checking" | "anonymous" | "authenticated"; user: User | null; assignment: AccountRole | null; epoch: number };
type Actions = {
  busy: boolean; error: string | null;
  signIn: (email: string, password: string) => Promise<AccountRole | null>;
  signOut: () => Promise<void>;
  revalidate: () => Promise<void>;
  invalidate: (message: string) => void;
  clearError: () => void;
};
const Context = createContext<(Session & Actions) | null>(null);
const empty = { user: null, assignment: null };

export function useSession() {
  const session = useContext(Context);
  if (!session) throw new Error("SessionProvider is required.");
  return session;
}

export default function SessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session>({ status: "checking", ...empty, epoch: 0 });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [clientVersion, setClientVersion] = useState(0);
  const epoch = useRef(0);
  const signing = useRef(false);
  const current = useRef(session);
  current.current = session;

  const invalidate = useCallback((message: string) => {
    const next = ++epoch.current;
    setSession({ status: "anonymous", ...empty, epoch: next });
    setError(message);
    discardSupabaseBrowserClient();
    setClientVersion(value => value + 1);
  }, []);

  const verify = useCallback(async () => {
    if (signing.current) return;
    const version = ++epoch.current;
    const client = getSupabaseBrowserClient();
    try {
      const { data, error: identityError } = await client.auth.getUser();
      if (identityError || !data.user) {
        if (version === epoch.current) {
          if (current.current.status === "authenticated") invalidate("La sesión no se pudo verificar. Inicia sesión nuevamente.");
          else setSession({ status: "anonymous", ...empty, epoch: version });
        }
        return;
      }
      const assignment = await readOwnRole(data.user.id);
      if (!assignment?.active) throw new Error("Tu cuenta no tiene acceso activo a APPTA.");
      if (version === epoch.current) setSession({ status: "authenticated", user: data.user, assignment, epoch: version });
    } catch {
      if (version === epoch.current) invalidate("No se pudieron verificar los permisos. Inicia sesión nuevamente.");
    }
  }, [invalidate]);

  useEffect(() => {
    const client = getSupabaseBrowserClient();
    let active = true;
    const { data: { subscription } } = client.auth.onAuthStateChange((event, value) => {
      if (!active || signing.current || event === "INITIAL_SESSION") return;
      if (!value) {
        const next = ++epoch.current;
        setSession({ status: "anonymous", ...empty, epoch: next });
      } else if (event === "SIGNED_IN" || event === "TOKEN_REFRESHED" || event === "USER_UPDATED") {
        setTimeout(() => { if (active) void verify(); }, 0);
      }
    });
    void verify();
    const focus = () => { if (current.current.status === "authenticated") void verify(); };
    const interval = window.setInterval(() => { if (document.visibilityState === "visible") focus(); }, 30000);
    const visible = () => { if (document.visibilityState === "visible") focus(); };
    document.addEventListener("visibilitychange", visible);
    window.addEventListener("focus", focus);
    return () => { window.clearInterval(interval); document.removeEventListener("visibilitychange", visible); active = false; epoch.current++; subscription.unsubscribe(); window.removeEventListener("focus", focus); };
  }, [clientVersion, verify]);

  async function signIn(email: string, password: string) {
    if (signing.current) return null;
    signing.current = true; setBusy(true); setError(null);
    const version = ++epoch.current;
    setSession({ status: "checking", ...empty, epoch: version });
    const client = getSupabaseBrowserClient();
    try {
      const { data, error: loginError } = await client.auth.signInWithPassword({ email: email.trim(), password });
      if (loginError || !data.session || !data.user) throw new Error(signInErrorMessage(loginError));
      const { data: verified, error: identityError } = await client.auth.getUser();
      if (identityError || !verified.user) throw new Error("No se pudo verificar la cuenta.");
      const assignment = await readOwnRole(verified.user.id);
      if (!assignment?.active) throw new Error("Tu cuenta no tiene acceso activo a APPTA. Consulta al administrador.");
      if (version !== epoch.current) return null;
      setSession({ status: "authenticated", user: verified.user, assignment, epoch: version });
      return assignment;
    } catch (cause) {
      if (version === epoch.current) {
        // Replace the memory client even if server-side cleanup fails.
        void client.auth.signOut({ scope: "local" }).catch(() => undefined);
        invalidate(cause instanceof Error ? cause.message : signInErrorMessage(null));
      }
      return null;
    } finally { signing.current = false; setBusy(false); }
  }

  async function signOut() {
    if (signing.current) return;
    const client = getSupabaseBrowserClient();
    signing.current = true; setBusy(true);
    invalidate("");
    try {
      const { error: remoteError } = await client.auth.signOut({ scope: "local" });
      if (remoteError) setError("Sesión local cerrada. No se pudo confirmar el cierre remoto.");
    } catch { setError("Sesión local cerrada. No se pudo contactar al servidor."); }
    finally { signing.current = false; setBusy(false); }
  }

  return <Context.Provider value={{ ...session, busy, error, signIn, signOut, revalidate: () => verify(), invalidate, clearError: () => setError(null) }}>{children}</Context.Provider>;
}
