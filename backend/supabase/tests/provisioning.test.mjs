import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
import ts from "typescript";

function model({ revokeActor = false, deleteFails = false } = {}) {
  let handler, actor = { role: "admin", active: true }, account = null;
  const actorId = "00000000-0000-4000-8000-000000000001";
  const newId = "00000000-0000-4000-8000-000000000002";
  const client = {
    auth: {
      getUser: async () => ({ data: { user: { id: actorId } }, error: null }),
      admin: {
        createUser: async values => {
          assert.equal(values.app_metadata.appta_provisioning, "pending");
          assert.equal(values.app_metadata.operator_profile.first_name, "María José");
          assert.equal(values.app_metadata.operator_profile.last_name, "De la Cruz");
          account = { role: "technician", active: false };
          if (revokeActor) actor = { role: "technician", active: false };
          return { data: { user: { id: newId } }, error: null };
        },
        deleteUser: async () => {
          if (deleteFails) return { error: new Error("Simulated deletion failure") };
          account = null; return { error: null };
        },
        updateUserById: async () => ({ error: null }),
      },
    },
    from: () => ({ select: () => ({ eq: (_key, id) => ({ maybeSingle: async () => ({ data: id === actorId ? { ...actor } : account, error: null }) }) }) }),
    rpc: async (_name, values) => {
      if (_name === "appta_consume_admin_request") return { data: true, error: null };
      assert.equal(values.p_actor_id, actorId);
      if (!actor.active || actor.role !== "admin") return { error: new Error("Actor is no longer an administrator") };
      account = { role: values.p_role, active: values.p_active }; return { error: null };
    },
  };
  let source = readFileSync(new URL("../functions/appta-user-admin/index.ts", import.meta.url), "utf8")
    .replace(/import \{ createClient \} from [^;]+;/, "const createClient = globalThis.fakeClient;");
  source = source.replace(/import \{ readBoundedJson, RequestInputError \} from [^;]+;/,
    readFileSync(new URL("../functions/_shared/request-security.ts", import.meta.url), "utf8").replaceAll("export ", ""));
  const output = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.None } }).outputText;
  vm.runInNewContext(output, { fakeClient: () => client, Deno: { env: { get: () => "simulated-config" }, serve: value => { handler = value; } }, Request, Response, TextEncoder, TextDecoder, Uint8Array, setTimeout, clearTimeout, Set, Map, JSON, console: { error() {} } });
  return { request: (names = { firstName: "María José", lastName: "De la Cruz" }) => handler(new Request("https://example.test", { method: "POST", headers: { Authorization: "Bearer simulated-jwt", "Content-Type": "application/json" }, body: JSON.stringify({ action: "create", email: "fixture@example.test", password: "Only-simulated-password", role: "admin", ...names }) })), account: () => account };
}

test("Account provisioning revalidates the actor before granting roles", async () => {
  const m = model({ revokeActor: true });
  assert.equal((await m.request()).status, 503);
  assert.equal(m.account(), null, "A revoked actor cannot leave an activated account behind");
});

test("Failed compensation leaves the newly created account inactive and reports recovery", async () => {
  const m = model({ revokeActor: true, deleteFails: true });
  const response = await m.request();
  assert.equal(response.status, 202);
  assert.equal((await response.json()).pending, true);
  assert.equal(m.account().active, false);
});

test("A currently authorized admin can complete provisioning", async () => {
  const m = model();
  assert.equal((await m.request()).status, 201);
  assert.equal(m.account().role, "admin");
  assert.equal(m.account().active, true);
});

test("Creating an operator requires validated first and last names before creating Auth accounts", async () => {
  for (const names of [{ firstName: "", lastName: "García" }, { firstName: "Ana", lastName: " " }, { firstName: "A".repeat(81), lastName: "García" }]) {
    const m = model();
    assert.equal((await m.request(names)).status, 400);
    assert.equal(m.account(), null);
  }
});
