import { createClient, type SupabaseClient } from "@supabase/supabase-js";
import { supabaseConfig } from "./supabase-config";

let client: SupabaseClient | undefined;

export function discardSupabaseBrowserClient() {
  const old = client;
  client = undefined;
  if (old) void old.auth.dispose();
}

export function getSupabaseBrowserClient(): SupabaseClient {
  if (typeof window === "undefined") throw new Error("El cliente de autenticación solo se inicia en el navegador.");
  client ??= createClient(supabaseConfig.url, supabaseConfig.publishableKey, {
    auth: { persistSession: false, autoRefreshToken: true, detectSessionInUrl: false },
    global: { fetch: (input, init) => fetch(input, { ...init, signal: init?.signal ? AbortSignal.any([init.signal, AbortSignal.timeout(15000)]) : AbortSignal.timeout(15000) }) },
  });
  return client;
}
