-- Administrative creates are inactive until their role is assigned successfully.
create or replace function appta_private.create_user_role()
returns trigger language plpgsql security definer set search_path = ''
as $$
begin
  insert into public.appta_user_roles (user_id, role, active)
  values (new.id, 'technician', coalesce(new.raw_app_meta_data ->> 'appta_provisioning', '') <> 'pending')
  on conflict (user_id) do nothing;
  return new;
end;
$$;
revoke all on function appta_private.create_user_role() from public, anon, authenticated;
