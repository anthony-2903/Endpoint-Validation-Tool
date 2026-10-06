"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { LogIn, LogOut, UserRound, X } from "lucide-react";
import { useSession } from "./SessionProvider";
import { getSupabaseBrowserClient } from "../lib/supabase-browser";

export default function SupabaseAccount() {
  const router = useRouter();
  const auth = useSession();
  const { user, assignment, busy } = auth;
  const ready = auth.status !== "checking";
  const message = auth.error;
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [passwordBusy, setPasswordBusy] = useState(false);
  const [passwordMessage, setPasswordMessage] = useState<string | null>(null);
  const dialog = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const open = () => { auth.clearError(); dialog.current?.showModal(); };
    window.addEventListener("appta-open-login", open);
    return () => window.removeEventListener("appta-open-login", open);
  }, [auth.clearError]);

  async function signIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    try {
      const role = await auth.signIn(email, password);
      if (role) { dialog.current?.close(); router.replace(role.role === "admin" ? "/admin/" : "/"); }
    } finally { setPassword(""); }
  }

  async function signOut() {
    dialog.current?.close(); setPassword("");
    await auth.signOut(); router.replace("/");
  }

  async function changePassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setPasswordBusy(true); setPasswordMessage(null);
    try {
      if (new TextEncoder().encode(newPassword).length > 72) throw new Error();
      const { error } = await getSupabaseBrowserClient().auth.updateUser({ password: newPassword });
      if (error) throw error;
      setPasswordMessage("Contraseña actualizada correctamente.");
      await auth.revalidate();
    } catch { setPasswordMessage("No se pudo actualizar la contraseña. Usa al menos 12 caracteres y verifica tu sesión."); }
    finally { setNewPassword(""); setPasswordBusy(false); }
  }

  return <div className="order-2 ml-auto min-w-0 text-xs sm:order-last sm:ml-0">
    <button type="button" disabled={!ready || busy} onClick={() => { auth.clearError(); dialog.current?.showModal(); }}
      className="flex min-h-11 items-center justify-center gap-2 rounded-sm border border-line px-3 font-semibold text-ink transition hover:border-navy hover:bg-panel disabled:opacity-60 sm:px-4">
      {user ? <UserRound size={16} aria-hidden="true"/> : <LogIn size={16} aria-hidden="true"/>}
      {user ? "Mi cuenta" : "Iniciar sesión"}
    </button>
    <noscript><span className="block max-w-48 pt-2 text-xs text-muted">Activa JavaScript para iniciar sesión.</span></noscript>
    <dialog ref={dialog} aria-labelledby="supabase-account-title" onClose={() => { setPassword(""); setNewPassword(""); setPasswordMessage(null); auth.clearError(); }}
      className="account-dialog rounded-lg border border-line bg-panel p-6 text-ink shadow-2xl sm:p-8">
      <div className="flex items-start justify-between gap-4">
        <div><p className="text-xs font-semibold uppercase tracking-widest text-navy">APPTA</p><h2 id="supabase-account-title" className="mt-2 text-2xl">{user ? "Mi cuenta" : "Iniciar sesión"}</h2></div>
        <button type="button" aria-label="Cerrar" disabled={busy} onClick={() => dialog.current?.close()} className="flex min-h-11 min-w-11 items-center justify-center rounded-sm border border-line hover:bg-surface"><X size={18}/></button>
      </div>
      {user ? <>
        <p className="mt-6 break-all text-sm">{user.email || "Usuario de APPTA"}</p>
        <p className="mt-3 text-sm text-emerald-300">Sesión iniciada</p>
        <p className="mt-2 text-xs text-muted">{assignment?.role === "admin" ? "Administrador" : "Técnico"}</p>
        {assignment?.role === "admin" && assignment.active && <Link href="/admin/" onClick={() => dialog.current?.close()} className="download-button mt-5 flex min-h-11 items-center justify-center rounded-sm px-4 py-3 text-sm font-semibold">Panel administrativo</Link>}
        <details className="mt-5 border-t border-line pt-4"><summary className="cursor-pointer text-xs text-muted">Cambiar contraseña</summary><form onSubmit={changePassword} className="mt-4 space-y-3"><label htmlFor="account-new-password" className="text-xs">Nueva contraseña</label><input id="account-new-password" type="password" required minLength={12} maxLength={72} autoComplete="new-password" disabled={passwordBusy} value={newPassword} onChange={event => setNewPassword(event.target.value)} className="admin-input" placeholder="Mínimo 12 caracteres"/><button type="submit" disabled={passwordBusy} className="min-h-11 w-full rounded-sm border border-line px-3 text-xs">{passwordBusy ? "Actualizando…" : "Actualizar contraseña"}</button>{passwordMessage && <p role="status" className="text-xs leading-5 text-muted">{passwordMessage}</p>}</form></details>
        <button type="button" disabled={busy} onClick={signOut} className="mt-6 flex min-h-11 w-full items-center justify-center gap-2 rounded-sm border border-line px-4 py-3 text-sm font-semibold hover:border-navy disabled:opacity-60"><LogOut size={16}/>Cerrar sesión</button>
      </> : <form onSubmit={signIn} className="mt-6 space-y-4">
        <div><label htmlFor="account-email" className="text-sm">Correo electrónico</label><input id="account-email" type="email" autoComplete="username" required disabled={busy} value={email} onChange={event => setEmail(event.target.value)} className="mt-2 min-h-11 w-full rounded-sm border border-line bg-surface px-3 text-base outline-offset-2"/></div>
        <div><label htmlFor="account-password" className="text-sm">Contraseña</label><input id="account-password" type="password" autoComplete="current-password" required disabled={busy} value={password} onChange={event => setPassword(event.target.value)} className="mt-2 min-h-11 w-full rounded-sm border border-line bg-surface px-3 text-base outline-offset-2"/></div>
        <button type="submit" disabled={busy} className="download-button flex min-h-11 w-full items-center justify-center gap-2 px-4 py-3 text-sm font-semibold disabled:opacity-60">{busy ? "Verificando…" : "Entrar"}</button>
        <p className="text-xs leading-5 text-muted">Utiliza la cuenta proporcionada por el administrador.</p>
      </form>}
      {message && <p role="alert" className="mt-4 text-sm leading-6 text-rose-200">{message}</p>}
    </dialog>
  </div>;
}
