using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EndpointReadinessScanner;

static class SecurityTests {
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  internal static int Run() {
    TestStandaloneBaseline();
    Assert(StartupAccess.GetDenialReason(delegate { return true; }) == null, "An administrative process may start without a specific account name requirement");
    Assert(StartupAccess.GetDenialReason(delegate { return false; }) != null, "A process without administrator privileges is denied before scanning");
    Assert(StartupAccess.GetDenialReason(delegate { throw new InvalidOperationException("Token query failed"); }).Contains("Acceso bloqueado"), "An unavailable privilege check denies access instead of allowing scanning");
    var original = File.ReadAllBytes("Baseline.json");
    SecurityPolicy.VerifyBaseline(original, SecurityPolicy.ApprovedBaselineHash());
    var modified = original.Concat(new byte[] { 32 }).ToArray();
    bool rejected = false;
    try { SecurityPolicy.VerifyBaseline(modified, SecurityPolicy.ApprovedBaselineHash()); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Changing baseline before the first scan is rejected");
    var emptyWindowsRule = new WindowsRule { Edition = "", MinimumBuild = "", MinimumUBR = 0 };
    Assert(SecurityPolicy.WindowsConfigurationError(emptyWindowsRule, true) != null, "Strict mode requires a Windows standard");
    Assert(SecurityPolicy.WindowsConfigurationError(emptyWindowsRule) == null, "Optional mode permits inventory without corporate Windows thresholds");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { MinimumBuild = "invalid" }) != null, "Optional mode still rejects invalid configured Windows build");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { MinimumUBR = 10 }) != null, "A configured UBR requires a Windows build for comparison");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { ApprovedKB = new List<string> { "invalid" } }) != null, "Optional mode still rejects invalid configured KB identifiers");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { Edition = "Enterprise", MinimumBuild = "26100", MinimumUBR = 0 }) == null, "Explicit Windows standard accepts zero UBR as a deliberate threshold");
    var windowsDevice = new Device { Windows = "Windows 11 Enterprise", EditionId = "Enterprise", Build = "26100", UBR = 7000 };
    var hotfixes = new[] { "KB5050000" };
    var pendingWindows = SecurityPolicy.EvaluateWindows(emptyWindowsRule, windowsDevice, hotfixes, true);
    Assert(pendingWindows.Status == "ADVERTENCIA", "Strict mode warns when corporate Windows thresholds are missing");
    var optionalWindows = SecurityPolicy.EvaluateWindows(emptyWindowsRule, windowsDevice, hotfixes);
    Assert(optionalWindows.Status == "OK" && optionalWindows.Details.Contains("sin restricción") && optionalWindows.Details.Contains("ninguna configurada"), "Optional Windows inventory passes and discloses the absent thresholds");
    Assert(SecurityPolicy.EvaluateWindows(emptyWindowsRule, windowsDevice, null).Status == "NO EVALUADO", "Optional mode cannot pass an unavailable Windows KB inventory");
    Assert(SecurityPolicy.EvaluateWindows(emptyWindowsRule, new Device { Windows = "Windows 7", Build = "7601", UBR = 0 }, hotfixes).Status == "FALLA", "Inventory mode still requires the supported Windows platform");
    Assert(SecurityPolicy.EvaluateWindows(new WindowsRule { Edition = "Pro" }, windowsDevice, hotfixes).Status == "FALLA", "Optional mode enforces a configured edition even without a build threshold");
    Assert(SecurityPolicy.EvaluateWindows(new WindowsRule { MinimumBuild = "26200" }, windowsDevice, hotfixes).Status == "FALLA", "Optional mode enforces a configured build even without an edition requirement");
    Assert(SecurityPolicy.EvaluateWindows(new WindowsRule { ApprovedKB = new List<string> { "KB9999999" } }, windowsDevice, hotfixes).Status == "FALLA", "Optional mode enforces a configured KB even without edition and build thresholds");
    string inventory = SecurityPolicy.WindowsInventory(windowsDevice, hotfixes);
    Assert(inventory.Contains("Windows 11 Enterprise") && inventory.Contains("26100.7000") && inventory.Contains("KB5050000"), "Windows edition build UBR and KB remain visible without an acceptance standard");
    var standard = new WindowsRule { Edition = "Enterprise", MinimumBuild = "26100", MinimumUBR = 6000, ApprovedKB = new List<string>(hotfixes) };
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, hotfixes).Status == "OK", "Windows can pass against a defined matching standard");
    windowsDevice.UBR = 5000;
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, hotfixes).Status == "FALLA", "Lower UBR on the same Windows build fails");
    windowsDevice.Build = "26200"; windowsDevice.UBR = 1;
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, hotfixes).Status == "OK", "UBR is not compared between different Windows builds");
    windowsDevice.Build = "26000";
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, hotfixes).Status == "FALLA", "Older Windows build still fails");
    windowsDevice.Build = "26100"; windowsDevice.UBR = 7000;
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, new string[0]).Status == "FALLA", "Configured missing KB still prevents approval");
    Assert(SecurityPolicy.EvaluateWindows(standard, windowsDevice, null).Status == "NO EVALUADO", "Unavailable KB inventory remains unevaluated");
    var pendingDelivery = Enumerable.Range(0,7).Select(i => new ScanResult { Name = ScanWorkflow.ControlNames[i], Critical = true, Status = "OK" }).ToList();
    pendingDelivery[4].Status = pendingWindows.Status;
    Assert(!ScanWorkflow.IsReady(pendingDelivery), "Missing required standard still prevents APTO in strict mode");
    pendingDelivery[4].Status = optionalWindows.Status;
    Assert(ScanWorkflow.IsReady(pendingDelivery), "Optional corporate standard permits APTO when all configured checks pass");
    var admins = new[] { "PC\\Administrator" };
    Assert(SecurityPolicy.EvaluateAdmins(new string[0], admins).Status == "OK", "Administrator inventory can pass without an optional comparison list");
    Assert(SecurityPolicy.EvaluateAdmins(new string[0], admins, true).Status == "ADVERTENCIA", "Strict mode requires an administrator comparison list");
    Assert(SecurityPolicy.EvaluateAdmins(new string[0], null).Status == "NO EVALUADO", "Optional administrator standard cannot hide an inventory failure");
    Assert(SecurityPolicy.EvaluateAdmins(new[] { "pc\\administrator" }, admins).Status == "OK", "Configured administrator comparison ignores account letter case");
    Assert(SecurityPolicy.EvaluateAdmins(new[] { "PC\\Allowed" }, admins).Status == "FALLA", "Optional mode still rejects administrators outside a configured list");
    Assert(SecurityPolicy.UpdateServer("Default") == 0 && SecurityPolicy.UpdateServer("Managed") == 1, "Default and managed sources do not force public Windows Update");
    var updates = new WindowsUpdateRule { Required = true, RequireNoPendingUpdates = true, RequireNoReboot = true, Online = true };
    Assert(SecurityPolicy.EvaluateUpdates(updates, 3, 0, false).Status == "NO EVALUADO", "Partially successful update search cannot pass");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 4, 0, false).Status == "NO EVALUADO", "Failed update search cannot pass");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 0, false).Status == "OK", "Completed online search without pending updates passes");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 2, false).Status == "ADVERTENCIA", "Pending updates prevent delivery");
    updates.Online = false;
    var optionalUpdates = SecurityPolicy.EvaluateUpdates(updates, 2, 0, false);
    Assert(optionalUpdates.Status == "OK" && optionalUpdates.Details.Contains("vigencia del catálogo no se comprobó"), "Completed local query can pass and discloses its catalog freshness limit");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 1, false).Status == "ADVERTENCIA", "Optional catalog freshness does not hide known pending updates");
    updates.RequireFreshCatalog = true;
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 0, false).Status == "ADVERTENCIA", "Requiring fresh catalog keeps offline-only validation pending");
    pendingDelivery[4].Status = "OK"; pendingDelivery[5].Status = SecurityPolicy.EvaluateUpdates(updates, 2, 0, false).Status;
    Assert(!ScanWorkflow.IsReady(pendingDelivery), "Update freshness warning still prevents APTO");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 0, true).Status == "ADVERTENCIA", "Offline search still reports a known pending reboot");
    var bitlocker = new BitLockerRule { Required = true, RequireProtection = true, MinimumEncryptionPercentage = 100 };
    Assert(SecurityPolicy.EvaluateBitLocker(bitlocker, 1, 2, 80).Status == "FALLA", "Protected but partially encrypted volume cannot pass");
    Assert(SecurityPolicy.EvaluateBitLocker(bitlocker, 1, 1, 100).Status == "OK", "Fully encrypted and protected volume passes");
    Assert(SecurityPolicy.EvaluateBitLocker(bitlocker, 0, 1, 100).Status == "FALLA", "Suspended BitLocker protection fails");
    Assert(SecurityPolicy.EvaluateBitLocker(bitlocker, 2, 1, 100).Status == "NO EVALUADO", "Unknown protection cannot pass");
    var agent = new Rule { Name = "Endpoint Central", Required = true, ServiceName = "Agent", MinimumVersion = "2.0" };
    var installed = new SoftwareInfo { DisplayName = agent.Name, DisplayVersion = "2.1" };
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Stopped").Status == "FALLA", "Installed agent with a stopped service cannot pass");
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Running").Status == "OK", "Installed running agent with approved version passes");
    installed.DisplayVersion = "1.0";
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Running").Status == "FALLA", "Older agent version fails");
    installed.DisplayVersion = "unknown";
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Running").Status == "NO EVALUADO", "Unparseable agent version cannot pass");
    agent.MinimumVersion = "";
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Running", true).Status == "NO EVALUADO", "Strict mode requires a minimum version for a required agent");
    var optionalAgent = SecurityPolicy.EvaluateAgent(agent, installed, "Running");
    Assert(optionalAgent.Status == "OK" && optionalAgent.Details.Contains("sin mínimo de versión definido"), "Installed running agent can pass without an optional minimum and discloses that limit");
    Assert(SecurityPolicy.EvaluateAgent(agent, null, "Running").Status == "FALLA", "Optional agent minimum cannot hide a missing required installation");
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Stopped").Status == "FALLA", "Optional agent minimum cannot hide a stopped required service");
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Unknown").Status == "NO EVALUADO", "Optional agent minimum cannot hide an unknown required service state");
    agent.Required = false;
    Assert(SecurityPolicy.EvaluateAgent(agent, null, "NotInstalled").Status == "OK", "Optional missing agent does not fail delivery");
    var wifi = new WifiConnection { Connected = true, Ssid = System.Text.Encoding.UTF8.GetBytes("corp"), SecurityEnabled = false, OneXEnabled = false, ProfileName = "Approved" };
    Assert(NativeSecurityChecks.EvaluateWifi("corp", new[] { wifi }, true, true, "Approved").Status == "FALLA", "Same SSID without corporate security cannot pass");
    wifi.SecurityEnabled = true; wifi.OneXEnabled = true;
    Assert(NativeSecurityChecks.EvaluateWifi("corp", new[] { wifi }, true, true, "Approved").Status == "OK", "SSID security OneX and profile must match on the same adapter");
    Assert(NativeSecurityChecks.EvaluateWifi("corp", new[] { wifi }, true, true, "Other").Status == "FALLA", "Wrong corporate profile cannot pass");
    var results = Enumerable.Range(0,7).Select(i => new ScanResult { Name = ScanWorkflow.ControlNames[i], Critical = true, Status = i == 1 ? "FALLA" : "OK" }).ToList();
    var calls = new int[7];
    var checks = Enumerable.Range(0,7).Select(i => (Func<ScanResult>)(() => {
      calls[i]++;
      return new ScanResult { Name = ScanWorkflow.ControlNames[i], Critical = true, Status = i == 0 ? "FALLA" : "OK" };
    })).ToList();
    ScanWorkflow.RevalidateForDeliveryAsync(results,checks,null).GetAwaiter().GetResult();
    Assert(calls.SequenceEqual(new[] {1,2,1,1,1,1,1}), "Resolving pending controls triggers a full final scan");
    Assert(!ScanWorkflow.IsReady(results) && results[0].Status == "FALLA", "A previously green control becoming red prevents final APTO");
    var slow = ScanWorkflow.EvaluateAsync(0, () => { System.Threading.Thread.Sleep(250); return new ScanResult { Name = ScanWorkflow.ControlNames[0], Status = "OK" }; }, 0).GetAwaiter().GetResult();
    Assert(slow.Status == "NO EVALUADO", "Timeout cannot produce a green result");
    System.Threading.Thread.Sleep(300); ScanWorkflow.EnsureIdle();
    return total;
  }
  static void TestStandaloneBaseline() {
    string folder = Path.Combine(Path.GetTempPath(), "ApptaStandaloneBaseline_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    string path = Path.Combine(folder, "Baseline.json");
    try {
      byte[] embedded = SecurityPolicy.EmbeddedBaseline();
      byte[] standalone = SecurityPolicy.ReadBaseline(folder);
      Assert(standalone.SequenceEqual(embedded), "EXE-only download loads its embedded baseline without an external JSON");
      var baseline = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Baseline>(System.Text.Encoding.UTF8.GetString(standalone).TrimStart('\ufeff'));
      SecurityPolicy.Validate(baseline);
      Assert(!string.IsNullOrWhiteSpace(baseline.BaselineVersion) && SecurityPolicy.Hash(standalone) == SecurityPolicy.ApprovedBaselineHash(), "Standalone configuration belongs to this release and passes its original validation");
      Assert(!File.Exists(path), "Loading the standalone baseline does not create files in the download folder");
      File.WriteAllBytes(path, embedded);
      Assert(SecurityPolicy.ReadBaseline(folder).SequenceEqual(embedded), "An exact external release baseline remains supported");
      File.WriteAllBytes(path, embedded.Concat(new byte[] { 32 }).ToArray());
      bool rejected = false;
      try { SecurityPolicy.ReadBaseline(folder); } catch (InvalidOperationException) { rejected = true; }
      Assert(rejected, "A modified external baseline is rejected instead of being silently replaced");
      File.WriteAllText(path, System.Text.Encoding.UTF8.GetString(embedded).Replace(baseline.BaselineVersion, "0.0.0"));
      rejected = false;
      try { SecurityPolicy.ReadBaseline(folder); } catch (InvalidOperationException) { rejected = true; }
      Assert(rejected, "An external baseline from another release cannot override the embedded rules");
      File.WriteAllBytes(path, embedded);
      using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
        rejected = false;
        try { SecurityPolicy.ReadBaseline(folder); } catch (IOException) { rejected = true; }
        Assert(rejected, "An unreadable external baseline remains an error instead of silently falling back");
      }
      File.Delete(path);
      byte[] revalidation = SecurityPolicy.ReadBaseline(folder);
      var device = new Device { Hostname = "BASELINE-TEST", Serial = "SIMULATED" };
      ScanWorkflow.ValidateRevalidationContext(System.Text.Encoding.UTF8.GetString(standalone), System.Text.Encoding.UTF8.GetString(revalidation), device, device);
      Assert(revalidation.SequenceEqual(standalone) && !File.Exists(path), "Revalidation uses the same embedded configuration when the downloaded EXE has no companion files");
    } finally { Directory.Delete(folder, true); }
  }
}
