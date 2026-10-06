import type { Metadata } from "next";
import "./globals.css";
import SessionProvider from "../components/SessionProvider";
export const metadata: Metadata = {
  title: "APPTA | Validación de equipos y descargas",
  description: "Descarga el código fuente de APPTA y conoce cómo valida equipos antes de su entrega.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="es"><body><SessionProvider>{children}</SessionProvider></body></html>;
}
