import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import { PGlite } from "@electric-sql/pglite";

const admin = "00000000-0000-4000-8000-000000000001";
const technician = "00000000-0000-4000-8000-000000000002";
const other = "00000000-0000-4000-8000-000000000003";

test("Real SQL migrations enforce authorization, atomic history and account deactivation", async () => {
  const db = new PGlite();
  try {
    // Minimal Supabase schema fixture; no remote connection or production data.
    await db.exec(`
      create role anon; create role authenticated; create role service_role bypassrls;
      create schema auth; create schema storage;
      create table auth.users(id uuid primary key, raw_app_meta_data jsonb default '{}', raw_user_meta_data jsonb default '{}', updated_at timestamptz);
      create table auth.sessions(id uuid primary key, user_id uuid references auth.users(id) on delete cascade);
      create table auth.refresh_tokens(id bigint primary key, user_id varchar(255));
      create table storage.objects(owner uuid, owner_id text);
      create function auth.uid() returns uuid language sql stable as $$ select nullif(current_setting('request.jwt.claim.sub', true), '')::uuid $$;
      grant usage on schema public, auth to anon, authenticated, service_role;
      grant execute on function auth.uid() to authenticated;
    `);
    const directory = new URL("../migrations/", import.meta.url);
    for (const name of readdirSync(directory).filter(n => n.endsWith(".sql")).sort())
      await db.exec(readFileSync(new URL(name, directory), "utf8"));
    await db.query("insert into auth.users(id) values ($1),($2),($3)", [admin, technician, other]);
    await db.query("update public.appta_user_roles set role='admin' where user_id=$1", [admin]);
    await db.exec(`set role authenticated; select set_config('request.jwt.claim.sub', '${technician}', false);`);
    assert.deepEqual((await db.query("select user_id from public.appta_user_roles")).rows, [{ user_id: technician }]);
    await assert.rejects(db.exec("update public.appta_user_roles set role='admin'"), /permission denied/);
    await assert.rejects(db.query("select public.appta_admin_update_role($1,$1,'admin',true)", [technician]), /permission denied/);
    await assert.rejects(db.exec("select * from appta_private.admin_events"), /permission denied/);
    await db.exec("reset role; set role anon;");
    await assert.rejects(db.exec("select * from public.appta_user_roles"), /permission denied/);
    await db.exec("reset role; set role service_role;");
    await assert.rejects(db.query("select public.appta_admin_update_role($1,$2,'admin',true)", [technician, other]), /Administrator access required/);
    await assert.rejects(db.query("select public.appta_admin_update_role($1,$1,'technician',false)", [admin]), /last active administrator/);
    await db.exec("reset role;");
    await db.query("insert into auth.sessions values ($1,$2)", [other, technician]);
    await db.query("insert into auth.refresh_tokens values (1,$1)", [technician]);
    await db.exec("set role service_role;");
    await db.query("select public.appta_admin_edit_user($1,$2,'Ana','Garcia','technician',false)", [admin, technician]);
    await assert.rejects(db.exec("delete from appta_private.admin_events"), /permission denied/);
    await db.exec("reset role;");
    assert.equal((await db.query("select count(*)::int as n from auth.sessions")).rows[0].n, 0);
    assert.equal((await db.query("select count(*)::int as n from auth.refresh_tokens")).rows[0].n, 0);
    const events = (await db.query("select * from appta_private.admin_events where actor_id=$1 and target_id=$2", [admin, technician])).rows;
    assert.equal(events.length, 2);
    assert.equal(events[0].transaction_id, events[1].transaction_id);
    assert.equal(events.find(e => e.action === "role_update").after_state.active, false);
    const before = (await db.query("select count(*)::int as n from appta_private.admin_events")).rows[0].n;
    await assert.rejects(db.query("select public.appta_admin_edit_user($1,$1,'Ana','Garcia','technician',false)", [admin]), /last active administrator/);
    assert.equal((await db.query("select count(*)::int as n from appta_private.admin_events")).rows[0].n, before);
    await db.exec("set role service_role;");
    for (let i = 0; i < 60; i++) assert.equal((await db.query("select public.appta_consume_admin_request($1) as allowed", [admin])).rows[0].allowed, true);
    assert.equal((await db.query("select public.appta_consume_admin_request($1) as allowed", [admin])).rows[0].allowed, false);
    await db.query("select public.appta_admin_delete_user($1,$2)", [admin, other]);
    await db.exec("reset role;");
    assert.equal((await db.query("select count(*)::int as n from appta_private.admin_events where target_id=$1 and action='role_delete' and actor_id=$2", [other, admin])).rows[0].n, 1);
  } finally { await db.close(); }
});
