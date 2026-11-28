// Isolated audit probes. No endpoint scan, network calls or registry writes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class ScannerSecurityProbe {
  static Assembly assembly;
  const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
  static readonly List<object> observations = new List<object>();
  static Type TypeOf(string name) { return assembly.GetType("EndpointReadinessScanner." + name, true); }
  static object New(string name) { return Activator.CreateInstance(TypeOf(name), true); }
  static object Get(object value, string name) {
    var type = value.GetType(); var property = type.GetProperty(name, All);
    return property != null ? property.GetValue(value, null) : type.GetField(name, All).GetValue(value);
  }
  static void Set(object value, string name, object data) {
    var type = value.GetType(); var property = type.GetProperty(name, All);
    if (property != null) property.SetValue(value, data, null); else type.GetField(name, All).SetValue(value, data);
  }
  static object Call(string type, string method, params object[] args) { return TypeOf(type).GetMethod(method, All).Invoke(null, args); }
  static string Status(object result) { return (string)Get(result, "Status"); }
  static void Record(string id, string label, object observed) { observations.Add(new { id, label, observed }); }
  static IList List(string type) { return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(TypeOf(type))); }
  static object Baseline() {
    return new JavaScriptSerializer().Deserialize(Encoding.UTF8.GetString((byte[])Call("SecurityPolicy", "EmbeddedBaseline")).TrimStart('\ufeff'), TypeOf("Baseline"));
  }

  [STAThread]
  static int Main(string[] args) {
    try {
      assembly = Assembly.LoadFile(Path.GetFullPath(args[0]));
      string fixture = Path.GetFullPath(args[1]);
      if (!Directory.Exists(fixture) || Directory.GetFileSystemEntries(fixture).Length != 0)
        throw new InvalidOperationException("Use an existing empty temporary fixture directory.");
      var baseline = Baseline();
      byte[] original = (byte[])Call("SecurityPolicy", "EmbeddedBaseline");
      var altered = new byte[original.Length + 1]; Array.Copy(original, altered, original.Length); altered[altered.Length - 1] = 32;
      bool rejected = false;
      try { Call("SecurityPolicy", "VerifyBaseline", altered, Call("SecurityPolicy", "ApprovedBaselineHash")); }
      catch (TargetInvocationException error) { rejected = error.InnerException is InvalidOperationException; }
      Record("P01", "Altered external baseline rejected", rejected);
      Record("P02", "Suspended BitLocker with 100 percent encryption", Status(Call("SecurityPolicy", "EvaluateBitLocker", Get(baseline, "BitLocker"), 0, 1, 100)));
      Record("P03", "Antivirus query failure cannot pass", Status(Call("NativeSecurityChecks", "EvaluateAntivirus", -1, 0)));
      Record("P04", "Successful local update query with catalog freshness unknown", Status(Call("SecurityPolicy", "EvaluateUpdates", Get(baseline, "WindowsUpdate"), 2, 0, false)));

      var wifiRule = Get(baseline, "CorporateWifi");
      var wifi = New("WifiConnection"); Set(wifi, "Connected", true); Set(wifi, "Ssid", Encoding.UTF8.GetBytes("MCP-INT-TEMP")); Set(wifi, "SecurityEnabled", false);
      var connections = List("WifiConnection"); connections.Add(wifi);
      var ssids = new List<string> { (string)Get(wifiRule, "Ssid") }; ssids.AddRange((IEnumerable<string>)Get(wifiRule, "AlternativeSsids"));
      var wifiMethod = TypeOf("NativeSecurityChecks").GetMethod("EvaluateWifi", All, null,
        new[] { typeof(IList<string>), typeof(IList<>).MakeGenericType(TypeOf("WifiConnection")), typeof(bool), typeof(bool), typeof(string), typeof(IList<string>) }, null);
      Record("P05", "Connected open TEMP network under current exception", Status(wifiMethod.Invoke(null, new[] { (object)ssids, connections, Get(wifiRule, "RequireSecurity"), Get(wifiRule, "RequireOneX"), Get(wifiRule, "ProfileName"), Get(wifiRule, "AllowUnencryptedSsids") })));

      using (var form = (Form)New("ScannerForm")) {
        var softwareRule = New("Rule"); Set(softwareRule, "Name", "Google Chrome"); Set(softwareRule, "Required", true);
        var fake = New("SoftwareInfo"); Set(fake, "DisplayName", "Google Chrome"); Set(fake, "DisplayVersion", "999.0");
        Set(fake, "InstallLocation", Path.Combine(fixture, "nonexistent-installation"));
        var apps = List("SoftwareInfo"); apps.Add(fake);
        object match = TypeOf("ScannerForm").GetMethod("FindMatchingSoftware", All).Invoke(form, new[] { (object)apps, softwareRule });
        Record("P06", "Fabricated software inventory entry with nonexistent path selected", match != null);

        var rule = ((IList)Get(baseline, "SecurityAgents"))[0];
        var fakeAgent = New("SoftwareInfo"); Set(fakeAgent, "DisplayName", "Cortex XDR"); Set(fakeAgent, "DisplayVersion", "999.0");
        Record("P07", "Agent inventory and Running state without console evidence", Status(Call("AgentInspection", "Evaluate", rule, fakeAgent, "Running", false, false)));

        var windows = New("WindowsRule"); Set(windows, "Edition", "Pro"); Set(windows, "MinimumBuild", "26100");
        var device = New("Device"); Set(device, "Windows", "Windows 11 Pro Education"); Set(device, "Build", "26100"); Set(device, "UBR", 1);
        if (device.GetType().GetField("EditionId", All) != null) Set(device, "EditionId", "ProfessionalEducation");
        Record("P08", "Edition Pro accepts Pro Education through substring comparison", Status(Call("SecurityPolicy", "EvaluateWindows", windows, device, new string[0], true)));

        var inventory = New("AdminInventory"); Set(inventory, "Complete", true); Set(inventory, "ComputerName", "SIMULATED-AUDIT");
        var account = New("AdminIdentity"); Set(account, "Sid", "S-1-5-21-123-456-789-1001"); Set(account, "Name", "4dm0ns1t3"); Set(account, "Kind", 1); Set(account, "Disabled", (bool?)true);
        ((IList)Get(inventory, "LocalUsers")).Add(account); ((IList)Get(inventory, "Members")).Add(account);
        Record("P09", "Required support account disabled but still administrator", Status(Call("LocalAdminInspection", "Evaluate", Get(baseline, "LocalAdministrators"), inventory, false)));

        // Force a predictable local PDF write failure. Never touch real evidence.
        var identity = Activator.CreateInstance(TypeOf("OperatorIdentity"), All, null,
          new object[] { "11111111-1111-4111-8111-111111111111", "audit@example.test", "Simulated audit", "technician", "Simulated", "audit" }, null);
        Set(form, "scanOperator", identity); Set(form, "scanId", "22222222-2222-4222-8222-222222222222");
        Set(device, "Hostname", "SIMULATED-AUDIT"); Set(device, "Serial", "SIMULATED-NOT-AN-ENDPOINT");
        Set(form, "device", device); Set(form, "baseline", baseline); Set(form, "started", DateTime.Now);
        Set(form, "storageRoot", fixture); Set(form, "evidenceFolder", fixture);
        var results = (IList)Get(form, "results");
        foreach (string name in (string[])TypeOf("ScanWorkflow").GetField("ControlNames", All).GetValue(null)) {
          var result = New("ScanResult"); Set(result, "Name", name); Set(result, "Critical", true); Set(result, "Status", "OK"); results.Add(result);
        }
        bool failed = false;
        var publish = TypeOf("EvidenceStore").GetMethod("PublishRun", All);
        if (publish != null) {
          string staging = null;
          Action<string> failPdf = folder => {
            staging = folder;
            using (var locked = new FileStream(Path.Combine(folder, "Reporte.pdf"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
              File.WriteAllText(Path.Combine(folder, "Reporte.pdf"), "SIMULATED PDF");
          };
          try { publish.Invoke(null, new object[] { fixture, "SIMULATED", DateTime.Now, args[0], "test-baseline", "test-policy", failPdf }); }
          catch (TargetInvocationException error) { if (!(error.InnerException is IOException)) throw; failed = true; }
          Record("P10", "PDF failure stays in an incomplete unpublished run", new { forcedWriteFailed = failed,
            approvedJsonExists = staging != null && File.Exists(Path.Combine(staging, "Resultado.json")),
            stagingIsIncomplete = staging != null && staging.EndsWith(".incomplete"),
            completeRunCount = CountCompleteRuns(fixture) });
        } else {
        using (var locked = new FileStream(Path.Combine(fixture, "Reporte.pdf"), FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
          try { TypeOf("ScannerForm").GetMethod("CreateEvidence", All).Invoke(form, null); }
          catch (TargetInvocationException error) { if (!(error.InnerException is IOException)) throw; failed = true; }
        }
        var jsonPath = Path.Combine(fixture, "Resultado.json");
        var data = File.Exists(jsonPath) ? new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath)) : null;
        Record("P10", "PDF failure leaves partial evidence", new { forcedWriteFailed = failed,
          jsonVerdict = data == null ? null : (string)data["FinalResult"], manifestExists = File.Exists(Path.Combine(fixture, "Integrity.json")),
          uiEvidenceReady = Get(form, "evidenceReady") });
        }
      }
      Console.WriteLine(new JavaScriptSerializer().Serialize(new { assemblyVersion = assembly.GetName().Version.ToString(),
        scope = "Synthetic method-level probes; no real endpoint scan, registry changes, authentication or network calls", observations }));
      return 0;
    } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
  }
  static int CountCompleteRuns(string root) {
    int count = 0;
    foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
      if ((bool)Call("EvidenceStore", "IsCompleteRun", directory)) count++;
    return count;
  }
}
