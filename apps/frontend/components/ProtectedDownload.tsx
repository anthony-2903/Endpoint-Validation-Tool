"use client";

import { useEffect, useRef, useState } from "react";
import { ArrowDown, LockKeyhole } from "lucide-react";
import { useSession } from "./SessionProvider";
import { getSupabaseBrowserClient } from "../lib/supabase-browser";

export default function ProtectedDownload({ name, checksum = false }: { name: string; checksum?: boolean }) {
  const auth = useSession();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const loggedIn = auth.status === "authenticated";
  const latest = useRef(auth); latest.current = auth;
  const abort = useRef<AbortController | null>(null);
  useEffect(() => () => abort.current?.abort(), [auth.epoch]);

  async function download() {
    if (!loggedIn) { window.dispatchEvent(new Event("appta-open-login")); return; }
    setBusy(true); setError(null);
    const version = auth.epoch;
    const controller = new AbortController(); abort.current = controller;
    try {
      const { data } = await getSupabaseBrowserClient().auth.getSession();
      if (!data.session) { auth.invalidate("Inicia sesión para descargar."); return; }
      const response = await fetch(`/api/download?kind=${checksum ? "sha256" : "exe"}`, { headers: { Authorization: `Bearer ${data.session.access_token}` }, cache: "no-store", signal: controller.signal });
      if (!response.ok) {
        const body = await response.json().catch(() => ({}));
        if ([401, 403].includes(response.status)) auth.invalidate(body.error || "No se pudo verificar tu acceso.");
        throw new Error(body.error || "No se pudo descargar el paquete.");
      }
      const blob = await response.blob();
      if (latest.current.epoch !== version || latest.current.status !== "authenticated") return;
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a"); link.href = url; link.download = name + (checksum ? ".sha256" : "");
      document.body.appendChild(link); link.click(); link.remove(); setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (cause) { if (!controller.signal.aborted) setError(cause instanceof Error ? cause.message : "No se pudo completar la descarga."); }
    finally { setBusy(false); }
  }

  if (checksum && !loggedIn) return null;
  return <div>
    <button type="button" disabled={busy || auth.status === "checking"} onClick={download}
      className={checksum ? "mt-4 min-h-11 text-xs text-muted underline underline-offset-4" : "download-button mt-5 inline-flex min-h-12 w-full items-center justify-center gap-2 px-3 py-3 text-sm font-semibold disabled:opacity-60"}>
      {checksum ? null : loggedIn ? <ArrowDown size={17}/> : <LockKeyhole size={17}/>}
      {busy ? "Preparando descarga…" : checksum ? "SHA-256 del ejecutable" : loggedIn ? "Descargar Appta Scanner.exe" : "Iniciar sesión para descargar"}
    </button>
    {error && <p role="alert" className="mt-3 text-xs text-rose-200">{error}</p>}
  </div>;
}
