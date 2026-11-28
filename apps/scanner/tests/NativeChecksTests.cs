using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Web.Script.Serialization;
using EndpointReadinessScanner;

static class NativeChecksTests {
  static int total;
  static void Assert(bool condition, string name) {
    total++;
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
  }
  static WifiConnection Wifi(bool connected, string ssid, string error = null) {
    return new WifiConnection { Name = "Test adapter", Connected = connected,
      Ssid = ssid == null ? null : Encoding.UTF8.GetBytes(ssid), Error = error };
  }
  static string WifiStatus(params WifiConnection[] connections) {
    return NativeSecurityChecks.EvaluateWifi("corp", connections).Status;
  }
  [STAThread]
  static int Main(string[] args) {
    try {
      SupabaseAuthTransport.ConfigureTls();
      System.Windows.Forms.Application.EnableVisualStyles();
      System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
      Assert(NativeSecurityChecks.EvaluateAntivirus(0, 0).Status == "OK", "Healthy antivirus passes");
      Assert(NativeSecurityChecks.EvaluateAntivirus(0, 2).Status == "FALLA", "Disabled/unhealthy antivirus fails");
      Assert(NativeSecurityChecks.EvaluateAntivirus(0, 3).Status == "FALLA", "Suspended antivirus fails");
      Assert(NativeSecurityChecks.EvaluateAntivirus(0, 1).Status == "NO EVALUADO", "Unmonitored antivirus cannot pass");
      Assert(NativeSecurityChecks.EvaluateAntivirus(1, 0).Status == "NO EVALUADO", "Security Center unavailable cannot pass");
      Assert(NativeSecurityChecks.EvaluateAntivirus(unchecked((int)0x80004005), 0).Status == "NO EVALUADO", "API error cannot pass");
      Assert(NativeSecurityChecks.EvaluateAntivirus(0, 99).Status == "NO EVALUADO", "Unknown antivirus state cannot pass");
      var profiles = new Dictionary<int, bool> { { 1, true }, { 2, true }, { 4, false } };
      Assert(NativeSecurityChecks.EvaluateFirewall(4, profiles).Status == "FALLA", "Inactive enabled profiles cannot hide disabled public profile");
      Assert(NativeSecurityChecks.EvaluateFirewall(5, profiles).Status == "FALLA", "Every profile in use must be enabled");
      Assert(NativeSecurityChecks.EvaluateFirewall(3, profiles).Status == "OK", "Disabled unused profile does not fail");
      Assert(NativeSecurityChecks.EvaluateFirewall(0, profiles).Status == "NO EVALUADO", "No current profile cannot pass");
      Assert(NativeSecurityChecks.EvaluateFirewall(8, profiles).Status == "NO EVALUADO", "Unknown profile cannot pass");
      Assert(NativeSecurityChecks.EvaluateFirewall(4, new Dictionary<int, bool>()).Status == "NO EVALUADO", "Missing profile state cannot pass");
      Assert(WifiStatus(Wifi(true, "corp")) == "OK", "Connected corporate SSID passes");
      Assert(WifiStatus(Wifi(false, "corp")) == "FALLA", "Disconnected corporate SSID fails");
      Assert(WifiStatus(Wifi(true, "Corp")) == "FALLA", "SSID case must match exactly");
      Assert(WifiStatus(Wifi(true, "corp ")) == "FALLA", "SSID whitespace must match exactly");
      Assert(WifiStatus(Wifi(true, "guest"), Wifi(false, "corp")) == "FALLA", "State and SSID must belong to same adapter");
      Assert(WifiStatus(Wifi(true, "guest"), Wifi(true, "corp")) == "OK", "Connected corporate adapter among multiple adapters passes");
      Assert(WifiStatus() == "FALLA", "No WiFi adapter fails required WiFi");
      Assert(WifiStatus(Wifi(true, null, "Access denied")) == "NO EVALUADO", "WLAN access error cannot pass");
      Assert(WifiStatus(Wifi(true, "corp"), Wifi(true, null, "Access denied")) == "OK", "Verified corporate connection sufficient despite another adapter error");
      Assert(NativeSecurityChecks.EvaluateWifi("café", new[] { Wifi(true, "café") }).Status == "OK", "UTF8 SSID supported");
      Assert(Marshal.SizeOf(typeof(NativeSecurityChecks.WlanInterface)) == 532, "WLAN interface native layout");
      Assert(Marshal.SizeOf(typeof(NativeSecurityChecks.WlanConnectionAttributes)) == 604, "WLAN connection native layout");
      Assert(Marshal.OffsetOf(typeof(NativeSecurityChecks.WlanConnectionAttributes), "Association").ToInt32() == 520, "WLAN SSID native offset");
      var form = (ScannerForm)FormatterServices.GetUninitializedObject(typeof(ScannerForm));
      var baseline = new Baseline { CorporateWifi = new CorporateWifiRule { Required = false, Ssid = "" } };
      typeof(ScannerForm).GetField("baseline", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, baseline);
      var method = typeof(ScannerForm).GetMethod("CheckCorporateWifi", BindingFlags.NonPublic | BindingFlags.Instance);
      Assert(((ScanResult)method.Invoke(form, null)).Status == "OK", "Optional WiFi without SSID passes without querying Windows");
      baseline.CorporateWifi.Required = true;
      Assert(((ScanResult)method.Invoke(form, null)).Status == "ADVERTENCIA", "Required WiFi without SSID rejects configuration");
      baseline.CorporateWifi.Ssid = new string('x', 33);
      Assert(((ScanResult)method.Invoke(form, null)).Status == "ADVERTENCIA", "SSID exceeding 32 bytes rejected");
      var config = new JavaScriptSerializer().Deserialize<Baseline>(File.ReadAllText("Baseline.json"));
      Assert(config.RequiredSoftware.Count == 11 && !config.RequiredSoftware.Any(r => new[] { "Zoom", "SketchUp Viewer", "Adobe AIR", "Webex" }.Contains(r.Name)), "Release has eleven base applications and excludes the removed requirements");
      Assert(config.RequiredSoftware.All(r => r.Required), "All remaining base applications are required");
      Assert(!config.RequireCorporateStandard && !config.WindowsUpdate.RequireFreshCatalog, "Release defaults to optional corporate standard and local update validation");
      total += ScanVoiceTests.Run();
      total += SecurityTests.Run();
      total += WorkflowTests.Run();
      total += OperatorAuthTests.Run();
      total += AgentInspectionTests.Run();
      total += MetadataDiagnosticsTests.Run();
      total += WifiPolicyTests.Run();
      total += LocalAdminTests.Run();
      total += HardeningTests.Run();
      total += ScannerCorrectionTests.Run();
      Console.WriteLine("Passed " + total + " regression tests.");
      if (args.Contains("--admins-smoke")) {
        var administrators = LocalAdminInspection.Read(config.ScanTimeoutSeconds);
        var administratorResult = LocalAdminInspection.Evaluate(config.LocalAdministrators, administrators, config.RequireCorporateStandard);
        Console.WriteLine("Native administrators: complete=" + administrators.Complete + "; local accounts=" + administrators.LocalUsers.Count + "; group members=" + administrators.Members.Count + "; policy=" + administratorResult.Status);
        if (administrators.Error != null) Console.WriteLine("Administrator query error: " + administrators.Error);
      }
      if (args.Contains("--audio-smoke")) ScanVoiceTests.AudioSmoke();
      if (args.Contains("--auth-live")) OperatorAuthTests.Live();
      if (args.Contains("--auth-settings-smoke")) HardeningTests.LivePublicSettings();
      if (args.Contains("--updates-smoke")) {
        typeof(ScannerForm).GetField("baseline", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, config);
        var updateResult = (ScanResult)typeof(ScannerForm).GetMethod("CheckWindowsUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
        Console.WriteLine("Native Windows Update status: " + updateResult.Status);
        Console.WriteLine(updateResult.Detected);
        if (updateResult.Status == "NO EVALUADO") Console.WriteLine(updateResult.Problem);
      }
      int previewIndex = Array.IndexOf(args, "--voice-preview");
      if (previewIndex >= 0) ScanVoiceTests.RenderPreview(args[previewIndex + 1]);
      int pdfIndex = Array.IndexOf(args, "--pdf-preview");
      if (pdfIndex >= 0) WorkflowTests.RenderPreview(args[pdfIndex + 1]);
      int uiIndex = Array.IndexOf(args, "--ui-preview");
      if (uiIndex >= 0) WorkflowTests.RenderInterfacePreview(args[uiIndex + 1]);
      if (args.Contains("--native-smoke")) {
        var inventory = AgentInspection.ReadSoftware(config.SecurityAgents);
        var agentServices = AgentInspection.ReadServices(config.SecurityAgents);
        Console.WriteLine("Native security inventory: " + inventory.Apps.Count + " entries; " + inventory.Errors.Count + " unavailable reads; " + agentServices.Services.Count + " approved service matches.");
        Console.WriteLine("Native antivirus API status: " + NativeSecurityChecks.ReadAntivirus().Status);
        var firewall = (ProtectionCheck)typeof(ScannerForm).GetMethod("GetActiveFirewallInfo", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        Console.WriteLine("Native firewall API status: " + firewall.Status);
        try {
          var wifi = config.CorporateWifi;
          var connections = NativeSecurityChecks.ReadWifi(!string.IsNullOrWhiteSpace(wifi.ProfileName), wifi.RequireSecurity, wifi.RequireOneX, wifi.AllowUnencryptedSsids);
          Console.WriteLine("Native WLAN API adapters: " + connections.Count + "; connected: " + connections.Count(connection => connection.Connected) +
            "; readable connected SSIDs: " + connections.Count(connection => connection.Connected && connection.Error == null && connection.Ssid != null) +
            "; denied queries: " + connections.Count(connection => connection.ErrorCode == 5) +
            "; connected sources: " + string.Join(", ", connections.Where(connection => connection.Connected).Select(connection => connection.Source)));
        }
        catch (Exception e) { Console.WriteLine("Native WLAN API unavailable: " + e.Message); }
      }
      return 0;
    } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
  }
}
