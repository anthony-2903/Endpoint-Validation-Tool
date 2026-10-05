import { ArrowDown, FileText, PackageCheck } from "lucide-react";

type Release = { version: string; name: string; size: string; fileCount: number };

export default function DownloadSection({ release }: { release: Release }) {
  return <div className="download-panel rounded-sm border border-line p-5 sm:p-10" data-reveal="zoom" data-ambient>
    <span className="rounded-full border border-line bg-panel px-3 py-1 text-xs text-muted">VERSIÓN {release.version}</span>
    <div className="mt-5 grid gap-8 lg:grid-cols-[1.35fr_1fr] lg:items-center">
      <div>
        <h2 className="text-3xl tracking-tight sm:text-4xl">Descarga APPTA para Windows.</h2>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted">Obtén el ejecutable, el baseline y la guía en un solo ZIP. Incluye 11 aplicaciones base; la aprobación de TI y las comparaciones corporativas son opcionales.</p>
        <p className="mt-5 flex items-center gap-2 text-sm text-navy"><PackageCheck size={18} className="shrink-0"/> Extrae todos los archivos en una carpeta y ejecuta EndpointReadinessScanner.exe.</p>
      </div>
      <div className="download-package rounded-sm border border-navy/30 bg-panel/70 p-4 sm:p-5">
        <p className="text-sm font-semibold">Aplicación para Windows</p>
        <p className="mt-2 text-xs text-muted">{release.fileCount} archivos · {release.size}</p>
        <a href={`/downloads/${release.name}`} download className="download-button mt-5 inline-flex min-h-12 w-full items-center justify-center gap-2 px-3 py-3 text-sm font-semibold"><ArrowDown size={17} className="shrink-0"/> Descargar APPTA en ZIP</a>
        <a href={`/downloads/${release.name}.sha256`} download className="mt-4 inline-block text-xs text-muted underline underline-offset-4 hover:text-ink">SHA-256 del paquete</a>
      </div>
    </div>
    <div className="mt-8 border-t border-line pt-5">
      <a href="/downloads/Guia-APPTA.txt" download className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-navy"><FileText size={17}/> Descargar guía de uso</a>
    </div>
  </div>;
}
