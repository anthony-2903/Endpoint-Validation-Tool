-- Only this non-personal singleton is readable without signing in.
create table if not exists public.appta_service_health (
  id integer primary key check (id = 1),
  marker text not null check (marker = 'appta-db-ready')
);
insert into public.appta_service_health (id, marker) values (1, 'appta-db-ready')
on conflict (id) do nothing;
alter table public.appta_service_health enable row level security;
revoke all on table public.appta_service_health from anon, authenticated;
grant select on table public.appta_service_health to anon, authenticated;
grant all on table public.appta_service_health to service_role;
create policy appta_health_read on public.appta_service_health
for select to anon, authenticated using (id = 1);
