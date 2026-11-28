"use client";

import { useEffect, useState, type FormEvent } from "react";
import { ArrowDown, Check, LoaderCircle, LockKeyhole, Plus, Trash2 } from "lucide-react";
import { MAX_ADDITIONS, createSoftwarePackage, softwareKey, validateSoftware, type SoftwareRule } from "../lib/software-package";

const suggestions = ["7-Zip", "Notepad++", "Mozilla Firefox", "VLC media player"];
const inputClass = "min-h-11 w-full rounded-sm border border-line bg-surface px-3 py-2.5 text-sm text-ink placeholder:text-muted focus:border-navy focus:outline-none disabled:opacity-60";

type Release = { version: string; name: string; size: string; sha256: string };
type ReadyPackage = { url: string; name: string; count: number };

export default function DownloadConfigurator({ baseSoftware, release }: { baseSoftware: SoftwareRule[]; release: Release }) {
  const [selected, setSelected] = useState<string[]>([]);
  const [custom, setCustom] = useState<SoftwareRule[]>([]);
  const [name, setName] = useState("");
  const [version, setVersion] = useState("");
  const [required, setRequired] = useState(true);
  const [formError, setFormError] = useState("");
  const [packageError, setPackageError] = useState("");
  const [busy, setBusy] = useState(false);
  const [ready, setReady] = useState<ReadyPackage | null>(null);
  const baseNames = new Set(baseSoftware.map(rule => softwareKey(rule.Name)));
  const options = suggestions.filter(option => !baseNames.has(softwareKey(option)) && !custom.some(rule => softwareKey(rule.Name) === softwareKey(option)));
  const additions: SoftwareRule[] = [
    ...options.filter(option => selected.includes(option)).map(Name => ({ Name, MinimumVersion: "", Required: true })),
    ...custom,
  ];
  const draftPending = Boolean(name.trim() || version.trim());

  useEffect(() => () => { if (ready) URL.revokeObjectURL(ready.url); }, [ready]);

  function invalidatePackage() { setReady(null); setPackageError(""); }

  function toggleOption(option: string) {
    if (!selected.includes(option) && additions.length >= MAX_ADDITIONS) {
      setFormError(`Puedes agregar hasta ${MAX_ADDITIONS} aplicaciones adicionales.`);
      return;
    }
    invalidatePackage();
    setFormError("");
    setSelected(current => current.includes(option) ? current.filter(item => item !== option) : [...current, option]);
  }

  function addSoftware(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const rule = { Name: name.trim(), MinimumVersion: version.trim(), Required: required };
    const error = validateSoftware(rule);
    if (error) { setFormError(error); return; }
    if (baseNames.has(softwareKey(rule.Name)) || selected.some(option => softwareKey(option) === softwareKey(rule.Name)) || custom.some(item => softwareKey(item.Name) === softwareKey(rule.Name))) {
      setFormError("Esta aplicación ya aparece en el checklist o en tu lista. Selecciónala allí.");
      return;
    }
    if (additions.length >= MAX_ADDITIONS) { setFormError(`Puedes agregar hasta ${MAX_ADDITIONS} aplicaciones adicionales.`); return; }
    invalidatePackage();
    setCustom(current => [...current, rule]);
    setName(""); setVersion(""); setRequired(true); setFormError("");
  }

  async function preparePackage() {
    setBusy(true); setReady(null); setPackageError("");
    try {
      const response = await fetch(`/downloads/${release.name}`, { cache: "no-store", signal: AbortSignal.timeout(60000) });
      if (!response.ok) throw new Error("No se pudo obtener el paquete. Revisa tu conexión y vuelve a intentarlo.");
      const result = await createSoftwarePackage(new Uint8Array(await response.arrayBuffer()), additions, release.sha256);
      setReady({ url: URL.createObjectURL(new Blob([result.archive], { type: "application/zip" })), name: result.name, count: result.softwareCount });
    } catch (error) {
      setPackageError(error instanceof Error && error.message.startsWith("El paquete") ? error.message : "No se pudo preparar el ZIP. Revisa tu conexión e inténtalo otra vez.");
    } finally { setBusy(false); }
  }

  return <div className="download-panel rounded-sm border border-line p-5 sm:p-10">
    <span className="rounded-full border border-line bg-panel px-3 py-1 text-xs text-muted">VERSIÓN {release.version}</span>
    <h2 className="mt-5 text-3xl tracking-tight sm:text-4xl">Prepara APPTA para tu equipo.</h2>
    <p className="mt-3 max-w-2xl text-sm leading-6 text-muted">Conserva el software base, selecciona aplicaciones adicionales o agrega otra. Descarga el paquete con la lista que APPTA deberá comprobar.</p>
    <div className="mt-8 grid min-w-0 gap-8 lg:grid-cols-[1.35fr_1fr]">
      <div className="min-w-0 space-y-7">
        <fieldset disabled={busy}>
          <legend className="flex items-center gap-2 text-sm font-semibold"><LockKeyhole size={16} className="text-navy"/> Software predeterminado</legend>
          <p className="mt-2 text-xs leading-5 text-muted">Estos {baseSoftware.length} requisitos vienen incluidos y se conservan en tu paquete.</p>
          <div className="mt-4 grid gap-2 sm:grid-cols-2">{baseSoftware.map(rule => <label key={rule.Name} className="flex min-h-12 items-center gap-3 rounded-sm border border-line bg-surface/50 px-3 py-2.5 text-xs">
            <input type="checkbox" checked disabled aria-label={`${rule.Name}, incluido en el software base`} className="h-4 w-4 shrink-0 accent-[#9ebcec]"/>
            <span className="min-w-0 flex-1">{rule.Name}{rule.MinimumVersion && <span className="mt-1 block text-muted">Desde {rule.MinimumVersion}</span>}</span><LockKeyhole size={12} className="shrink-0 text-muted"/>
          </label>)}</div>
        </fieldset>
        <fieldset disabled={busy}>
          <legend className="text-sm font-semibold">Software adicional</legend>
          <p className="mt-2 text-xs leading-5 text-muted">Las aplicaciones que marques serán obligatorias para este equipo.</p>
          <div className="mt-4 grid gap-2 sm:grid-cols-2">{options.map(option => {
            const active = selected.includes(option);
            return <label key={option} className={`flex min-h-12 cursor-pointer items-center gap-3 rounded-sm border px-3 py-3 text-sm transition ${active ? "border-navy/60 bg-navy/10" : "border-line bg-surface/50 hover:border-navy/40"}`}>
              <input type="checkbox" checked={active} onChange={() => toggleOption(option)} className="h-4 w-4 shrink-0 accent-[#9ebcec]"/>{option}
            </label>;
          })}</div>
        </fieldset>
      </div>
      <div className="min-w-0 space-y-6">
        <form onSubmit={addSoftware} className="rounded-sm border border-line bg-surface/70 p-4 sm:p-5">
          <fieldset disabled={busy} className="space-y-4">
            <legend className="mb-3 text-sm font-semibold">Agregar otra aplicación</legend>
            <p className="text-xs leading-5 text-muted">Usa el nombre que aparece en la lista de aplicaciones instaladas de Windows.</p>
            <div><label htmlFor="software-name" className="mb-2 block text-xs font-medium">Nombre del software</label><input id="software-name" value={name} onChange={event => { invalidatePackage(); setName(event.target.value); setFormError(""); }} required maxLength={120} placeholder="Ej. AutoCAD" className={inputClass} aria-describedby={formError ? "software-form-error" : undefined}/></div>
            <div><label htmlFor="software-version" className="mb-2 block text-xs font-medium">Versión mínima <span className="text-muted">(opcional)</span></label><input id="software-version" value={version} disabled={!required} onChange={event => { invalidatePackage(); setVersion(event.target.value); setFormError(""); }} maxLength={43} placeholder="Ej. 1.2.3" className={inputClass} aria-describedby="software-version-help"/><p id="software-version-help" className="mt-2 text-xs leading-5 text-muted">{required ? "Déjala vacía si solo necesitas comprobar que esté instalada." : "En aplicaciones opcionales solo se informa si están instaladas."}</p></div>
            <label className="flex min-h-11 cursor-pointer items-center gap-3 text-xs"><input type="checkbox" checked={required} onChange={event => { invalidatePackage(); setRequired(event.target.checked); if (!event.target.checked) setVersion(""); }} className="h-4 w-4 shrink-0 accent-[#9ebcec]"/> Obligatoria para este equipo</label>
            <p className="text-xs leading-5 text-muted">Una aplicación opcional se muestra en el resultado y su ausencia no impide aprobar el equipo.</p>
            {formError && <p id="software-form-error" role="alert" className="text-xs leading-5 text-red-300">{formError}</p>}
            <button type="submit" className="inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-sm border border-navy/50 px-4 py-3 text-sm font-semibold text-navy hover:bg-navy/10 disabled:opacity-50"><Plus size={16}/>Agregar a la lista</button>
          </fieldset>
        </form>
        {custom.length > 0 && <div><h3 className="text-sm font-semibold">Aplicaciones agregadas</h3><ul className="mt-3 space-y-2">{custom.map(rule => <li key={rule.Name} className="flex items-center gap-3 rounded-sm border border-line bg-surface/50 py-2 pl-3 pr-1"><div className="min-w-0 flex-1"><p className="break-words text-sm font-medium">{rule.Name}</p><p className="mt-1 text-xs text-muted">{rule.Required ? "Obligatoria" : "Opcional"}{rule.MinimumVersion ? ` · Desde ${rule.MinimumVersion}` : " · Sin versión mínima"}</p></div><button type="button" disabled={busy} aria-label={`Quitar ${rule.Name}`} onClick={() => { invalidatePackage(); setCustom(current => current.filter(item => item.Name !== rule.Name)); }} className="flex h-11 w-11 shrink-0 items-center justify-center rounded text-muted hover:bg-white/5 hover:text-ink disabled:opacity-50"><Trash2 size={16}/></button></li>)}</ul></div>}
        <div className="rounded-sm border border-navy/30 bg-panel/70 p-4 sm:p-5" aria-busy={busy}>
          <h3 className="text-sm font-semibold">Tu paquete</h3>
          <p className="mt-3 text-sm"><strong className="text-navy">{baseSoftware.length}</strong> aplicaciones base + <strong className="text-navy">{additions.length}</strong> adicionales</p>
          <p className="mt-2 text-xs leading-5 text-muted">Incluye APPTA, la configuración y la guía. Las aplicaciones seleccionadas deben estar instaladas en el equipo.</p>
          {draftPending && <p className="mt-3 text-xs leading-5 text-amber-200">Pulsa “Agregar a la lista” para incluir la aplicación que estás escribiendo, o vacía los campos.</p>}
          <button type="button" onClick={preparePackage} disabled={busy || draftPending} className="download-button mt-5 inline-flex min-h-12 w-full items-center justify-center gap-2 px-3 py-3 text-sm font-semibold disabled:cursor-not-allowed disabled:opacity-50">{busy ? <><LoaderCircle size={17} className="shrink-0 animate-spin"/>Preparando paquete…</> : <>Preparar ZIP personalizado<ArrowDown size={17} className="shrink-0"/></>}</button>
          {packageError && <p role="alert" className="mt-3 text-xs leading-5 text-red-300">{packageError}</p>}
          <div aria-live="polite">{ready && <div className="mt-4 border-t border-line pt-4"><p className="flex items-center gap-2 text-xs text-emerald-300"><Check size={16}/>Paquete listo con {ready.count} aplicaciones.</p><a href={ready.url} download={ready.name} className="mt-3 flex min-h-12 items-center justify-center gap-2 rounded-sm border border-navy px-3 py-3 text-sm font-semibold text-navy hover:bg-navy/10"><ArrowDown size={17}/>Descargar ZIP personalizado</a></div>}</div>
          <p className="mt-4 text-xs leading-5 text-muted">Esta selección se aplica solo a este paquete; no modifica el estándar ni las copias ya descargadas.</p>
        </div>
      </div>
    </div>
    <div className="mt-8 flex flex-col gap-3 border-t border-line pt-5 text-xs text-muted sm:flex-row sm:flex-wrap sm:items-center sm:justify-between"><p>Windows 10 / 11 · Paquete base {release.size} · Extrae el ZIP antes de abrir APPTA.</p><div className="flex flex-wrap gap-4"><a href={`/downloads/${release.name}`} download className="underline underline-offset-4 hover:text-ink">Descargar paquete estándar</a><a href={`/downloads/${release.name}.sha256`} download className="underline underline-offset-4 hover:text-ink">SHA-256 del paquete estándar</a></div></div>
    <noscript><p className="mt-4 text-sm text-muted">Activa JavaScript para personalizar la lista, o utiliza la descarga del paquete estándar.</p></noscript>
  </div>;
}
