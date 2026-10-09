import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
import ts from "typescript";

const release = JSON.parse(readFileSync(new URL("../app/release.json", import.meta.url), "utf8"));
const config = { url: "https://fgfmmoagkvipodhenksb.supabase.co", publishableKey: "public-test-key" };

function worker(role, valid = true) {
  let assets = 0;
  let source = readFileSync(new URL("../worker/index.ts", import.meta.url), "utf8")
    .replace(/import release from [^;]+;/, `const release = ${JSON.stringify(release)};`)
    .replace(/import \{ supabaseConfig \} from [^;]+;/, `const supabaseConfig = ${JSON.stringify(config)};`);
  const output = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.CommonJS } }).outputText;
  const exports = {};
  const fetch = async url => String(url).endsWith("/auth/v1/user")
    ? Response.json(valid ? { id: "00000000-0000-4000-8000-000000000001" } : {}, { status: valid ? 200 : 401 })
    : Response.json(role ? [role] : []);
  vm.runInNewContext(output, { exports, fetch, Request, Response, Headers, URL, AbortSignal });
  const env = { ASSETS: { fetch: async () => { assets++; return new Response("package-content"); } } };
  return { handler: exports.default, env, assetCalls: () => assets };
}

test("Worker runs before every asset to protect direct and encoded download paths", async () => {
  for (const name of ["../../wrangler.jsonc", "../wrangler.jsonc"]) {
    const cfg = JSON.parse(readFileSync(new URL(name, import.meta.url), "utf8"));
    assert.equal(cfg.assets.run_worker_first, true);
    assert.equal(cfg.assets.binding, "ASSETS");
  }
  for (const path of [`/downloads/${release.name}`, `/downloads/${release.name}.sha256`, `/downloads/%41pptaScanner.exe`, "/%2564ownloads/file.exe", "/api/download"]) {
    const w = worker({ role: "admin", active: true });
    const response = await w.handler.fetch(new Request("https://appta.test" + path), w.env);
    assert.equal(response.status, 401);
    assert.equal(w.assetCalls(), 0, "No private bytes may be fetched before authorization");
  }
});

test("Active technicians and admins can download; inactive, unknown and invalid sessions cannot", async () => {
  for (const role of ["admin", "technician"]) {
    const w = worker({ role, active: true });
    const result = await w.handler.fetch(new Request("https://appta.test/api/download", { headers: { Authorization: "Bearer test-token" } }), w.env);
    assert.equal(result.status, 200);
    assert.equal(result.headers.get("cache-control"), "private, no-store");
    assert.match(result.headers.get("content-disposition"), /attachment/);
  }
  for (const [role, valid, status] of [[{ role: "admin", active: false }, true, 403], [{ role: "other", active: true }, true, 403], [null, true, 403], [{ role: "admin", active: true }, false, 401]]) {
    const w = worker(role, valid);
    const result = await w.handler.fetch(new Request("https://appta.test/api/download", { headers: { Authorization: "Bearer test-token" } }), w.env);
    assert.equal(result.status, status); assert.equal(w.assetCalls(), 0);
  }
});

test("The informational page remains available without login", async () => {
  const w = worker(null, false);
  assert.equal((await w.handler.fetch(new Request("https://appta.test/"), w.env)).status, 200);
  assert.equal(w.assetCalls(), 1);
});
