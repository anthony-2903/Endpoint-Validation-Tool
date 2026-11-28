-- Profile/permission edits and deletions use the same lock as role changes.
-- The actor comes from the verified Auth identity in the Edge Function.
create or replace function public.appta_admin_edit_user(
  p_actor_id uuid, p_user_id uuid, p_first_name text, p_last_name text,
  p_role text, p_active boolean
) returns void language plpgsql security definer set search_path = '' as $$
declare
  first_name text := btrim(regexp_replace(p_first_name, '[[:space:]]+', ' ', 'g'));
  last_name text := btrim(regexp_replace(p_last_name, '[[:space:]]+', ' ', 'g'));
begin
  if first_name is null or last_name is null or char_length(first_name) not between 1 and 80
     or char_length(last_name) not between 1 and 80
     or first_name ~ '[[:cntrl:]]' or last_name ~ '[[:cntrl:]]' then
    raise exception 'Invalid operator names';
  end if;
  perform pg_advisory_xact_lock(63062026);
  -- Revalidates the actor and protects the last active admin in this transaction.
  perform public.appta_admin_update_role(p_actor_id, p_user_id, p_role, p_active);
  update auth.users set
    raw_app_meta_data = coalesce(raw_app_meta_data, '{}'::jsonb) ||
      jsonb_build_object('operator_profile', jsonb_build_object('first_name', first_name, 'last_name', last_name)),
    raw_user_meta_data = coalesce(raw_user_meta_data, '{}'::jsonb) ||
      jsonb_build_object('first_name', first_name, 'last_name', last_name, 'full_name', first_name || ' ' || last_name),
    updated_at = now()
  where id = p_user_id;
  if not found then raise exception 'Account not found'; end if;
end;
$$;

create or replace function public.appta_admin_delete_user(p_actor_id uuid, p_user_id uuid)
returns void language plpgsql security definer set search_path = '' as $$
declare target public.appta_user_roles%rowtype;
begin
  perform pg_advisory_xact_lock(63062026);
  if not exists (select 1 from public.appta_user_roles where user_id = p_actor_id and role = 'admin' and active) then
    raise exception 'Administrator access required';
  end if;
  if p_actor_id = p_user_id then raise exception 'Cannot delete your current account'; end if;
  select * into strict target from public.appta_user_roles where user_id = p_user_id;
  if target.role = 'admin' and target.active
     and (select count(*) from public.appta_user_roles where role = 'admin' and active) <= 1 then
    raise exception 'The last active administrator cannot be removed';
  end if;
  if exists (select 1 from storage.objects where owner = p_user_id or owner_id = p_user_id::text) then
    raise exception 'The account owns storage objects and requires review before deletion';
  end if;
  -- Foreign keys remove the account's identities, sessions and role in this same
  -- transaction. A storage ownership constraint, if present, rolls everything back.
  delete from auth.users where id = p_user_id;
  if not found then raise exception 'Account not found'; end if;
end;
$$;
revoke all on function public.appta_admin_edit_user(uuid, uuid, text, text, text, boolean) from public, anon, authenticated;
revoke all on function public.appta_admin_delete_user(uuid, uuid) from public, anon, authenticated;
grant execute on function public.appta_admin_edit_user(uuid, uuid, text, text, text, boolean) to service_role;
grant execute on function public.appta_admin_delete_user(uuid, uuid) to service_role;
notify pgrst, 'reload schema';
