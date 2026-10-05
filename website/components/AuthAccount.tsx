"use client";

import { useAuth0 } from "@auth0/auth0-react";
import { useEffect, useRef, useState } from "react";
import { LogIn, LogOut, UserRound, X } from "lucide-react";
import { authErrorMessage, authRedirectUri, safeAuthReturnPath } from "../lib/auth-config";

export default function AuthAccount() {
  const { isLoading, isAuthenticated, user, error, loginWithRedirect, logout } = useAuth0();
  const [actionError, setActionError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const dialog = useRef<HTMLDialogElement>(null);
  const message = actionError || (error ? authErrorMessage(error) : null);

  useEffect(() => {
    if (!error) return;
    // Failed callbacks must not leave codes or provider error descriptions in the URL.
    const current = new URL(window.location.href);
    for (const key of ["code", "state", "error", "error_description", "error_uri", "iss"]) current.searchParams.delete(key);
    window.history.replaceState({}, document.title, `${current.pathname}${current.search}${current.hash}`);
  }, [error]);

  async function login() {
    setActionError(null);
    setBusy(true);
    try {
      await loginWithRedirect({
        authorizationParams: { redirect_uri: authRedirectUri(window.location.origin) },
        appState: { returnTo: safeAuthReturnPath(`${window.location.pathname}${window.location.hash}`, window.location.origin) },
      });
    } catch {
      setActionError(authErrorMessage(null));
    } finally {
      setBusy(false);
    }
  }

  async function endSession() {
    setActionError(null);
    setBusy(true);
    try {
      await logout({ logoutParams: { returnTo: authRedirectUri(window.location.origin) } });
    } catch {
      setActionError("No se pudo cerrar la sesión. Comprueba tu conexión y vuelve a intentarlo.");
    } finally {
      setBusy(false);
    }
  }

  return <div className="order-2 ml-auto min-w-0 text-xs sm:order-last sm:ml-0">
    <button type="button" disabled={isLoading || busy} aria-busy={isLoading || busy}
      onClick={isAuthenticated ? () => dialog.current?.showModal() : login}
      className="flex min-h-11 items-center justify-center gap-2 rounded-sm border border-line px-3 font-semibold text-ink transition hover:border-navy hover:bg-panel disabled:cursor-wait disabled:opacity-60 sm:px-4">
      {isAuthenticated ? <UserRound size={16} aria-hidden="true"/> : <LogIn size={16} aria-hidden="true"/>}
      {isLoading ? "Conectando…" : isAuthenticated ? "Mi cuenta" : "Iniciar sesión"}
    </button>
    {message && <p role="alert" className="mt-2 max-w-56 text-xs leading-5 text-rose-200">{message}</p>}
    <noscript><span className="block max-w-48 pt-2 text-xs text-muted">Activa JavaScript para iniciar sesión.</span></noscript>
    <dialog ref={dialog} aria-labelledby="auth-account-title" className="auth-account-dialog rounded-lg border border-line bg-panel p-6 text-ink shadow-2xl sm:p-8">
      <div className="flex items-start justify-between gap-4">
        <div><p className="text-xs font-semibold uppercase tracking-widest text-navy">APPTA</p><h2 id="auth-account-title" className="mt-2 text-2xl">Mi cuenta</h2></div>
        <button type="button" aria-label="Cerrar cuenta" onClick={() => dialog.current?.close()} className="flex min-h-11 min-w-11 items-center justify-center rounded-sm border border-line hover:bg-surface"><X size={18}/></button>
      </div>
      {isAuthenticated && <>
        <p className="mt-6 break-words text-base font-semibold">{user?.name || user?.nickname || "Usuario de APPTA"}</p>
        {user?.email && <p className="mt-2 break-all text-sm text-muted">{user.email}</p>}
        <p className="mt-5 text-sm text-emerald-300">Sesión iniciada</p>
        <button type="button" disabled={busy} onClick={endSession} className="mt-6 flex min-h-11 w-full items-center justify-center gap-2 rounded-sm border border-line px-4 py-3 text-sm font-semibold hover:border-navy disabled:opacity-60"><LogOut size={16}/>Cerrar sesión</button>
      </>}
      {message && <p role="alert" className="mt-4 text-sm text-rose-200">{message}</p>}
    </dialog>
  </div>;
}
