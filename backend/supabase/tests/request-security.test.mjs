import test from "node:test";
import assert from "node:assert/strict";
import { readBoundedJson } from "../functions/_shared/request-security.ts";

const request = body => new Request("https://fixture.test", { method: "POST", headers: { "Content-Type": "application/json" }, body });
test("Request budget counts UTF-8 bytes instead of characters", async () => {
  await assert.rejects(readBoundedJson(request(JSON.stringify({ name: "é".repeat(9000) }))), { status: 413 });
  assert.deepEqual(await readBoundedJson(request('{"action":"list"}')), { action: "list" });
});
test("Chunked input, invalid JSON and non-objects are rejected", async () => {
  const body = new ReadableStream({ start(controller) { controller.enqueue(new Uint8Array(8001)); controller.enqueue(new Uint8Array(8001)); controller.close(); } });
  await assert.rejects(readBoundedJson(new Request("https://fixture.test", { method: "POST", headers: { "Content-Type": "application/json" }, body, duplex: "half" })), { status: 413 });
  for (const text of ["[]", "null", "3", "{"]) await assert.rejects(readBoundedJson(request(text)), { status: 400 });
  await assert.rejects(readBoundedJson(new Request("https://fixture.test", { method: "POST", body: "{}" })), { status: 415 });
});
test("A stalled input stream has a deadline", async () => {
  let cancelled = false;
  const body = new ReadableStream({ cancel() { cancelled = true; } });
  await assert.rejects(readBoundedJson(new Request("https://fixture.test", { method: "POST", headers: { "Content-Type": "application/json" }, body, duplex: "half" }), 16000, 20), { status: 408 });
  assert.equal(cancelled, true);
});
