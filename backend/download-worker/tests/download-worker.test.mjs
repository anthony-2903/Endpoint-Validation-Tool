import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
import ts from "typescript";

const release = JSON.parse(readFileSync(new URL("../../../apps/scanner/releases/release.json", import.meta.url), "utf8"));
const config = { url: "https://fgfmmoagkvipodhenksb.supabase.co", publishableKey: "public-test-key" };

function worker(role, valid = true) {
  let assets = 0;
  const logs = [];
  let source = readFileSync(new URL("../src/index.ts", import.meta.url), "utf8")
    .replace(/import \{ handleSecurityReport \} from [^;]+;/, readFileSync(new URL("../src/security-reports.ts", import.meta.url), "utf8").replaceAll("export ", ""))
    .replace(/import securityHeaders from [^;]+;/, 'const securityHeaders = {"X-Content-Type-Options":"nosniff","Content-Security-Policy":"frame-ancestors \'none\'"};')
    .replace(/import release from [^;]+;/, `const release = ${JSON.stringify(release)};`)
    .replace(/import \{ supabaseConfig \} from [^;]+;/, `const supabaseConfig = ${JSON.stringify(config)};`);
  const output = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.CommonJS } }).outputText;
  const exports = {};
  const fetch = async url => String(url).endsWith("/auth/v1/user")
    ? Response.json(valid ? { id: "00000000-0000-4000-8000-000000000001" } : {}, { status: valid ? 200 : 401 })
    : Response.json(role ? [role] : []);
  vm.runInNewContext(output, { exports, fetch, Request, Response, Headers, URL, AbortSignal, TextDecoder, Uint8Array, setTimeout, clearTimeout, console: { info: value => logs.push(JSON.parse(value)) } });
  const env = { DOWNLOAD_LIMITER: { limit: async () => ({ success: true }) }, REPORT_LIMITER: { limit: async () => ({ success: true }) }, ASSETS: { fetch: async () => { assets++; return new Response("package-content"); } } };
  return { handler: exports.default, env, logs, assetCalls: () => assets };
}

test("Worker runs before every asset to protect direct and encoded download paths", async () => {
  for (const name of ["../../../wrangler.jsonc", "../wrangler.jsonc"]) {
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


test("Rate limiting blocks download bytes and returns a retry deadline", async () => {
  const w = worker({ role: "technician", active: true });
  w.env.DOWNLOAD_LIMITER.limit = async () => ({ success: false });
  const response = await w.handler.fetch(new Request("https://appta.test/api/download", { headers: { Authorization: "Bearer token" } }), w.env);
  assert.equal(response.status, 429);
  assert.equal(response.headers.get("retry-after"), "60");
  assert.equal(response.headers.get("x-content-type-options"), "nosniff");
  assert.equal(w.assetCalls(), 0);
});

test("Missing limiter fails closed; pages and errors receive security headers", async () => {
  const w = worker({ role: "admin", active: true });
  delete w.env.DOWNLOAD_LIMITER;
  assert.equal((await w.handler.fetch(new Request("https://appta.test/api/download", { headers: { Authorization: "Bearer token" } }), w.env)).status, 503);
  for (const path of ["/", "/api/missing", "/api/download", "/%XX"]) {
    const response = await w.handler.fetch(new Request("https://appta.test" + path), w.env);
    assert.equal(response.headers.get("x-content-type-options"), "nosniff");
    assert.match(response.headers.get("content-security-policy"), /frame-ancestors/);
  }
});


test("Browser reports record directive names without personal data, URLs or script samples", async () => {
  const w = worker(null, false);
  const response = await w.handler.fetch(new Request("https://appta.test/api/security-report", {
    method: "POST", body: JSON.stringify({ "csp-report": { "effective-directive": "script-src-elem", "document-uri": "https://private.test/?token=secret", "script-sample": "private-user-data" } }),
  }), w.env);
  assert.equal(response.status, 204);
  assert.equal(w.logs.length, 1);
  assert.equal(w.logs[0].directive, "script-src-elem");
  assert(!JSON.stringify(w.logs).includes("private"));
  assert(!JSON.stringify(w.logs).includes("secret"));
  assert.equal((await w.handler.fetch(new Request("https://appta.test/api/security-report", { method: "POST", body: "x".repeat(8193) }), w.env)).status, 413);
});
