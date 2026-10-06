using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using EndpointReadinessScanner;

static class OperatorAuthTests {
  const string Id = "11111111-1111-4111-8111-111111111111";
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  internal sealed class FakeTransport : IOperatorAuthTransport {
    internal bool Active = true, WrongIdentity, Fail, Expiring;
    internal string Role = "technician";
    internal int Refreshes;
    public Task<string> Send(string path, string token, string body) {
      if (Fail) throw new InvalidOperationException("SECRET RAW SERVER ERROR");
      if (path.Contains("grant_type=refresh_token")) Refreshes++;
      if (path.StartsWith("/auth/v1/token")) return Task.FromResult("{\"access_token\":\"private-access-token\",\"refresh_token\":\"private-refresh-token\",\"expires_in\":" + (Expiring && Refreshes == 0 ? "1" : "3600") + "}");
      if (path.StartsWith("/auth/v1/user")) return Task.FromResult("{\"id\":\"" + (WrongIdentity ? "22222222-2222-4222-8222-222222222222" : Id) + "\",\"email\":\"operador@example.test\",\"user_metadata\":{\"full_name\":\"Nombre suplantado\",\"role\":\"admin\"},\"app_metadata\":{\"operator_profile\":{\"first_name\":\"Operador\",\"last_name\":\"de prueba\"}}}");
      if (path.StartsWith("/rest/v1/")) return Task.FromResult("[{\"role\":\"" + Role + "\",\"active\":" + (Active ? "true" : "false") + "}]");
      return Task.FromResult("{}");
    }
    public void Dispose() { }
  }
  internal static OperatorIdentity SampleIdentity() { return new OperatorIdentity(Id, "operador@example.test", "Operador de prueba", "technician", "Operador", "de prueba"); }
  static bool Rejected(Action action) { try { action(); return false; } catch (InvalidOperationException) { return true; } }
  internal static int Run() {
    total = 0;
    var fake = new FakeTransport();
    using (var session = new OperatorSession(fake)) {
      session.SignIn("operador@example.test", "test-only").GetAwaiter().GetResult();
      Assert(session.Identity.UserId == Id && session.Identity.Role == "technician", "Operator uses authenticated UUID and server role, ignores editable admin metadata");
      Assert(session.Identity.Name == "Operador de prueba", "Report identity includes profile name and authenticated email");
      Assert(session.Identity.FirstName == "Operador" && session.Identity.LastName == "de prueba", "Admin-managed first and last names override user-editable profile data");
      fake.Active = false;
      Assert(Rejected(() => session.Verify().GetAwaiter().GetResult()) && session.Identity == null, "Deactivation is checked again and clears desktop identity");
    }
    using (var session = new OperatorSession(new FakeTransport { Active = false }))
      Assert(Rejected(() => session.SignIn("x", "x").GetAwaiter().GetResult()) && session.Identity == null, "Inactive account cannot open scanner");
    using (var session = new OperatorSession(new FakeTransport { Role = "unknown" }))
      Assert(Rejected(() => session.SignIn("x", "x").GetAwaiter().GetResult()), "Unknown role cannot open scanner");
    fake = new FakeTransport { Expiring = true };
    using (var session = new OperatorSession(fake)) {
      session.SignIn("x", "x").GetAwaiter().GetResult();
      Assert(fake.Refreshes == 1 && session.Identity != null, "Expiring session refreshes in memory before identity verification");
      fake.WrongIdentity = true;
      Assert(Rejected(() => session.Verify().GetAwaiter().GetResult()) && session.Identity == null, "Another user cannot replace the original operator");
    }
    using (var session = new OperatorSession(new FakeTransport { Fail = true })) {
      string message = "";
      try { session.SignIn("x", "x").GetAwaiter().GetResult(); } catch (Exception e) { message = e.ToString(); }
      Assert(!message.Contains("SECRET RAW SERVER ERROR") && session.Identity == null, "Transport failures do not leak server details or create a session");
    }
    using (var session = new OperatorSession(new FakeTransport())) {
      session.SignIn("x", "x").GetAwaiter().GetResult();
      using (var scanner = new ScannerForm(session)) {
        var refresh = typeof(ScannerForm).GetMethod("UpdateActionButtons", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        refresh.Invoke(scanner, null);
        var button = (Button)typeof(ScannerForm).GetField("scan", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(scanner);
        Assert(button.Enabled, "Authenticated operator can start scanner actions");
        session.SignOut().GetAwaiter().GetResult();
        refresh.Invoke(scanner, null);
        Assert(!button.Enabled, "Cleared operator session disables scanner actions immediately");
      }
      Assert(session.Identity == null && Rejected(() => session.Verify().GetAwaiter().GetResult()), "Logout prevents further scans with the old session");
    }
    string serialized = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(SampleIdentity());
    Assert(!serialized.Contains("token") && !serialized.Contains("password"), "Evidence identity does not serialize authentication secrets");
    return total;
  }
  internal static void Live() {
    string email = Environment.GetEnvironmentVariable("APPTA_QA_EMAIL"), password = Environment.GetEnvironmentVariable("APPTA_QA_PASSWORD");
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) throw new Exception("Set APPTA_QA_EMAIL and APPTA_QA_PASSWORD in the process environment.");
    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
    using (var session = new OperatorSession(new SupabaseAuthTransport())) {
      session.SignIn(email, password).GetAwaiter().GetResult();
      var identity = session.Verify().GetAwaiter().GetResult();
      if (identity == null || !string.Equals(identity.Email, email, StringComparison.OrdinalIgnoreCase)) throw new Exception("Unexpected authenticated account.");
      string expectedFirst = Environment.GetEnvironmentVariable("APPTA_QA_FIRST_NAME"), expectedLast = Environment.GetEnvironmentVariable("APPTA_QA_LAST_NAME");
      if (expectedFirst != null && (identity.FirstName != expectedFirst || identity.LastName != expectedLast || identity.Name != expectedFirst + " " + expectedLast))
        throw new Exception("The verified operator profile does not match the administrator-assigned names.");
      string reportPath = Environment.GetEnvironmentVariable("APPTA_QA_REPORT_PATH");
      if (!string.IsNullOrWhiteSpace(reportPath)) WorkflowTests.RenderOperatorReport(reportPath, identity);
      Console.WriteLine("PASS: Real desktop transport authenticated and reverified the active operator; no scan performed.");
      session.SignOut().GetAwaiter().GetResult();
    }
  }
  internal static void Preview(string folder) {
    using (var session = new OperatorSession(new FakeTransport()))
    using (var login = new OperatorLoginForm(session)) {
      login.ShowInTaskbar = false; login.StartPosition = FormStartPosition.Manual;
      login.Location = new Point(-20000, -20000); login.Opacity = 0;
      login.Show(); Application.DoEvents();
      using (var bitmap = new Bitmap(login.Width, login.Height)) {
        login.DrawToBitmap(bitmap, new Rectangle(Point.Empty, login.Size));
        bitmap.Save(Path.Combine(folder, "Login-escritorio.png"));
      }
      login.Close();
    }
  }
}
