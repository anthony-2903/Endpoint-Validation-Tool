using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.IO;
using EndpointReadinessScanner;

static class AgentInspectionTests {
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  internal static int Run() {
    total = 0;
    var baseline = new JavaScriptSerializer().Deserialize<Baseline>(File.ReadAllText("Baseline.json"));
    SecurityPolicy.Validate(baseline);
    var cortex = baseline.SecurityAgents.First(rule => rule.Name == "Cortex XDR");
    var endpoint = baseline.SecurityAgents.First(rule => rule.Name == "ManageEngine UEMS - Agent");
    var ema = baseline.SecurityAgents.First(rule => rule.Name == "Intel EMA");
    Assert(cortex.ServiceName == "cyserver" && cortex.ServiceNames.Contains("CyveraService"), "Cortex checks the current core service and the approved legacy service");
    foreach (var version in new[] { "7.3.1.12345", "8.5.2.24033", "9.1.0.1234" }) {
      var versioned = new SoftwareInfo { DisplayName = "Cortex XDR " + version, DisplayVersion = version };
      Assert(AgentInspection.MatchesSoftware(versioned, cortex), "Versioned Cortex product name is recognized: " + version);
      var evaluated = AgentInspection.Evaluate(cortex, versioned, "Running", false, false);
      Assert(evaluated.Status == "OK" && evaluated.Details.Contains(version), "Installed Cortex version is reported without an undefined minimum: " + version);
    }
    var services = new ServiceInventory();
    services.Services.Add(new AgentService { Name = "cyserver", DisplayName = "Cortex XDR", State = "Running" });
    string detail;
    Assert(AgentInspection.ServiceState(cortex, services, out detail) == "Running" && detail.Contains("cyserver"), "Modern Cortex service is recognized and included in evidence");
    services.Services.Clear(); services.Services.Add(new AgentService { Name = "CyveraService", DisplayName = "Traps", State = "Running" });
    Assert(AgentInspection.ServiceState(cortex, services, out detail) == "Running", "Legacy Cortex service can satisfy the same product requirement");
    services.Services.Clear(); services.Services.Add(new AgentService { Name = "VendorAgent", DisplayName = "ManageEngine UEMS - Agent", State = "Running" });
    Assert(AgentInspection.ServiceState(endpoint, services, out detail) == "Running", "Exact approved UEMS display name recognizes service-name variations");
    services.Services[0] = new AgentService { Name = "ManageEngine UEMS - Agent", DisplayName = "Vendor agent", State = "Running" };
    Assert(AgentInspection.ServiceState(endpoint, services, out detail) == "Running", "The confirmed UEMS name is also recognized as an internal service name");
    services.Services[0].Name = "VendorAgent";
    services.Services[0].DisplayName = "ManageEngine UEMS - Agent Health Checker";
    Assert(AgentInspection.ServiceState(endpoint, services, out detail) == "NotInstalled", "A health checker or unrelated helper cannot replace the core agent service");
    services.Services[0] = new AgentService { Name = "EMAService", DisplayName = "Intel EMA Server", State = "Running" };
    Assert(AgentInspection.ServiceState(ema, services, out detail) == "NotInstalled", "An EMA server service is not mistaken for the endpoint agent");
    services.Services.Clear(); services.Error = "Access denied";
    Assert(AgentInspection.ServiceState(cortex, services, out detail) == "Unknown", "An unavailable service inventory is not reported as a missing service");
    Assert(AgentInspection.ClassifyServiceError(new InvalidOperationException("wrapper", new Win32Exception(5))) == "Unknown", "Wrapped access denied cannot become NotInstalled");
    Assert(AgentInspection.ClassifyServiceError(new InvalidOperationException("wrapper", new Win32Exception(1060))) == "NotInstalled", "Only native service-does-not-exist is classified as absent");
    Assert(AgentInspection.MatchesSoftware(new SoftwareInfo { DisplayName = "ManageEngine UEMS - Agent" }, endpoint), "Current Endpoint Central product name matches the approved inventory aliases");
    Assert(AgentInspection.MatchesSoftware(new SoftwareInfo { DisplayName = "GlobalProtect(64-bit)" }, baseline.SecurityAgents.First(rule => rule.Name == "GlobalProtect")), "Product packaging suffixes are recognized at literal word boundaries");
    Assert(!AgentInspection.MatchesSoftware(new SoftwareInfo { DisplayName = "Cortex XDRFake" }, cortex), "A substring that only resembles a product name cannot pass");
    var installed = new SoftwareInfo { DisplayName = "Cortex XDR", DisplayVersion = "" };
    Assert(AgentInspection.Evaluate(cortex, null, "NotInstalled", true, false).Status == "NO EVALUADO", "Incomplete registry inventory cannot produce a false missing-agent failure");
    Assert(AgentInspection.Evaluate(cortex, null, "Running", false, false).Status == "NO EVALUADO", "A service alone does not approve an unconfirmed product installation");
    Assert(AgentInspection.Evaluate(cortex, installed, "Stopped", false, false).Status == "FALLA", "Corrections do not approve a stopped required agent");
    Assert(AgentInspection.Evaluate(cortex, installed, "Unknown", false, false).Status == "NO EVALUADO", "An installed agent with unqueryable service remains unapproved");
    Assert(ema.RegistryInstallKeys.Contains(@"SOFTWARE\Intel\EmaAgent"), "Intel EMA can be found using its documented product key without an uninstall entry");
    var names = new[] { baseline.CorporateWifi.Ssid }.Concat(baseline.CorporateWifi.AlternativeSsids).ToArray();
    var wifi = new WifiConnection { Name = "Test", Connected = true, Ssid = Encoding.UTF8.GetBytes("MCP-INT-TEMP"), SecurityEnabled = true };
    Assert(NativeSecurityChecks.EvaluateWifi(names, new[] { wifi }, true).Status == "OK", "Connected encrypted MCP-INT-TEMP is an accepted corporate alternative");
    wifi.Ssid = Encoding.UTF8.GetBytes("MCP_INT_CORP");
    Assert(NativeSecurityChecks.EvaluateWifi(names, new[] { wifi }, true).Status == "OK", "The original corporate Wi-Fi remains accepted");
    wifi.Ssid = Encoding.UTF8.GetBytes("MCP-INT-TEMP"); wifi.SecurityEnabled = false;
    Assert(NativeSecurityChecks.EvaluateWifi(names, new[] { wifi }, true).Status == "FALLA", "An alternative without an explicit exception still requires connection security");
    wifi.SecurityEnabled = true; wifi.Connected = false;
    Assert(NativeSecurityChecks.EvaluateWifi(names, new[] { wifi }, true).Status == "FALLA", "An alternative saved or disconnected network cannot pass");
    wifi.Connected = true; wifi.Ssid = Encoding.UTF8.GetBytes("mcp-int-temp");
    Assert(NativeSecurityChecks.EvaluateWifi(names, new[] { wifi }, true).Status == "FALLA", "Approved SSIDs still require exact byte and case matching");
    Assert(NativeSecurityChecks.EvaluateWifi(names, null, true).Status == "NO EVALUADO", "Unavailable Wi-Fi inventory does not approve an alternative network");
    return total;
  }
}
