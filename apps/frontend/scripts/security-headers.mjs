import { createHash } from "node:crypto";
import { readFileSync, writeFileSync, readdirSync } from "node:fs";
import { resolve, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const site = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const out = resolve(site, "out");
const hashes = new Set();
const hash = text => `sha256-${createHash("sha256").update(text).digest("base64")}`;
function visit(folder) {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const file = resolve(folder, entry.name);
    if (entry.isDirectory()) { visit(file); continue; }
    if (!entry.name.endsWith(".html")) continue;
    // Input is only the trusted build output; no runtime/user HTML is authorized here.
    let html = readFileSync(file, "utf8");
    html = html.replace(/<script\b([^>]*)>([\s\S]*?)<\/script>/gi, (tag, attributes, body) => {
      const source = attributes.match(/\bsrc="([^"]+)"/i);
      if (!source) { hashes.add(hash(body)); return tag; }
      if (!source[1].startsWith("/") || source[1].startsWith("//") || source[1].includes(".."))
        throw new Error("Unapproved script source in static build");
      const digest = hash(readFileSync(resolve(out, "." + source[1])));
      hashes.add(digest);
      return `<script${attributes} integrity="${digest}" crossorigin="anonymous">${body}</script>`;
    });
    writeFileSync(file, html);
  }
}
visit(out);
if (hashes.size === 0) throw new Error("No scripts found; refusing an unverified CSP build");
const publicConfig = readFileSync(resolve(site, "../../shared/config/supabase-public.ts"), "utf8");
const backend = publicConfig.match(/https:\/\/[a-z0-9]+\.supabase\.co/)?.[0];
if (!backend) throw new Error("Missing approved backend origin");
const csp = `default-src 'self'; script-src ${[...hashes].sort().map(h => `'${h}'`).join(" ")} 'strict-dynamic' 'report-sample'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self'; connect-src 'self' ${backend}; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'; report-uri /api/security-report; report-to security`;
const headers = {
  "Content-Security-Policy": csp,
  "Content-Security-Policy-Report-Only": "require-trusted-types-for 'script'; report-uri /api/security-report; report-to security",
  "Reporting-Endpoints": 'security="/api/security-report"',
  "X-Content-Type-Options": "nosniff",
  "X-Frame-Options": "DENY",
  "Referrer-Policy": "strict-origin-when-cross-origin",
  "Permissions-Policy": "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
  "Cross-Origin-Opener-Policy": "same-origin-allow-popups",
  "Cross-Origin-Resource-Policy": "same-origin",
};
writeFileSync(resolve(site, "../../shared/config/browser-security-headers.json"), JSON.stringify(headers, null, 2) + "\n");
writeFileSync(resolve(out, "_headers"), "/*\n" + Object.entries(headers).map(([key, value]) => `  ${key}: ${value}`).join("\n") + "\n");
console.log(`Security headers generated from ${hashes.size} trusted script hashes.`);
