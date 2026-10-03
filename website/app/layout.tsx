import type { Metadata } from "next";
import "./globals.css";
export const metadata: Metadata = {
  title: "APPTA | Validación de equipos y descargas",
  description: "Descarga APPTA para Windows y consulta la guía para validar equipos antes de su entrega.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="es"><body>{children}</body></html>;
}
