import { ArrowDown, FileText, PackageCheck } from "lucide-react";

type Release = { version: string; name: string; size: string; fileCount: number };

export default function DownloadSection({ release }: { release: Release }) {
  return <div className="download-panel rounded-sm border border-line p-5 sm:p-10">
    <span className="rounded-full border border-line bg-panel px-3 py-1 text-xs text-muted">VERSIÓN {release.version}</span>
    <div className="mt-5 grid gap-8 lg:grid-cols-[1.35fr_1fr] lg:items-center">
      <div>
        <h2 className="text-3xl tracking-tight sm:text-4xl">Descarga el código fuente de APPTA.</h2>
        <p className="mt-3 max-w-2xl text-sm leading-6 text-muted">Obtén la carpeta Endpoint-Validation-Tool-main con el código C#, la configuración, las pruebas y los audios fuente.</p>
        <p className="mt-5 flex items-center gap-2 text-sm text-navy"><PackageCheck size={18} className="shrink-0"/> Paquete para desarrollo: no incluye un ejecutable listo para usar.</p>
      </div>
      <div className="rounded-sm border border-navy/30 bg-panel/70 p-4 sm:p-5">
        <p className="text-sm font-semibold">Código fuente</p>
        <p className="mt-2 text-xs text-muted">{release.fileCount} archivos del proyecto · {release.size}</p>
        <a href={`/downloads/${release.name}`} download className="download-button mt-5 inline-flex min-h-12 w-full items-center justify-center gap-2 px-3 py-3 text-sm font-semibold"><ArrowDown size={17} className="shrink-0"/> Descargar ZIP del código fuente</a>
        <a href={`/downloads/${release.name}.sha256`} download className="mt-4 inline-block text-xs text-muted underline underline-offset-4 hover:text-ink">SHA-256 del paquete</a>
      </div>
    </div>
    <div className="mt-8 border-t border-line pt-5">
      <a href="/downloads/Guia-codigo-fuente.txt" download className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-navy"><FileText size={17}/> Descargar guía del proyecto</a>
    </div>
  </div>;
}
