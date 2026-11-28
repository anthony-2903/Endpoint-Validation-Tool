using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using EndpointReadinessScanner;

static class HardeningTests {
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }

  sealed class StreamingContent : HttpContent {
    internal int Written;
    protected override bool TryComputeLength(out long length) { length = 0; return false; }
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context) {
      byte[] chunk = new byte[65536];
      for (int i = 0; i < 64; i++) {
        await stream.WriteAsync(chunk, 0, chunk.Length).ConfigureAwait(false);
        Written += chunk.Length;
      }
    }
  }

  sealed class ReplyHandler : HttpMessageHandler {
    internal bool OversizedUser, StreamingSettings;
    internal StreamingContent Content;
    internal readonly List<string> Origins = new List<string>();
    internal bool ApiKeyPresent = true, BearerPresent = true;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      Origins.Add(request.RequestUri.GetLeftPart(UriPartial.Authority));
      ApiKeyPresent &= request.Headers.Contains("apikey");
      string path = request.RequestUri.AbsolutePath;
      if (path == "/auth/v1/user" || path == "/rest/v1/appta_user_roles")
        BearerPresent &= request.Headers.Authorization != null && request.Headers.Authorization.Scheme == "Bearer";
      HttpContent body;
      if (path == "/auth/v1/user") body = new StringContent(OversizedUser ? new string('x', SupabaseAuthTransport.MaxResponseBytes + 1) : "{\"id\":\"11111111-1111-4111-8111-111111111111\",\"email\":\"operator@example.test\"}");
      else if (path == "/auth/v1/token") body = new StringContent("{\"access_token\":\"test-access\",\"refresh_token\":\"test-refresh\",\"expires_in\":3600}");
      else if (path == "/rest/v1/appta_user_roles") body = new StringContent("[{\"role\":\"technician\",\"active\":true}]");
      else if (StreamingSettings) body = Content = new StreamingContent();
      else body = new StringContent("{}");
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body });
    }
  }

  internal static int Run() {
    total = 0;
    TestTransport();
    TestDiagnostics();
    return total;
  }

  static void TestTransport() {
    SecurityProtocolType previous = ServicePointManager.SecurityProtocol;
    try {
      ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
      var handler = new ReplyHandler();
      using (var session = new OperatorSession(new SupabaseAuthTransport(handler))) {
        Assert(ServicePointManager.SecurityProtocol == SecurityProtocolType.SystemDefault, "Desktop authentication defers TLS versions to Windows instead of pinning TLS 1.2");
        bool switchValue;
        Assert(AppContext.TryGetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", out switchValue) && !switchValue,
          "Authentication explicitly enables strong cryptography compatibility policy");
        session.SignIn("operator@example.test", "test-only").GetAwaiter().GetResult();
        Assert(session.Identity != null && session.Identity.Role == "technician", "Real HttpClient transport retains the password, user and role verification flow");
        Assert(handler.Origins.Count == 3 && handler.Origins.All(origin => origin == "https://fgfmmoagkvipodhenksb.supabase.co") && handler.ApiKeyPresent && handler.BearerPresent,
          "All authentication requests keep the fixed HTTPS origin and required authorization headers");
        handler.OversizedUser = true;
        string message = "";
        try { session.Verify().GetAwaiter().GetResult(); } catch (InvalidOperationException e) { message = e.Message; }
        Assert(session.Identity == null && message.Contains("No se pudo verificar"), "An oversized authenticated response clears the existing session and fails closed");
      }
      handler = new ReplyHandler { StreamingSettings = true };
      using (var transport = new SupabaseAuthTransport(handler)) {
        bool rejected = false;
        try { transport.Send("/auth/v1/settings", null, null).GetAwaiter().GetResult(); } catch (HttpRequestException) { rejected = true; }
        Assert(rejected && handler.Content.Written <= SupabaseAuthTransport.MaxResponseBytes,
          "Response limit also stops streaming content with no declared Content-Length");
      }
    } finally { ServicePointManager.SecurityProtocol = previous; }
  }

  static void TestDiagnostics() {
    string root = Path.Combine(Path.GetTempPath(), "ApptaHardeningTests_" + Guid.NewGuid().ToString("N"));
    try {
      Assert(DiagnosticLog.TryWrite(root, "StartupErrors.log", "STARTUP ERROR: " + DiagnosticLog.Describe(new IOException("private path and secret password"))),
        "Startup diagnostics create their protected directory before the first write");
      string folder = Path.Combine(root, "Logs"), scanner = Path.Combine(folder, "Scanner.log");
      Assert(Directory.GetAccessControl(folder).AreAccessRulesProtected, "Diagnostic directory keeps a protected Windows access control list");
      string startup = File.ReadAllText(Path.Combine(folder, "StartupErrors.log"));
      Assert(startup.Contains("IOException (0x") && !startup.Contains("private path") && !startup.Contains("secret password"),
        "Exception diagnostics record type and error code without arbitrary messages or personal paths");
      Assert(DiagnosticLog.TryWrite(root, "Scanner.log", "EVENT\r\nforged entry\u001b"), "Normal scanner diagnostic is written");
      Assert(File.ReadAllLines(scanner).Length == 1 && !File.ReadAllText(scanner).Contains('\u001b'), "Line breaks and control characters cannot inject extra diagnostic records");
      Assert(DiagnosticLog.TryWrite(root, "Scanner.log", new string('x', DiagnosticLog.MaxFileBytes)) && new FileInfo(scanner).Length < 8192 && File.ReadAllText(scanner).Contains("[truncated]"),
        "An individual diagnostic message has a bounded size");
      string evidence = EvidenceStore.NewRun(root, "TEST-SERIAL", DateTime.Now);
      string pdf = Path.Combine(evidence, "Reporte.pdf");
      File.WriteAllText(pdf, "unchanged evidence");
      string evidenceHash = SecurityPolicy.Hash(File.ReadAllBytes(pdf));
      for (int i = 0; i < 5; i++) {
        byte[] seed = new byte[DiagnosticLog.MaxFileBytes]; seed[0] = (byte)('A' + i);
        File.WriteAllBytes(scanner, seed);
        Assert(DiagnosticLog.TryWrite(root, "Scanner.log", "ROTATION " + i), "Full scanner diagnostic rotates successfully, cycle " + i);
        if (i == 0) Assert(SecurityPolicy.Hash(File.ReadAllBytes(scanner + ".1")) == SecurityPolicy.Hash(seed), "Rotation preserves the exact previous diagnostic bytes in the newest archive");
      }
      Assert(File.ReadAllBytes(scanner + ".1")[0] == 'E' && File.ReadAllBytes(scanner + ".2")[0] == 'D' && File.ReadAllBytes(scanner + ".3")[0] == 'C' && !File.Exists(scanner + ".4"),
        "Rotation keeps only the three newest archives in chronological order");
      Assert(Directory.GetFiles(folder).All(path => new FileInfo(path).Length <= DiagnosticLog.MaxFileBytes), "Current diagnostics and generated archives stay within the one MiB per file limit");
      Assert(SecurityPolicy.Hash(File.ReadAllBytes(pdf)) == evidenceHash, "Diagnostic rotation leaves scan evidence untouched");
      string before = File.ReadAllText(scanner);
      using (var locked = new FileStream(scanner, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        Assert(!DiagnosticLog.TryWrite(root, "Scanner.log", "locked"), "A locked diagnostic is optional and cannot throw into the scan workflow");
      Assert(File.ReadAllText(scanner) == before, "An unsuccessful diagnostic append preserves existing records");
      Assert(!DiagnosticLog.TryWrite(root, "../Evidence/Reporte.pdf", "overwrite") && SecurityPolicy.Hash(File.ReadAllBytes(pdf)) == evidenceHash,
        "Only the two approved diagnostic filenames can be written or rotated");
      string blockedRoot = Path.Combine(root, "blocked");
      Directory.CreateDirectory(Path.Combine(blockedRoot, "Logs", "Scanner.log.1"));
      Assert(!DiagnosticLog.TryWrite(blockedRoot, "Scanner.log", "blocked") && !File.Exists(Path.Combine(blockedRoot, "Logs", "Scanner.log")),
        "Every archive destination is checked before any diagnostic file is changed");
    } finally {
      string temporaryRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
      if (!Path.GetFullPath(root).StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase)) throw new Exception("Invalid temporary cleanup path");
      if (Directory.Exists(root)) Directory.Delete(root, true);
    }
  }

  internal static void LivePublicSettings() {
    using (var transport = new SupabaseAuthTransport()) {
      string response = transport.Send("/auth/v1/settings", null, null).GetAwaiter().GetResult();
      var settings = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(response);
      if (settings == null || !settings.ContainsKey("disable_signup")) throw new Exception("Unexpected public authentication settings.");
      Console.WriteLine("PASS: Windows TLS reached Supabase public settings; public sign-ups disabled=" + settings["disable_signup"] + "; no credentials, login or scan used.");
    }
  }
}
