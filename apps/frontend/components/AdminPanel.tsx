"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { ArrowLeft, ArrowDown, RefreshCw, ShieldCheck, Users, UserPlus, Search, CheckCircle2, UserRoundCog, PauseCircle, Pencil, Trash2, X } from "lucide-react";
import { adminRequest, AdminApiError, type ManagedUser, type UserList } from "../lib/admin-api";
import { useSession } from "./SessionProvider";
import SupabaseAccount from "./SupabaseAccount";

type Stats = UserList["stats"];
const zero: Stats = { total: 0, active: 0, admins: 0, inactive: 0 };

export default function AdminPanel() {
  const auth = useSession();
  const router = useRouter();
  const allowed = auth.status === "authenticated" && auth.assignment?.role === "admin" && auth.assignment.active;
  const latest = useRef(auth); latest.current = auth;
  const abort = useRef<AbortController | null>(null);
  const [users, setUsers] = useState<ManagedUser[]>([]);
  const [stats, setStats] = useState(zero);
  const [page, setPage] = useState(1);
  const [hasNext, setHasNext] = useState(false);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [success, setSuccess] = useState(false);
  const [query, setQuery] = useState("");
  const [email, setEmail] = useState("");
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [password, setPassword] = useState("");
  const [role, setRole] = useState<"admin" | "technician">("technician");
  const manager = useRef<HTMLDialogElement>(null);
  const [selected, setSelected] = useState<ManagedUser | null>(null);
  const [mode, setMode] = useState<"edit" | "delete">("edit");
  const [draft, setDraft] = useState({ firstName: "", lastName: "", role: "technician", active: true });
  const [dialogError, setDialogError] = useState<string | null>(null);
  const filtered = useMemo(() => users.filter(user => `${user.email} ${user.firstName} ${user.lastName}`.toLowerCase().includes(query.trim().toLowerCase())), [users, query]);

  function stillCurrent(version: number) {
    return latest.current.epoch === version && latest.current.status === "authenticated" && latest.current.assignment?.role === "admin";
  }

  function failed(error: unknown, version: number) {
    if (!stillCurrent(version)) return;
    if (error instanceof AdminApiError && [401, 403].includes(error.status)) {
      setUsers([]); setStats(zero);
      auth.invalidate(error.message);
    } else { setSuccess(false); setMessage(error instanceof Error ? error.message : "No se pudo completar la operación."); }
  }

  async function load(targetPage: number, version = auth.epoch) {
    abort.current?.abort();
    const controller = new AbortController(); abort.current = controller;
    setLoading(true);
    try {
      const result = await adminRequest<UserList>({ action: "list", page: targetPage }, controller.signal);
      if (!stillCurrent(version) || controller.signal.aborted) return;
      setUsers(result.users); setPage(result.page); setHasNext(result.hasNext); setStats(result.stats);
    } catch (error) { if (!controller.signal.aborted) failed(error, version); }
    finally { if (stillCurrent(version) && !controller.signal.aborted) setLoading(false); }
  }

  useEffect(() => {
    manager.current?.close(); setSelected(null); setDialogError(null);
    abort.current?.abort(); setUsers([]); setStats(zero); setMessage(null); setLoading(false);
    if (allowed) void load(1, auth.epoch);
    else if (auth.status === "authenticated") router.replace("/");
    return () => abort.current?.abort();
    // Requests are tied to the single provider's permission version.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [auth.epoch, allowed]);

  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !allowed) return;
    const version = auth.epoch;
    setBusy(true); setMessage(null);
    try {
      const result = await adminRequest<{ pending?: boolean; message?: string }>({ action: "create", email, password, role, firstName, lastName });
      if (!stillCurrent(version)) return;
      setEmail(""); setFirstName(""); setLastName(""); setRole("technician");
      await load(1, version);
      if (stillCurrent(version)) { setSuccess(!result.pending); setMessage(result.message || "Cuenta creada. Ya puede iniciar sesión con los permisos asignados."); }
    } catch (error) { failed(error, version); }
    finally { setPassword(""); setBusy(false); }
  }

  async function update(user: ManagedUser, nextRole: string, active: boolean) {
    if (busy || !allowed) return;
    const version = auth.epoch;
    setBusy(true); setMessage(null);
    try {
      await adminRequest({ action: "update", userId: user.id, role: nextRole, active });
      if (!stillCurrent(version)) return;
      if (user.id === auth.user?.id) await auth.revalidate();
      else { await load(page, version); if (stillCurrent(version)) { setSuccess(true); setMessage("Permisos actualizados."); } }
    } catch (error) { failed(error, version); }
    finally { setBusy(false); }
  }

  function openManager(user: ManagedUser, action: "edit" | "delete") {
    if (busy || !allowed) return;
    setSelected(user); setMode(action); setDialogError(null);
    setDraft({ firstName: user.firstName, lastName: user.lastName, role: user.role, active: user.active });
    manager.current?.showModal();
  }

  async function manage(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!selected || busy || !allowed) return;
    const version = auth.epoch, target = selected;
    setBusy(true); setDialogError(null);
    try {
      await adminRequest({ action: mode, userId: target.id, ...(mode === "edit" ? draft : {}) });
      if (!stillCurrent(version)) return;
      manager.current?.close();
      if (target.id === auth.user?.id) await auth.revalidate();
      else {
        await load(mode === "delete" ? 1 : page, version);
        if (stillCurrent(version)) { setSuccess(true); setMessage(mode === "delete" ? "Cuenta eliminada." : "Datos del usuario actualizados."); }
      }
    } catch (error) {
      if (stillCurrent(version)) { setDialogError(error instanceof Error ? error.message : "No se pudo completar la operación."); failed(error, version); }
    } finally { setBusy(false); }
  }

  return <div className="admin-shell min-h-screen text-ink">
    <aside className="admin-sidebar">
      <Link href="/" className="admin-brand"><img src="/brand/icon-Appta.png" alt="" width={44} height={44}/><span>APPTA<small>Centro de administración</small></span></Link>
      <p className="admin-nav-label">ESPACIO DE TRABAJO</p>
      <div className="admin-nav-active"><Users size={18}/>Usuarios y permisos</div>
      <Link href="/#descarga" className="admin-nav-item"><ArrowDown size={18}/>Descargar escáner</Link>
      <Link href="/" className="admin-nav-item"><ArrowLeft size={18}/>Página informativa</Link>
      <div className="admin-sidebar-foot"><ShieldCheck size={22}/><p>Acceso controlado<small>Solo administradores activos gestionan usuarios.</small></p></div>
    </aside>
    <div className="admin-workspace">
      <header className="admin-topbar"><span className="text-xs text-muted">Administración <span className="mx-2 text-line">/</span> <span className="text-ink">Usuarios</span></span><SupabaseAccount/></header>
      <main className="admin-content">
        <div className="admin-heading"><div><p className="admin-eyebrow">CONTROL DE ACCESO</p><h1>Usuarios y permisos</h1><p>Crea cuentas para tu equipo y define quién puede administrar APPTA.</p></div>{allowed && <span className="admin-session-badge"><span/>Administrador activo</span>}</div>
        {auth.status === "checking" && <div className="admin-notice" role="status">Verificando tu sesión…</div>}
        {!allowed && auth.status !== "checking" && <div className="admin-empty"><ShieldCheck size={36}/><h2>Acceso administrativo requerido</h2><p>{auth.error || "Inicia sesión con una cuenta administradora para gestionar usuarios."}</p><button type="button" onClick={() => window.dispatchEvent(new Event("appta-open-login"))} className="download-button mt-5 rounded-sm px-5 py-3 text-sm font-semibold">Iniciar sesión</button></div>}
        {allowed && <>
          <div className="admin-stats">{[[Users,"Usuarios",stats.total,"Cuentas registradas"],[CheckCircle2,"Activos",stats.active,"Con acceso habilitado"],[UserRoundCog,"Administradores",stats.admins,"Gestionan cuentas y roles"],[PauseCircle,"Inactivos",stats.inactive,"Sin acceso a APPTA"]].map(([Icon,title,value,detail]) => { const StatIcon = Icon as typeof Users; return <article className="admin-stat" key={String(title)}><div><span>{String(title)}</span><StatIcon size={19}/></div><strong>{loading ? "—" : String(value)}</strong><small>{String(detail)}</small></article>; })}</div>
          {message && <p role="status" className={`admin-notice ${success ? "admin-notice-success" : ""}`}>{message}</p>}
          <section className="admin-create-card"><div className="admin-card-heading"><span className="admin-card-icon"><UserPlus size={21}/></span><div><h2>Crear usuario</h2><p>El técnico puede descargar. El administrador también gestiona usuarios.</p></div></div>
            <form onSubmit={create} className="admin-create-form">
              <div><label htmlFor="new-user-first-name">Nombre</label><input id="new-user-first-name" required maxLength={80} autoComplete="off" disabled={busy} value={firstName} onChange={event => setFirstName(event.target.value)} placeholder="Nombre del operador" className="admin-input"/></div>
              <div><label htmlFor="new-user-last-name">Apellido</label><input id="new-user-last-name" required maxLength={80} autoComplete="off" disabled={busy} value={lastName} onChange={event => setLastName(event.target.value)} placeholder="Apellido del operador" className="admin-input"/></div>
              <div><label htmlFor="new-user-email">Correo electrónico</label><input id="new-user-email" type="email" required maxLength={254} disabled={busy} value={email} onChange={event => setEmail(event.target.value)} placeholder="nombre@empresa.com" className="admin-input"/></div>
              <div><label htmlFor="new-user-password">Contraseña inicial</label><input id="new-user-password" type="password" required minLength={12} maxLength={72} autoComplete="new-password" disabled={busy} value={password} onChange={event => setPassword(event.target.value)} placeholder="Mínimo 12 caracteres" className="admin-input"/></div>
              <div><label htmlFor="new-user-role">Permisos de la cuenta</label><select id="new-user-role" disabled={busy} value={role} onChange={event => setRole(event.target.value as typeof role)} className="admin-input"><option value="technician">Técnico · Descargas</option><option value="admin">Administrador · Usuarios y descargas</option></select></div>
              <button type="submit" disabled={busy || loading} className="admin-primary"><UserPlus size={17}/>{busy ? "Procesando…" : "Crear cuenta"}</button>
            </form>
          </section>
          <section className="admin-users-card"><div className="admin-users-toolbar"><div><h2>Directorio de usuarios</h2><p>{users.length} cuentas en esta página</p></div><div className="admin-table-tools"><label className="admin-search"><Search size={16}/><input aria-label="Buscar nombre o correo en esta página" placeholder="Buscar nombre o correo" value={query} onChange={event => setQuery(event.target.value)}/></label><button type="button" aria-label="Actualizar usuarios" disabled={busy || loading} onClick={() => load(page)} className="admin-icon-button"><RefreshCw size={17}/></button></div></div>
            <div className="admin-table-labels"><span>USUARIO</span><span>ROL</span><span>ACCESO</span><span>OPCIONES</span></div>
            {loading ? <p role="status" className="admin-list-empty">Actualizando directorio…</p> : filtered.length === 0 ? <p className="admin-list-empty">No hay usuarios que coincidan con la búsqueda.</p> : filtered.map(user => {
              const lastAdmin = stats.admins === 1 && user.role === "admin" && user.active;
              return <article key={user.id} className="admin-user-row"><div className="admin-user-identity"><span className="admin-avatar">{(user.firstName || user.email).slice(0,1).toUpperCase()}</span><div><p className="admin-operator-name">{[user.firstName, user.lastName].filter(Boolean).join(" ") || "Nombre pendiente"}</p><p>{user.email}</p><small>{user.id === auth.user?.id ? "Tu cuenta" : user.pending ? "Creación pendiente de recuperación" : "Cuenta de APPTA"}{lastAdmin ? " · Último administrador" : ""}</small></div></div><select aria-label={`Rol de ${user.email}`} disabled={busy || lastAdmin} value={user.role} onChange={event => update(user,event.target.value,user.active)} className="admin-role-select"><option value="technician">Técnico</option><option value="admin">Administrador</option></select><button type="button" disabled={busy || lastAdmin} aria-label={`${user.active ? "Desactivar" : "Activar"} ${user.email}`} onClick={() => update(user,user.role,!user.active)} className={`admin-access ${user.active ? "admin-access-active" : ""}`}><span/>{user.active ? "Activo" : "Inactivo"}</button><div className="admin-row-actions"><button type="button" disabled={busy || loading} aria-label={`Editar ${user.email}`} onClick={() => openManager(user,"edit")}><Pencil size={14}/>Editar</button><button type="button" className="admin-delete" disabled={busy || loading || lastAdmin || user.id === auth.user?.id} aria-label={`Eliminar ${user.email}`} onClick={() => openManager(user,"delete")}><Trash2 size={14}/>Eliminar</button></div></article>;
            })}
            <div className="admin-pagination"><span>Página {page} · 50 cuentas por página</span><div><button type="button" disabled={busy || loading || page <= 1} onClick={() => load(page-1)}>Anterior</button><button type="button" disabled={busy || loading || !hasNext} onClick={() => load(page+1)}>Siguiente</button></div></div>
          </section>
        </>}
      </main>
      <dialog ref={manager} className="account-dialog admin-manager" aria-labelledby="user-manager-title" onCancel={event => { if (busy) event.preventDefault(); }} onClose={() => { setSelected(null); setDialogError(null); }}>
        <div className="admin-dialog-heading"><h2 id="user-manager-title">{mode === "edit" ? "Editar usuario" : "Eliminar usuario"}</h2><button type="button" aria-label="Cerrar opciones del usuario" disabled={busy} onClick={() => manager.current?.close()}><X size={18}/></button></div>
        <p className="admin-dialog-email">{selected?.email}</p>
        <form onSubmit={manage}>
          {mode === "edit" ? <div className="admin-edit-fields">
            <div><label htmlFor="edit-first-name">Nombre</label><input id="edit-first-name" required maxLength={80} className="admin-input" disabled={busy} value={draft.firstName} onChange={event => setDraft({ ...draft, firstName: event.target.value })}/></div>
            <div><label htmlFor="edit-last-name">Apellido</label><input id="edit-last-name" required maxLength={80} className="admin-input" disabled={busy} value={draft.lastName} onChange={event => setDraft({ ...draft, lastName: event.target.value })}/></div>
            <div><label htmlFor="edit-role">Rol</label><select id="edit-role" className="admin-input" disabled={busy || (stats.admins === 1 && selected?.role === "admin" && selected.active)} value={draft.role} onChange={event => setDraft({ ...draft, role: event.target.value })}><option value="technician">Técnico</option><option value="admin">Administrador</option></select></div>
            <label className="admin-edit-active"><input type="checkbox" disabled={busy || (stats.admins === 1 && selected?.role === "admin" && selected.active)} checked={draft.active} onChange={event => setDraft({ ...draft, active: event.target.checked })}/>Acceso activo</label>
          </div> : <p className="admin-delete-explanation">Se eliminará la cuenta de {[selected?.firstName,selected?.lastName].filter(Boolean).join(" ") || selected?.email} y perderá acceso a APPTA. Esta acción es definitiva. Los reportes ya guardados en los equipos se conservan.</p>}
          {dialogError && <p role="alert" className="admin-notice">{dialogError}</p>}
          <div className="admin-dialog-actions"><button type="button" disabled={busy} onClick={() => manager.current?.close()}>Cancelar</button><button type="submit" disabled={busy} className={mode === "delete" ? "admin-delete" : "admin-primary"}>{busy ? "Procesando…" : mode === "edit" ? "Guardar cambios" : "Eliminar cuenta"}</button></div>
        </form>
      </dialog>
    </div>
  </div>;
}
