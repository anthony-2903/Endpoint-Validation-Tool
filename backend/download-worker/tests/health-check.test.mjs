import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
import ts from "typescript";

function load(fetcher) {
  const logs = [];
  const source = readFileSync(new URL("../src/index.ts", import.meta.url), "utf8")
    .replace(/import \{ handleSecurityReport \} from [^;]+;/, readFileSync(new URL("../src/security-reports.ts", import.meta.url), "utf8").replaceAll("export ", ""))
    .replace(/import securityHeaders from [^;]+;/, 'const securityHeaders = {"X-Content-Type-Options":"nosniff","Content-Security-Policy":"frame-ancestors \'none\'"};')
    .replace(/import release from [^;]+;/, "const release = {};")
    .replace(/import \{ supabaseConfig \} from [^;]+;/, 'const supabaseConfig = {url:"https://database.test",publishableKey:"public-key"};');
  const output = ts.transpileModule(source, { compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.CommonJS } }).outputText;
  const exports = {};
  vm.runInNewContext(output, { exports, fetch: fetcher, Request, Response, Headers, URL, AbortSignal, console: { info: value => logs.push(JSON.parse(value)), error: value => logs.push(JSON.parse(value)) } });
  return { handler: exports.default, logs };
}

test("Scheduled check reads only the public technical singleton and records success", async () => {
  let calls = 0;
  const worker = load(async (url, options) => {
    calls++;
    assert.equal(url, "https://database.test/rest/v1/appta_service_health?id=eq.1&select=marker&limit=1");
    assert.equal(options.headers.apikey, "public-key");
    assert.equal(options.headers.Authorization, undefined);
    assert.equal(options.body, undefined);
    assert.equal(options.cache, "no-store");
    return Response.json([{ marker: "appta-db-ready" }]);
  });
  await worker.handler.scheduled();
  assert.equal(calls, 1);
  assert.equal(worker.logs[0].status, "ok");
});

test("Failed, empty or unavailable database checks fail the schedule instead of reporting success", async () => {
  for (const fetcher of [async () => new Response("upstream", { status: 503 }), async () => Response.json([]), async () => { throw new Error("network timeout"); }]) {
    const worker = load(fetcher);
    await assert.rejects(worker.handler.scheduled(), /falló la comprobación/);
    assert.equal(worker.logs[0].status, "failed");
    assert(!JSON.stringify(worker.logs).includes("public-key"));
  }
});

test("Both deployment configurations run three daily database checks in UTC", () => {
  for (const file of ["../../../wrangler.jsonc", "../wrangler.jsonc"]) {
    const config = JSON.parse(readFileSync(new URL(file, import.meta.url), "utf8"));
    assert.deepEqual(config.triggers.crons, ["0 4,12,20 * * *"]);
    assert.equal(config.observability.enabled, true);
  }
});
