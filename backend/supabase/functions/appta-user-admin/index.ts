import { createClient } from "npm:@supabase/supabase-js@2.117.2";

import { readBoundedJson, RequestInputError } from "../_shared/request-security.ts";

const origins = new Set([
  "https://endpoint-validation-tool.anthony-janampa.workers.dev",
  "http://127.0.0.1:4179", "http://127.0.0.1:3000", "http://localhost:3000",
]);

Deno.serve(async (request: Request) => {
  const origin = request.headers.get("origin");
  const headers = {
    "Content-Type": "application/json", "Cache-Control": "no-store", "Vary": "Origin",
    "Access-Control-Allow-Origin": origin && origins.has(origin) ? origin : "https://endpoint-validation-tool.anthony-janampa.workers.dev",
    "Access-Control-Allow-Headers": "authorization, apikey, content-type, x-client-info",
    "Access-Control-Allow-Methods": "POST, OPTIONS",
    "X-Content-Type-Options": "nosniff",
  };
  const reply = (body: unknown, status = 200) => new Response(JSON.stringify(body), {
    status, headers: { ...headers, ...(status === 429 ? { "Retry-After": "60" } : {}) },
  });
  if (origin && !origins.has(origin)) return reply({ error: "Origen no permitido." }, 403);
  if (request.method === "OPTIONS") return new Response(null, { status: 204, headers });
  if (request.method !== "POST") return reply({ error: "Método no permitido." }, 405);
  const authorization = request.headers.get("authorization");
  if (!authorization?.startsWith("Bearer ") || authorization.length > 10000) return reply({ error: "Inicia sesión para continuar." }, 401);

  try {
    const url = Deno.env.get("SUPABASE_URL");
    const secret = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY");
    if (!url || !secret) return reply({ error: "El servicio administrativo no está configurado." }, 503);
    const admin = createClient(url, secret, { auth: { persistSession: false, autoRefreshToken: false },
      global: { fetch: (input, init) => fetch(input, { ...init, signal: init?.signal ? AbortSignal.any([init.signal, AbortSignal.timeout(15000)]) : AbortSignal.timeout(15000) }) },
    });
    const { data: identity, error: authError } = await admin.auth.getUser(authorization.slice(7));
    if (authError || !identity.user) return reply({ error: "La sesión no es válida." }, 401);
    const actorId = identity.user.id;
    const { data: actor, error: roleError } = await admin.from("appta_user_roles").select("role, active").eq("user_id", actorId).maybeSingle();
    if (roleError) return reply({ error: "No se pudieron verificar los permisos." }, 503);
    if (actor?.role !== "admin" || actor.active !== true) return reply({ error: "Se requiere una cuenta administradora activa." }, 403);

    const { data: allowed, error: limitError } = await admin.rpc("appta_consume_admin_request", { p_actor_id: actorId });
    if (limitError) return reply({ error: "No se pudo verificar el límite de solicitudes." }, 503);
    if (allowed !== true) return reply({ error: "Demasiadas solicitudes. Espera un minuto." }, 429);
    const body = await readBoundedJson(request);

    if (body.action === "list") {
      const page = body.page ?? 1;
      if (typeof page !== "number" || !Number.isInteger(page) || page < 1 || page > 10000) return reply({ error: "Página inválida." }, 400);
      const { data, error } = await admin.auth.admin.listUsers({ page, perPage: 50 });
      if (error) return reply({ error: "No se pudo consultar la lista de usuarios." }, 503);
      const ids = data.users.map(user => user.id);
      const { data: roles, error: rolesError } = ids.length
        ? await admin.from("appta_user_roles").select("user_id, role, active").in("user_id", ids)
        : { data: [], error: null };
      if (rolesError) return reply({ error: "No se pudieron consultar los roles." }, 503);
      const roleMap = new Map((roles ?? []).map(row => [row.user_id, row]));
      const [total, active, admins] = await Promise.all([
        admin.from("appta_user_roles").select("user_id", { count: "exact", head: true }),
        admin.from("appta_user_roles").select("user_id", { count: "exact", head: true }).eq("active", true),
        admin.from("appta_user_roles").select("user_id", { count: "exact", head: true }).eq("role", "admin").eq("active", true),
      ]);
      if (total.error || active.error || admins.error) return reply({ error: "No se pudieron consultar las estadísticas." }, 503);
      return reply({ stats: { total: total.count ?? 0, active: active.count ?? 0, admins: admins.count ?? 0, inactive: (total.count ?? 0) - (active.count ?? 0) }, users: data.users.map(user => ({
        id: user.id, email: user.email ?? "Sin correo", createdAt: user.created_at,
        firstName: user.app_metadata?.operator_profile?.first_name ?? "",
        lastName: user.app_metadata?.operator_profile?.last_name ?? "",
        role: roleMap.get(user.id)?.role ?? "technician", active: roleMap.get(user.id)?.active ?? false,
        pending: user.app_metadata?.appta_provisioning === "pending" && roleMap.get(user.id)?.active !== true,
      })), page, hasNext: data.users.length === 50 });
    }

    if (body.action === "create") {
      const email = typeof body.email === "string" ? body.email.trim().toLowerCase() : "";
      const password = typeof body.password === "string" ? body.password : "";
      const role = body.role ?? "technician";
      const firstName = typeof body.firstName === "string" ? body.firstName.trim().replace(/\s+/g, " ") : "";
      const lastName = typeof body.lastName === "string" ? body.lastName.trim().replace(/\s+/g, " ") : "";
      const validName = (value: string) => value.length >= 1 && value.length <= 80 && !/[\u0000-\u001f\u007f]/.test(value);
      if (!validName(firstName) || !validName(lastName)) return reply({ error: "Ingresa nombre y apellido (hasta 80 caracteres cada uno)." }, 400);
      if (email.length > 254 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email) ||
          password.length < 12 || new TextEncoder().encode(password).length > 72 ||
          (typeof role !== "string" || !["admin", "technician"].includes(role))) return reply({ error: "Revisa el correo, el rol y la contraseña (mínimo 12 caracteres; máximo 72 bytes)." }, 400);
      const { data, error } = await admin.auth.admin.createUser({ email, password, email_confirm: true,
        user_metadata: { first_name: firstName, last_name: lastName, full_name: `${firstName} ${lastName}` },
        app_metadata: { appta_provisioning: "pending", operator_profile: { first_name: firstName, last_name: lastName } },
      });
      if (error || !data.user) return reply({ error: "No se pudo crear la cuenta. Comprueba si el correo ya existe y revisa la contraseña." }, 400);
      const { error: saveError } = await admin.rpc("appta_admin_update_role", { p_actor_id: actorId, p_user_id: data.user.id, p_role: role, p_active: true });
      if (saveError) {
        // A lost RPC reply may still mean the transaction committed. Confirm state first.
        const { data: saved, error: readError } = await admin.from("appta_user_roles").select("role, active").eq("user_id", data.user.id).maybeSingle();
        if (readError) return reply({ id: data.user.id, pending: true, message: "La cuenta fue creada; comprueba su estado antes de reintentar." }, 202);
        if (saved?.active === true && saved.role === role) {
          await admin.auth.admin.updateUserById(data.user.id, { app_metadata: { appta_provisioning: "ready" } });
          return reply({ id: data.user.id }, 201);
        }
        const { error: rollbackError } = await admin.auth.admin.deleteUser(data.user.id);
        if (rollbackError) {
          console.error("APPTA provisioning recovery required", data.user.id);
          return reply({ id: data.user.id, pending: true, message: "La cuenta quedó inactiva y pendiente de recuperación. Puedes revisarla en la lista." }, 202);
        }
        return reply({ error: "No se pudo asignar el rol. La cuenta nueva fue retirada." }, 503);
      }
      await admin.auth.admin.updateUserById(data.user.id, { app_metadata: { appta_provisioning: "ready" } });
      return reply({ id: data.user.id }, 201);
    }

    if (body.action === "edit" || body.action === "delete") {
      if (typeof body.userId !== "string" || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(body.userId))
        return reply({ error: "Usuario inválido." }, 400);
      if (body.action === "delete") {
        if (body.userId === actorId) return reply({ error: "No puedes eliminar tu propia cuenta desde esta sesión." }, 409);
        const { error } = await admin.rpc("appta_admin_delete_user", { p_actor_id: actorId, p_user_id: body.userId });
        if (error) return reply({ error: "No se pudo eliminar la cuenta. Debe conservarse un administrador activo; las cuentas con archivos almacenados pueden requerir revisión." }, 409);
        return reply({ ok: true });
      }
      const firstName = typeof body.firstName === "string" ? body.firstName.trim().replace(/\s+/g, " ") : "";
      const lastName = typeof body.lastName === "string" ? body.lastName.trim().replace(/\s+/g, " ") : "";
      if (!firstName || !lastName || firstName.length > 80 || lastName.length > 80 ||
          /[\u0000-\u001f\u007f]/.test(firstName + lastName) || (typeof body.role !== "string" || !["admin", "technician"].includes(body.role)) || typeof body.active !== "boolean")
        return reply({ error: "Revisa nombre, apellido, rol y estado de acceso." }, 400);
      const { error } = await admin.rpc("appta_admin_edit_user", {
        p_actor_id: actorId, p_user_id: body.userId, p_first_name: firstName, p_last_name: lastName, p_role: body.role, p_active: body.active,
      });
      if (error) return reply({ error: "No se pudo guardar la cuenta. Debe conservarse al menos un administrador activo." }, 409);
      return reply({ ok: true });
    }

    if (body.action === "update") {
      if (typeof body.userId !== "string" || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(body.userId) ||
          (typeof body.role !== "string" || !["admin", "technician"].includes(body.role)) || typeof body.active !== "boolean") return reply({ error: "Rol, usuario o estado inválido." }, 400);
      const { error } = await admin.rpc("appta_admin_update_role", { p_actor_id: actorId, p_user_id: body.userId, p_role: body.role, p_active: body.active });
      if (error) return reply({ error: "No se pudo actualizar el usuario. Debe conservarse al menos un administrador activo." }, 409);
      if (body.active) {
        const { data: target } = await admin.auth.admin.getUserById(body.userId);
        if (target.user?.app_metadata?.appta_provisioning === "pending") await admin.auth.admin.updateUserById(body.userId, { app_metadata: { appta_provisioning: "ready" } });
      }
      return reply({ ok: true });
    }
    return reply({ error: "Operación no permitida." }, 400);
  } catch (error) {
    if (error instanceof RequestInputError) return reply({ error: error.message }, error.status);
    return reply({ error: "El servicio no pudo completar la solicitud." }, 503);
  }
});
