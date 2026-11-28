/** Anonymous browser telemetry is bounded and minimized before reaching logs. */
type ReportLimiter = { limit: (options: { key: string }) => Promise<{ success: boolean }> };
export async function handleSecurityReport(request: Request, limiter: ReportLimiter | undefined): Promise<Response> {
      if (request.method !== "POST") return new Response(null, { status: 405 });
      if (!limiter) return new Response(null, { status: 503 });
      // Reports are untrusted. Record only bounded directive names, never URLs or samples.
      if (!(await limiter.limit({ key: request.headers.get("CF-Connecting-IP") ?? "local" })).success)
        return new Response(null, { status: 429, headers: { "Retry-After": "60" } });
      const reader = request.body?.getReader();
      if (!reader) return new Response(null, { status: 400 });
      let size = 0;
      const chunks: Uint8Array[] = [];
      let timer: ReturnType<typeof setTimeout> | undefined;
      const deadline = new Promise<never>((_, reject) => { timer = setTimeout(() => { void reader.cancel().catch(() => undefined); reject(new Error("timeout")); }, 3000); });
      try {
        while (true) {
          const { value, done } = await Promise.race([reader.read(), deadline]);
          if (done) break;
          size += value.byteLength;
          if (size > 8192) return new Response(null, { status: 413 });
          chunks.push(value);
        }
        const bytes = new Uint8Array(size); let offset = 0;
        for (const chunk of chunks) { bytes.set(chunk, offset); offset += chunk.length; }
        const report = JSON.parse(new TextDecoder().decode(bytes));
        const items = Array.isArray(report) ? report.slice(0, 10).map(item => item?.body) : [report?.["csp-report"]];
        for (const item of items) {
          const directive = item?.effectiveDirective ?? item?.["effective-directive"];
          if (typeof directive === "string" && /^[a-z-]{1,64}$/.test(directive))
            console.info(JSON.stringify({ event: "appta_csp_violation", directive }));
        }
        return new Response(null, { status: 204 });
      } catch { return new Response(null, { status: 400 }); }
      finally { clearTimeout(timer); void reader.cancel().catch(() => undefined); reader.releaseLock(); }
}
