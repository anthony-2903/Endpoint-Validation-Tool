import test from "node:test";
import assert from "node:assert/strict";
import { authConfig, allowedAuthOrigins, authRedirectUri, safeAuthReturnPath, authErrorMessage } from "../lib/auth-config.ts";

test("Auth0 callbacks use only the configured production and development origins", () => {
  for (const origin of allowedAuthOrigins) assert.equal(authRedirectUri(origin), `${origin}/`);
  for (const origin of ["https://example.net", `${authConfig.productionOrigin}.example.net`, "null", "file://", "http://localhost:5173"])
    assert.throws(() => authRedirectUri(origin));
});

test("Auth0 return paths reject external redirects and strip query parameters", () => {
  const origin = authConfig.productionOrigin;
  assert.equal(safeAuthReturnPath("/#descarga", origin), "/#descarga");
  assert.equal(safeAuthReturnPath("/?code=sensitive&state=callback#controles", origin), "/#controles");
  for (const target of ["https://example.net", "//example.net", "/\\example.net", "javascript:alert(1)", null, { returnTo: "/" }])
    assert.equal(safeAuthReturnPath(target, origin), "/");
});

test("Auth0 errors give useful messages without exposing provider error contents", () => {
  assert.match(authErrorMessage({ error: "access_denied", error_description: "private-user-data" }), /cancelado/);
  assert(!authErrorMessage({ error: "unknown", error_description: "private-user-data" }).includes("private-user-data"));
  assert.match(authErrorMessage(null), /URLs permitidas/);
});
