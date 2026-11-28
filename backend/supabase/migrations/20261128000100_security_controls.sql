-- Atomic administrative history and cross-instance request budget.
-- No foreign keys to accounts: history survives account deletion.
begin;
create table appta_private.admin_events (
  event_id bigint generated always as identity primary key,
  occurred_at timestamptz not null default clock_timestamp(),
  actor_id uuid,
  target_id uuid not null,
  action text not null,
  before_state jsonb,
  after_state jsonb,
  transaction_id bigint not null default txid_current()
);
alter table appta_private.admin_events enable row level security;
revoke all on appta_private.admin_events from public, anon, authenticated, service_role;
grant select on appta_private.admin_events to service_role;
create or replace function appta_private.audit_role_change()
returns trigger language plpgsql security definer set search_path = '' as $$
declare actor uuid := nullif(current_setting('appta.actor_id', true), '')::uuid;
begin
  insert into appta_private.admin_events(actor_id, target_id, action, before_state, after_state)
  values (actor, coalesce(new.user_id, old.user_id), 'role_' || lower(tg_op),
    case when tg_op <> 'INSERT' then jsonb_build_object('role', old.role, 'active', old.active) end,
    case when tg_op <> 'DELETE' then jsonb_build_object('role', new.role, 'active', new.active) end);
  return coalesce(new, old);
end;
$$;
revoke all on function appta_private.audit_role_change() from public, anon, authenticated, service_role;
create trigger appta_audit_role after insert or update or delete on public.appta_user_roles
for each row execute function appta_private.audit_role_change();

create or replace function appta_private.audit_profile_change()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
  if old.raw_app_meta_data->'operator_profile' is distinct from new.raw_app_meta_data->'operator_profile' then
    insert into appta_private.admin_events(actor_id, target_id, action, before_state, after_state)
    values (nullif(current_setting('appta.actor_id', true), '')::uuid, new.id, 'profile_update',
      old.raw_app_meta_data->'operator_profile', new.raw_app_meta_data->'operator_profile');
  end if;
  return new;
end;
$$;
revoke all on function appta_private.audit_profile_change() from public, anon, authenticated, service_role;
create trigger appta_audit_profile after update on auth.users
for each row execute function appta_private.audit_profile_change();

create or replace function appta_private.revoke_disabled_sessions()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
  if old.active and not new.active then
    delete from auth.refresh_tokens where user_id = new.user_id::text;
    delete from auth.sessions where user_id = new.user_id;
  end if;
  return new;
end;
$$;
revoke all on function appta_private.revoke_disabled_sessions() from public, anon, authenticated, service_role;
create trigger appta_revoke_disabled_sessions after update of active on public.appta_user_roles
for each row execute function appta_private.revoke_disabled_sessions();

create table appta_private.admin_request_budgets (
  actor_id uuid primary key references auth.users(id) on delete cascade,
  window_start timestamptz not null,
  requests integer not null
);
alter table appta_private.admin_request_budgets enable row level security;
revoke all on appta_private.admin_request_budgets from public, anon, authenticated, service_role;
create or replace function public.appta_consume_admin_request(p_actor_id uuid)
returns boolean language plpgsql security definer set search_path = '' as $$
declare used integer; window_time timestamptz := date_trunc('minute', clock_timestamp());
begin
  if not exists(select 1 from public.appta_user_roles where user_id = p_actor_id and role = 'admin' and active) then
    return false;
  end if;
  insert into appta_private.admin_request_budgets as budget(actor_id, window_start, requests)
  values(p_actor_id, window_time, 1)
  on conflict(actor_id) do update set window_start = excluded.window_start,
    requests = case when budget.window_start = excluded.window_start then least(budget.requests + 1, 61) else 1 end
  returning requests into used;
  return used <= 60;
end;
$$;
revoke all on function public.appta_consume_admin_request(uuid) from public, anon, authenticated;
grant execute on function public.appta_consume_admin_request(uuid) to service_role;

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
  perform set_config('appta.actor_id', p_actor_id::text, true);
  update public.appta_user_roles set role = p_role, active = p_active where user_id = p_user_id;
end;
$$;
revoke all on function public.appta_admin_update_role(uuid, uuid, text, boolean)
  from public, anon, authenticated;
grant execute on function public.appta_admin_update_role(uuid, uuid, text, boolean) to service_role;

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
  perform set_config('appta.actor_id', p_actor_id::text, true);
  delete from auth.users where id = p_user_id;
  if not found then raise exception 'Account not found'; end if;
end;
$$;
revoke all on function public.appta_admin_edit_user(uuid, uuid, text, text, text, boolean) from public, anon, authenticated;
revoke all on function public.appta_admin_delete_user(uuid, uuid) from public, anon, authenticated;
grant execute on function public.appta_admin_edit_user(uuid, uuid, text, text, text, boolean) to service_role;
grant execute on function public.appta_admin_delete_user(uuid, uuid) to service_role;
notify pgrst, 'reload schema';

commit;
