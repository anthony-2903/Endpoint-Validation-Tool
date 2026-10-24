using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EndpointReadinessScanner;

static class MetadataDiagnosticsTests {
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  internal static int Run() {
    total = 0;
    var wifi = new WifiConnection { InterfaceId = Guid.NewGuid(), Connected = true, Ssid = Encoding.UTF8.GetBytes("MCP-INT-TEMP") };
    WifiProfileReader.ApplySecurity(wifi, "RsnaPsk", "Ccmp");
    Assert(wifi.SecurityEnabled && wifi.SecurityKnown && !wifi.OneXEnabled, "SSID-only API preserves encrypted PSK security without falsely declaring 802.1X");
    Assert(NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "OK", "Verified SSID-only connection can approve the accepted TEMP network");
    WifiProfileReader.ApplySecurity(wifi, "Unknown", "Unknown");
    Assert(NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "NO EVALUADO", "Unknown encryption cannot produce a green Wi-Fi result");
    WifiProfileReader.ApplySecurity(wifi, "Open80211", "None");
    Assert(NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "FALLA", "SSID-only fallback does not approve an open temporary network");
    WifiProfileReader.ApplySecurity(wifi, "Rsna", "Ccmp");
    Assert(wifi.OneXEnabled && wifi.OneXKnown, "Enterprise authentication retains the configured 802.1X check");
    WifiProfileReader.ApplySecurity(wifi, "Ihv", "Ccmp");
    Assert(WifiProfileReader.CanUseProfile(wifi, false, true, false) && NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "OK", "Verified SSID and encryption do not need an optional 802.1X lookup");
    Assert(!WifiProfileReader.CanUseProfile(wifi, false, true, true) && NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true, true).Status == "NO EVALUADO", "Required 802.1X still needs verified authentication");
    WifiProfileReader.ApplySecurity(wifi, "Wpa3Enterprise", "Gcmp256");
    Assert(wifi.OneXKnown && wifi.OneXEnabled && WifiProfileReader.CanUseProfile(wifi, false, true, true) && NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true, true).Status == "OK", "Documented WPA3 Enterprise verifies enterprise security without a full WLAN query");
    WifiProfileReader.ApplySecurity(wifi, "Rsna", "RsnUseGroup");
    Assert(wifi.SecurityKnown && wifi.SecurityEnabled && WifiProfileReader.CanUseProfile(wifi, false, true, true), "Documented RSN group encryption avoids an unnecessary native query");
    Assert(!WifiProfileReader.CanUseProfile(wifi, true, true, true), "A configured native WLAN profile still needs native verification");
    WifiProfileReader.ApplySecurity(wifi, "Unknown", "Unknown");
    Assert(!WifiProfileReader.CanUseProfile(wifi, false, true, false) && WifiProfileReader.CanUseProfile(wifi, false, false, false) && NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "NO EVALUADO", "Unknown encryption stays unapproved when security is required");
    WifiProfileReader.ApplySecurity(wifi, "Open80211", "None");
    Assert(WifiProfileReader.CanUseProfile(wifi, false, true, false) && NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true).Status == "FALLA", "A verified open connection fails without another query");
    Assert(!WifiProfileReader.CanUseProfile(null, false, false, false), "Missing profile cannot skip another query");
    wifi.Error = "Access denied";
    Assert(!WifiProfileReader.CanUseProfile(wifi, false, false, false), "A denied profile cannot replace a successful query");
    wifi.Error = null;
    Assert(WifiProfileReader.Match(Guid.NewGuid(), new[] { wifi }) == null, "SSID-only data cannot be applied to another wireless adapter");
    wifi.Connected = false;
    Assert(WifiProfileReader.Match(wifi.InterfaceId, new[] { wifi }) == null, "Disconnected saved profiles cannot be used as connection evidence");
    Assert(!WifiProfileReader.CanUseProfile(wifi, false, false, false), "Disconnected profiles cannot skip native verification");
    wifi.Connected = true; wifi.Error = "Access denied"; wifi.ErrorCode = 5; wifi.SecurityKnown = false;
    var denied = NativeSecurityChecks.EvaluateWifi(new[] { "MCP-INT-TEMP" }, new[] { wifi }, true);
    Assert(denied.Status == "NO EVALUADO" && denied.Details.Contains("Seguridad: No disponible"), "Denied WLAN fields are shown as unavailable rather than falsely disabled");

    Assert(WindowsUpdateDetails.CountText(1) == "1 actualización pendiente", "A single pending update uses a readable count");
    var updates = Enumerable.Range(1, 12).Select(i => { var update = new PendingUpdateInfo { Title = "Actualización de prueba " + i, Downloaded = i == 1 }; update.KBs.Add("500000" + i); return update; }).ToList();
    var list = WindowsUpdateDetails.List(updates);
    Assert(list.Contains("12. Actualización de prueba 12") && !list.Contains(" y "), "The pending-update list includes all updates instead of truncating after ten");
    Assert(list.Contains("KB5000001") && list.Contains("descargada, pendiente de instalación"), "Update titles include KB identifiers and actual download state");
    var driver = new PendingUpdateInfo { Title = "Controlador del fabricante", Downloaded = false };
    Assert(WindowsUpdateDetails.Describe(driver, 1).Contains("KB no informada"), "A driver without a KB is still named without fabricating an identifier");
    driver.Title = null; driver.Error = "Título no consultable";
    Assert(WindowsUpdateDetails.Describe(driver, 1).Contains("Nombre no disponible") && WindowsUpdateDetails.Describe(driver, 1).Contains("Título no consultable"), "Unreadable update metadata stays visible as missing details");

    var names = new[] { "EmaAgent.exe" };
    Assert(AgentInspection.InstalledExecutablePath(@"""C:\Program Files\Intel\EmaAgent.exe"" -service", names) == @"C:\Program Files\Intel\EmaAgent.exe", "Quoted EMA service paths are parsed without executing their arguments");
    Assert(AgentInspection.InstalledExecutablePath(@"C:\Program Files\Intel\EmaAgent.exe -service", names) == @"C:\Program Files\Intel\EmaAgent.exe", "Unquoted EMA service paths with spaces are read as local binary paths");
    Assert(AgentInspection.InstalledExecutablePath(@"\\server\share\EmaAgent.exe", names) == null, "Remote executable paths are not queried for agent version evidence");
    Assert(AgentInspection.InstalledExecutablePath(@"C:\Tools\EMAInstaller.exe", names) == null, "An installer cannot replace the configured installed-agent executable");
    Assert(AgentInspection.VersionFromFile("v1.7.0 64bit", "") == "1.7.0", "EMA installed binary version is normalized without using the 64-bit marker as a version");
    var rule = new Rule { Name = "Intel EMA", DisplayNamePatterns = new List<string> { "Intel EMA" } };
    var inventory = new SoftwareInventory();
    var server = new SoftwareInfo { DisplayName = "Intel EMA", DisplayVersion = "1.15.0" };
    var agent = new SoftwareInfo { DisplayName = "Intel EMA", DisplayVersion = "1.7.0" };
    inventory.Apps.Add(server); inventory.Apps.Add(agent);
    inventory.Sources[server] = "Registry/Uninstall"; inventory.Sources[agent] = "Servicio/EmaAgent/C:/Program Files/Intel/EmaAgent.exe";
    Assert(AgentInspection.FindAgentSoftware(inventory, rule) == agent, "Installed EMA agent version is preferred over a higher installer/server inventory version");
    return total;
  }
}
