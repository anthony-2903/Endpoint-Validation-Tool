/** Bounded streaming input: never buffer an unbounded body, even without Content-Length. */
export class RequestInputError extends Error {
  readonly status: number;
  constructor(message: string, status: number) { super(message); this.status = status; }
}

export async function readBoundedJson(request: Request, maxBytes = 16000, timeoutMs = 5000): Promise<Record<string, unknown>> {
  if (request.headers.get("content-type")?.split(";")[0].trim().toLowerCase() !== "application/json")
    throw new RequestInputError("Se requiere contenido JSON.", 415);
  const declared = request.headers.get("content-length");
  if (declared && (!/^\d+$/.test(declared) || Number(declared) > maxBytes))
    throw new RequestInputError("Solicitud demasiado grande.", 413);
  if (!request.body) throw new RequestInputError("Solicitud inválida.", 400);
  const reader = request.body.getReader();
  const chunks: Uint8Array[] = [];
  let size = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  const deadline = new Promise<never>((_, reject) => {
    timer = setTimeout(() => { reject(new RequestInputError("Tiempo de lectura agotado.", 408)); void reader.cancel().catch(() => undefined); }, timeoutMs);
  });
  try {
    while (true) {
      const { value, done } = await Promise.race([reader.read(), deadline]);
      if (done) break;
      size += value.byteLength;
      if (size > maxBytes) throw new RequestInputError("Solicitud demasiado grande.", 413);
      chunks.push(value);
    }
    const bytes = new Uint8Array(size);
    let offset = 0;
    for (const chunk of chunks) { bytes.set(chunk, offset); offset += chunk.byteLength; }
    let body;
    try { body = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes)); }
    catch { throw new RequestInputError("Solicitud inválida.", 400); }
    if (!body || typeof body !== "object" || Array.isArray(body)) throw new RequestInputError("Solicitud inválida.", 400);
    return body;
  } finally {
    clearTimeout(timer);
    void reader.cancel().catch(() => undefined);
    reader.releaseLock();
  }
}
