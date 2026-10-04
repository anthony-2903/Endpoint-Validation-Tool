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
    var original = File.ReadAllBytes("Baseline.json");
    SecurityPolicy.VerifyBaseline(original, SecurityPolicy.ApprovedBaselineHash());
    var modified = original.Concat(new byte[] { 32 }).ToArray();
    bool rejected = false;
    try { SecurityPolicy.VerifyBaseline(modified, SecurityPolicy.ApprovedBaselineHash()); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Changing baseline before the first scan is rejected");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { Edition = "", MinimumBuild = "", MinimumUBR = 0 }) != null, "Empty Windows standard cannot pass");
    Assert(SecurityPolicy.WindowsConfigurationError(new WindowsRule { Edition = "Enterprise", MinimumBuild = "26100", MinimumUBR = 0 }) == null, "Explicit Windows standard accepts zero UBR as a deliberate threshold");
    var windowsDevice = new Device { Windows = "Windows 11 Enterprise", Build = "26100", UBR = 7000 };
    var hotfixes = new[] { "KB5050000" };
    var pendingWindows = SecurityPolicy.EvaluateWindows(new WindowsRule { Edition = "", MinimumBuild = "" }, windowsDevice, hotfixes);
    Assert(pendingWindows.Status == "ADVERTENCIA", "Missing TI standard is pending approval rather than a failed inventory query");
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
    Assert(!ScanWorkflow.IsReady(pendingDelivery), "Collected inventory with pending TI approval cannot produce APTO");
    Assert(SecurityPolicy.UpdateServer("Default") == 0 && SecurityPolicy.UpdateServer("Managed") == 1, "Default and managed sources do not force public Windows Update");
    var updates = new WindowsUpdateRule { Required = true, RequireNoPendingUpdates = true, RequireNoReboot = true, Online = true };
    Assert(SecurityPolicy.EvaluateUpdates(updates, 3, 0, false).Status == "NO EVALUADO", "Partially successful update search cannot pass");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 4, 0, false).Status == "NO EVALUADO", "Failed update search cannot pass");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 0, false).Status == "OK", "Completed online search without pending updates passes");
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 2, false).Status == "ADVERTENCIA", "Pending updates prevent delivery");
    updates.Online = false;
    Assert(SecurityPolicy.EvaluateUpdates(updates, 2, 0, false).Status == "ADVERTENCIA", "Completed offline query warns that catalog freshness is pending");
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
    Assert(SecurityPolicy.EvaluateAgent(agent, installed, "Running").Status == "NO EVALUADO", "Required agent needs an approved minimum version");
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
}
