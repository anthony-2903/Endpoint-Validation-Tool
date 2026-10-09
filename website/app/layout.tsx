import type { Metadata } from "next";
import "./globals.css";
import SessionProvider from "../components/SessionProvider";
export const metadata: Metadata = {
  title: "Appta Scanner | Validación de equipos y descargas",
  description: "Descarga Appta Scanner y conoce cómo valida equipos antes de su entrega.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="es"><body><SessionProvider>{children}</SessionProvider></body></html>;
}
