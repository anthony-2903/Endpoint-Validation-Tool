export { supabaseConfig } from "../../../shared/config/supabase-public.ts";

export function signInErrorMessage(error: { code?: string } | null): string {
  if (error?.code === "invalid_credentials") return "Correo o contraseña incorrectos.";
  if (error?.code === "email_not_confirmed") return "Confirma tu correo antes de iniciar sesión.";
  if (error?.code === "over_request_rate_limit") return "Hay demasiados intentos. Espera un momento y vuelve a intentarlo.";
  return "No se pudo iniciar sesión. Comprueba tu conexión y vuelve a intentarlo.";
}
