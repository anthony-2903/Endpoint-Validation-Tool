import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
import ts from "typescript";

const actorId = "00000000-0000-4000-8000-000000000001", targetId = "00000000-0000-4000-8000-000000000002";
function model(role = "admin", rpcError = null, allowed = true, active = true) {
  let handler;
  const calls = [];
  const client = {
    auth: { getUser: async () => ({ data: { user: { id: actorId } }, error: null }) },
    from: () => ({ select: () => ({ eq: () => ({ maybeSingle: async () => ({ data: { role, active }, error: null }) }) }) }),
    rpc: async (name, args) => { if (name === "appta_consume_admin_request") return { data: allowed, error: null }; calls.push({ name, args }); return { error: rpcError }; },
  };
  let source = readFileSync(new URL("../functions/appta-user-admin/index.ts", import.meta.url), "utf8").replace(/import \{ createClient \} from [^;]+;/, "const createClient = globalThis.fakeClient;");
  source = source.replace(/import \{ readBoundedJson, RequestInputError \} from [^;]+;/,
    readFileSync(new URL("../functions/_shared/request-security.ts", import.meta.url), "utf8").replaceAll("export ", ""));
  const output = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.None } }).outputText;
  vm.runInNewContext(output, { fakeClient: () => client, Deno: { env: { get: () => "config" }, serve: value => { handler = value; } }, Request, Response, TextEncoder, TextDecoder, Uint8Array, setTimeout, clearTimeout, Set, Map, JSON, console });
  return { calls, request: body => handler(new Request("https://test.example", { method: "POST", headers: { Authorization: "Bearer test-token", "Content-Type": "application/json" }, body: JSON.stringify(body) })) };
}

test("Edit uses the verified actor and passes normalized names and permissions to one transaction", async () => {
  const m = model();
  const result = await m.request({ action: "edit", actorId: targetId, userId: targetId, firstName: "  Ana   María ", lastName: " García ", role: "technician", active: true });
  assert.equal(result.status, 200);
  assert.equal(m.calls.length, 1);
  assert.equal(m.calls[0].name, "appta_admin_edit_user");
  assert.equal(m.calls[0].args.p_actor_id, actorId);
  assert.equal(m.calls[0].args.p_first_name, "Ana María");
});

test("Invalid edits and current-account deletion cannot reach privileged SQL", async () => {
  const m = model();
  assert.equal((await m.request({ action: "edit", userId: targetId, firstName: "", lastName: "García", role: "admin", active: true })).status, 400);
  assert.equal((await m.request({ action: "delete", userId: actorId })).status, 409);
  assert.equal(m.calls.length, 0);
});

test("Technicians cannot edit or delete users, even with a spoofed actor", async () => {
  const m = model("technician");
  for (const action of ["edit", "delete"]) assert.equal((await m.request({ action, userId: targetId, actorId })).status, 403);
  assert.equal(m.calls.length, 0);
});

test("SQL rejects unsafe changes without reporting a successful edit or deletion", async () => {
  const m = model("admin", new Error("Last administrator or storage constraint"));
  assert.equal((await m.request({ action: "edit", userId: targetId, firstName: "Ana", lastName: "García", role: "admin", active: false })).status, 409);
  assert.equal((await m.request({ action: "delete", userId: targetId })).status, 409);
});


test("An inactive administrator or exhausted budget cannot execute privileged changes", async () => {
  const inactive = model("admin", null, true, false);
  assert.equal((await inactive.request({ action: "delete", userId: targetId })).status, 403);
  assert.equal(inactive.calls.length, 0);
  const limited = model("admin", null, false);
  const response = await limited.request({ action: "delete", userId: targetId });
  assert.equal(response.status, 429);
  assert.equal(response.headers.get("retry-after"), "60");
  assert.equal(limited.calls.length, 0);
});
