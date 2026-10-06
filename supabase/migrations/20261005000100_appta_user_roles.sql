-- Execute in the Supabase SQL Editor as the project owner.
-- Creates application authorization data, not accounts or passwords.
begin;

create table if not exists public.appta_user_roles (
  user_id uuid primary key references auth.users(id) on delete cascade,
  role text not null default 'technician'
    check (role in ('admin', 'technician')),
  active boolean not null default true,
  created_at timestamptz not null default now()
);

alter table public.appta_user_roles enable row level security;

revoke all on table public.appta_user_roles from public, anon, authenticated, service_role;
grant select on table public.appta_user_roles to authenticated;
grant select, insert, update, delete on table public.appta_user_roles to service_role;

drop policy if exists appta_read_own_role on public.appta_user_roles;
create policy appta_read_own_role
  on public.appta_user_roles for select
  to authenticated
  using ((select auth.uid()) = user_id);

-- No INSERT/UPDATE/DELETE privileges or policies for browser clients.
-- New accounts receive technician; user-editable metadata is never trusted.
create schema if not exists appta_private;
revoke all on schema appta_private from public, anon, authenticated;

create or replace function appta_private.create_user_role()
returns trigger
language plpgsql
security definer
set search_path = ''
as $$
begin
  insert into public.appta_user_roles (user_id, role)
  values (new.id, 'technician')
  on conflict (user_id) do nothing;
  return new;
end;
$$;

revoke all on function appta_private.create_user_role() from public, anon, authenticated;

drop trigger if exists appta_auth_user_created on auth.users;
create trigger appta_auth_user_created
  after insert on auth.users
  for each row execute function appta_private.create_user_role();

-- Existing accounts get a role without overwriting already-assigned admins.
insert into public.appta_user_roles (user_id, role)
select id, 'technician' from auth.users
on conflict (user_id) do nothing;

commit;
