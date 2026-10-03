import { ArrowDown, ArrowRight, Check, ShieldCheck, FileText, Monitor, LockKeyhole, Users, Wifi, RefreshCw, PackageCheck, Plus, CircleHelp } from "lucide-react";
import release from "./release.json";

const controls = [
  [Users, "Administradores locales", "Revisa los miembros del grupo y los compara con los autorizados."],
  [LockKeyhole, "BitLocker", "Comprueba el cifrado del disco y su estado de protección."],
  [ShieldCheck, "Agentes de seguridad", "Revisa los agentes, el antivirus y los perfiles de firewall en uso."],
  [PackageCheck, "Software base", "Verifica las aplicaciones requeridas y las versiones mínimas configuradas."],
  [Monitor, "Windows / KB", "Contrasta la versión de Windows y las actualizaciones con el estándar definido."],
  [RefreshCw, "Windows Update", "Consulta actualizaciones pendientes y si hace falta reiniciar."],
  [Wifi, "Wi-Fi corporativa", "Comprueba la conexión activa al SSID configurado."],
] as const;
const faqs = [
  ["¿Necesito instalar APPTA?", "No. Extrae el ZIP en una carpeta y ejecuta APPTA.exe. Mantén Baseline.json en la misma carpeta; allí se define el estándar de validación."],
  ["¿APPTA corrige los problemas encontrados?", "No. APPTA consulta el estado del equipo. El técnico realiza las correcciones y luego utiliza Revalidar pendientes para comprobarlas."],
  ["¿Dónde encuentro el reporte PDF?", "Al terminar el escaneo, utiliza Abrir PDF o Ver evidencia. Los archivos se guardan en la carpeta Evidence, junto a la aplicación. Cada nuevo escaneo completo reemplaza la evidencia anterior."],
  ["¿Qué significa que el equipo esté apto?", "El equipo está apto para entrega cuando todos los controles críticos tienen estado OK. Una falla, advertencia o control no evaluado impide aprobarlo."],
  ["¿El PDF se envía automáticamente a ServiceDesk?", "No en esta versión. Puedes adjuntarlo manualmente al ticket. La conexión directa con ServiceDesk es una mejora prevista."],
];
function Download({ className = "" }: { className?: string }) {
  return <a href={`/downloads/${release.name}`} download className={`download-button inline-flex items-center justify-center w-full gap-3 px-4 py-3.5 text-sm font-semibold transition sm:w-auto sm:px-6 ${className}`}><ArrowDown size={18} />Descargar para Windows</a>;
}
export default function Home() {
  return <>
    <a href="#contenido" className="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:bg-panel focus:p-4">Ir al contenido</a>
    <header className="site-header sticky top-0 z-30 border-b border-line backdrop-blur">
      <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-4 px-4 py-3 sm:px-6 sm:py-4 lg:px-10">
        <a href="#" aria-label="APPTA, inicio" className="flex items-center gap-4"><img src="/brand/icon-Appta.png" alt="" width={277} height={279} className="h-11 w-11 object-contain"/><span className="hidden border-l border-line pl-4 text-xs text-muted sm:block">Escáner de seguridad</span></a>
        <nav aria-label="Navegación principal" className="grid w-full grid-cols-3 items-center gap-2 text-center text-xs font-medium sm:flex sm:w-auto sm:gap-7 sm:text-sm"><a className="flex min-h-11 items-center justify-center whitespace-nowrap hover:text-navy" href="#controles">Controles</a><a className="flex min-h-11 items-center justify-center whitespace-nowrap hover:text-navy" href="#documentacion">Guía de uso</a><a href="#descarga" className="flex min-h-11 items-center justify-center gap-1 whitespace-nowrap rounded-sm bg-[#edf2fa] px-2 py-2 sm:px-4 text-[#122b50] hover:bg-[#d0dff5]">Descargas <span aria-hidden="true">↗</span></a></nav>
      </div>
    </header>
    <main id="contenido">
      <section className="hero relative overflow-hidden text-ink">
        <svg className="hero-art" viewBox="0 0 1000 900" fill="none" aria-hidden="true">
          <g stroke="currentColor" strokeWidth=".7" transform="translate(550 440) rotate(-22)">
            <circle r="325"/><circle r="295" strokeDasharray="2 7"/><circle r="200"/>
            {[60, 125, 195, 260, 320].map(r => <ellipse key={r} rx={r} ry="325"/>)}
            {[-230,-140,-50,50,140,230].map(y => <ellipse key={y} cy={y} rx={Math.sqrt(325*325-y*y)} ry="42"/>)}
            <ellipse rx="450" ry="145" transform="rotate(35)"/><ellipse rx="440" ry="165" transform="rotate(-30)"/>
            <path d="M-470 0H470M0-390V390" strokeDasharray="4 12"/>
            <circle cx="-326" cy="-96" r="5" fill="currentColor"/><circle cx="308" cy="118" r="4" fill="currentColor"/>
          </g>
        </svg>
        <div className="hero-copy relative mx-auto grid max-w-7xl items-center gap-10 px-4 py-12 sm:gap-14 sm:px-6 sm:py-16 lg:grid-cols-[1.15fr_1fr] lg:px-10 lg:py-24">
          <div><img src="/brand/iconLH-Appta-Cfondo.png" alt="APPTA · Escáner de seguridad" width={630} height={274} fetchPriority="high" className="hero-brand mb-7 h-auto w-full max-w-sm rounded-md border border-white/10"/><div className="mb-7 inline-flex items-center gap-2 rounded-full border border-white/20 bg-panel/5 px-3 py-1.5 text-xs tracking-wide"><span className="h-1.5 w-1.5 rounded-full bg-blue-300"/>APLICACIÓN DE ESCRITORIO · WINDOWS</div>
            <h1 className="max-w-xl">Cada equipo,<br/><em>listo para</em><br/>su entrega.</h1>
            <p className="mt-6 max-w-lg text-base leading-7 text-[#bbc8db]">Valida los requisitos de seguridad y software en un solo lugar. Obtén un resultado claro y un reporte PDF como evidencia de la revisión.</p>
            <div className="mt-9 flex flex-wrap gap-4"><Download/><a href="#documentacion" className="inline-flex items-center gap-2 px-2 py-3 text-sm font-medium text-ink hover:text-navy">Consultar la guía <ArrowRight size={16}/></a></div>
            <p className="mt-4 text-xs text-[#92a6c3]">Versión {release.version} <span className="mx-2">·</span> Windows 10 / 11 <span className="mx-2">·</span> {release.size}</p>
          </div>
          <div className="scan-preview min-w-0 rounded-md border border-white/15 p-2.5">
            <div className="rounded-sm bg-surface/80 text-ink"><div className="flex flex-wrap items-center justify-between gap-3 rounded-t-sm border-b border-line bg-panel px-4 py-4 sm:px-6"><span className="flex items-center gap-2 text-sm font-semibold"><img src="/brand/icon-Appta.png" alt="" width={277} height={279} className="h-6 w-6 shrink-0 object-contain"/> APPTA · Validación de equipo</span><span className="text-[10px] uppercase tracking-wider text-muted">Vista de ejemplo</span></div>
              <div className="p-4 sm:p-6"><p className="text-xs text-muted">RESULTADO DEL ESCANEO</p><div className="my-3 flex items-center gap-3"><span className="rounded-full bg-emerald-400/10 p-2 text-emerald-300"><Check size={22}/></span><div><p className="text-xl font-semibold">Apto para entrega</p><p className="mt-1 text-xs text-muted">7 de 7 controles completos</p></div></div>
                <div className="mt-6 space-y-0">{controls.map(([, title]) => <div key={title} className="flex items-center justify-between gap-3 border-b border-line py-2.5 text-xs"><span>{title}</span><span className="flex shrink-0 items-center gap-1.5 font-medium text-emerald-300"><Check size={13}/> OK</span></div>)}</div>
                <div className="mt-5 flex items-center gap-3 rounded-lg border border-line bg-panel p-3"><FileText size={21} className="text-navy"/><div><p className="text-xs font-semibold">Reporte.pdf</p><p className="mt-1 text-[11px] text-muted">Evidencia de la validación</p></div><Check size={16} className="ml-auto text-emerald-300"/></div>
              </div>
            </div>
          </div>
        </div>
      </section>
      <div className="border-b border-line bg-surface"><div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-6 px-6 py-6 lg:px-10"><p className="text-sm text-muted">Una revisión consistente.<br/><span className="font-medium text-ink">Evidencia para cada entrega.</span></p><div className="flex flex-wrap gap-6 text-xs font-medium text-muted">{["7 controles de validación", "Reporte PDF incluido", "Consultas de solo lectura"].map(t => <span className="flex items-center gap-2" key={t}><Check size={16} className="text-navy"/>{t}</span>)}</div></div></div>
      <section id="controles" className="mx-auto max-w-7xl px-4 py-12 sm:px-6 sm:py-20 lg:px-10">
        <p className="text-xs font-semibold section-label uppercase tracking-[.18em] text-navy">Alcance de la revisión</p><div className="mt-3 flex flex-wrap items-end justify-between gap-5"><h2 className="text-3xl tracking-tight sm:text-4xl">Siete controles. Una decisión clara.</h2><p className="max-w-md text-sm leading-6 text-muted">APPTA reúne las comprobaciones necesarias para evaluar el equipo antes de entregarlo al usuario.</p></div>
        <div className="mt-10 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{controls.map(([Icon,title,description],i) => <article key={title} className="control-card rounded-sm border border-line p-6"><div className="mb-4 flex items-center justify-between"><Icon size={24} strokeWidth={1.5} className="text-navy"/><span className="font-mono text-xs text-[#92a6c3]">0{i+1}</span></div><h3 className="font-semibold">{title}</h3><p className="mt-2 text-sm leading-6 text-muted">{description}</p></article>)}<article className="flex flex-col justify-center rounded-sm border border-line bg-panel p-7 sm:col-span-1 lg:col-span-2"><p className="font-semibold text-navy">El estándar lo define tu organización.</p><p className="mt-2 max-w-lg text-sm leading-6 text-muted">Revisa Baseline.json antes de utilizar la herramienta. Define las aplicaciones, los requisitos de Windows, los administradores autorizados y el SSID corporativo.</p><a href="#configuracion" className="mt-4 flex items-center gap-2 text-sm font-semibold text-navy">Ver configuración <ArrowRight size={15}/></a></article></div>
      </section>
      <section id="documentacion" className="border-y border-line bg-surface"><div className="mx-auto grid max-w-7xl gap-10 px-4 py-12 sm:gap-12 sm:px-6 sm:py-20 lg:grid-cols-[.65fr_1.35fr] lg:px-10"><div><p className="text-xs font-semibold section-label uppercase tracking-[.18em] text-navy">Documentación</p><h2 className="mt-3 text-3xl tracking-tight sm:text-4xl">De la descarga<br/>a la evidencia.</h2><p className="mt-5 max-w-sm text-sm leading-6 text-muted">Una guía breve para comenzar la validación y entender sus resultados.</p><a href="/downloads/Guia-APPTA.txt" download className="mt-6 inline-flex items-center gap-2 text-sm font-semibold text-navy"><FileText size={17}/> Descargar guía de uso</a></div><div className="space-y-8">{[
        ["01", "Descarga y prepara", "Descarga el ZIP y extrae todos los archivos en una carpeta con permisos de escritura. APPTA.exe y Baseline.json deben permanecer juntos."],
        ["02", "Revisa el estándar", "Configura Baseline.json con los requisitos aprobados. La lista de administradores y las reglas de Windows deben definirse antes del uso operativo."],
        ["03", "Ejecuta el escaneo", "Abre APPTA.exe, acepta la solicitud de permisos de administrador e inicia el escaneo completo. Selecciona cada control para consultar su detalle."],
        ["04", "Corrige, revalida y guarda", "Corrige los pendientes fuera de APPTA y pulsa Revalidar pendientes. Abre el PDF final y adjúntalo al ticket como evidencia de la revisión."],
      ].map(([n,t,d]) => <div className="flex gap-3 sm:gap-5" key={n}><span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full border border-line bg-panel font-mono text-xs text-navy">{n}</span><div><h3 className="font-semibold">{t}</h3><p className="mt-2 text-sm leading-6 text-muted">{d}</p></div></div>)}</div></div></section>
      <section id="configuracion" className="mx-auto grid max-w-7xl gap-10 px-4 py-12 sm:px-6 sm:py-16 lg:grid-cols-2 lg:px-10"><div><h2 className="text-2xl">Cómo interpretar los resultados</h2><div className="mt-5 space-y-3">{[["OK","Cumple el requisito.","bg-emerald-400/10 text-emerald-300"],["FALLA","Se encontró un incumplimiento.","bg-red-400/10 text-red-300"],["ADVERTENCIA","Falta definir un requisito o revisar la configuración.","bg-amber-400/10 text-amber-200"],["NO EVALUADO","No fue posible completar la consulta.","bg-white/5 text-[#bbc8db]"]].map(([s,d,c]) => <div key={s} className="flex flex-wrap items-center gap-3 text-sm"><span className={`min-w-32 rounded px-2.5 py-1.5 text-center text-[11px] font-semibold ${c}`}>{s}</span><span className="text-muted">{d}</span></div>)}</div></div><div className="border-l-2 border-navy pl-6"><h2 className="text-2xl">Antes de empezar</h2><ul className="mt-5 list-disc space-y-3 pl-4 text-sm leading-6 text-muted"><li>Windows 10 o Windows 11 con .NET Framework 4.x.</li><li>Permisos de administrador y una carpeta con acceso de escritura.</li><li>Las versiones mínimas de software solo se exigen si están configuradas.</li><li>En esta versión, las reglas de agentes de seguridad están definidas en la aplicación; editar SecurityAgents no cambia la evaluación.</li><li>Las aplicaciones portables pueden no aparecer en el inventario.</li></ul></div></section>
      <section id="descarga" className="mx-auto max-w-7xl px-4 pb-12 sm:px-6 sm:pb-16 lg:px-10"><div className="download-panel grid gap-8 rounded-sm border border-line p-5 sm:p-10 lg:grid-cols-[1fr_auto]"><div><span className="rounded-full border border-line bg-panel px-3 py-1 text-xs text-muted">VERSIÓN {release.version}</span><h2 className="mt-5 text-3xl tracking-tight sm:text-4xl">Todo listo para tu próxima revisión.</h2><p className="mt-3 text-sm leading-6 text-muted">El paquete incluye la aplicación de escritorio, la configuración y la guía.<br/>Extrae el ZIP antes de ejecutar APPTA.</p><p className="mt-5 text-xs text-muted">Windows 10 / 11 · ZIP · {release.size}</p></div><div className="flex flex-col justify-center gap-3"><Download/><a href={`/downloads/${release.name}.sha256`} download className="text-center text-xs text-muted underline underline-offset-4">Descargar verificación SHA-256</a></div></div></section>
      <section className="mx-auto max-w-3xl px-4 pb-12 sm:px-6 sm:pb-20"><div className="mb-6 flex items-center gap-3"><CircleHelp size={22} className="text-navy"/><h2 className="text-3xl tracking-tight">Preguntas frecuentes</h2></div>{faqs.map(([q,a]) => <details key={q} className="group border-b border-line"><summary className="flex cursor-pointer list-none items-center justify-between gap-5 py-5 text-sm font-semibold">{q}<Plus size={17} className="plus shrink-0 text-muted transition-transform"/></summary><p className="pb-5 pr-6 text-sm leading-6 text-muted">{a}</p></details>)}</section>
    </main>
    <footer className="border-t border-line">
      <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-10">
        <div className="grid justify-items-center gap-6 md:grid-cols-3">
          <a href="#" aria-label="APPTA, volver al inicio" className="logo-tile block"><img src="/brand/iconLH-Appta.png" alt="APPTA · Escáner de seguridad" width={633} height={230} loading="lazy" className="h-full w-full object-contain"/></a>
          <div className="logo-tile"><img src="/brand/Indra.png" alt="Indra Group" loading="lazy" className="h-full w-full object-contain"/></div>
          <div className="logo-tile"><img src="/brand/Chinalco.png" alt="Chinalco" loading="lazy" className="h-full w-full object-contain"/></div>
        </div>
        <div className="mt-6 flex flex-col items-center justify-between gap-3 text-center text-xs text-muted md:flex-row md:text-left"><p>Validación de equipos antes de la entrega.</p><p>APPTA {release.version} · Centro de descargas</p></div>
      </div>
    </footer>
  </>;
}
