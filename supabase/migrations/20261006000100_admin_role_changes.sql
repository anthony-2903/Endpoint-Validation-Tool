-- Only the server can change roles. Serialize changes to preserve an active admin.
create or replace function public.appta_admin_update_role(
  p_actor_id uuid, p_user_id uuid, p_role text, p_active boolean
)
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  target public.appta_user_roles%rowtype;
begin
  if p_role is null or p_role not in ('admin', 'technician') or p_active is null then
    raise exception 'Invalid role or state';
  end if;
  perform pg_advisory_xact_lock(63062026);
  if not exists (
    select 1 from public.appta_user_roles
    where user_id = p_actor_id and role = 'admin' and active
  ) then
    raise exception 'Administrator access required';
  end if;
  select * into strict target from public.appta_user_roles where user_id = p_user_id;
  if target.role = 'admin' and target.active
     and (p_role <> 'admin' or not p_active)
     and (select count(*) from public.appta_user_roles where role = 'admin' and active) <= 1 then
    raise exception 'The last active administrator cannot be removed';
  end if;
  update public.appta_user_roles set role = p_role, active = p_active where user_id = p_user_id;
end;
$$;
revoke all on function public.appta_admin_update_role(uuid, uuid, text, boolean)
  from public, anon, authenticated;
grant execute on function public.appta_admin_update_role(uuid, uuid, text, boolean) to service_role;
