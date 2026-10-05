import type { Metadata } from "next";
import "./globals.css";
import AuthProvider from "../components/AuthProvider";
export const metadata: Metadata = {
  title: "APPTA | Validación de equipos y descargas",
  description: "Descarga el código fuente de APPTA y conoce cómo valida equipos antes de su entrega.",
};
export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="es"><body><AuthProvider>{children}</AuthProvider></body></html>;
}
