using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using EndpointReadinessScanner;

static class WifiPolicyTests {
  static int total;
  static void Assert(bool value, string name) {
    total++; if (!value) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
  }
  static Baseline Configuration() {
    return new JavaScriptSerializer().Deserialize<Baseline>(Encoding.UTF8.GetString(SecurityPolicy.EmbeddedBaseline()).TrimStart('\ufeff'));
  }
  static WifiConnection Connection(string ssid, bool encrypted) {
    return new WifiConnection { Connected = true, Ssid = Encoding.UTF8.GetBytes(ssid), SecurityKnown = true,
      SecurityEnabled = encrypted, OneXKnown = true, OneXEnabled = false, ProfileName = ssid };
  }
  static string Status(CorporateWifiRule rule, params WifiConnection[] connections) {
    var accepted = new[] { rule.Ssid }.Concat(rule.AlternativeSsids ?? new List<string>()).ToArray();
    return NativeSecurityChecks.EvaluateWifi(accepted, connections, rule.RequireSecurity, rule.RequireOneX,
      rule.ProfileName, rule.AllowUnencryptedSsids).Status;
  }
  internal static int Run() {
    total = 0;
    var baseline = Configuration();
    SecurityPolicy.Validate(baseline);
    var rule = baseline.CorporateWifi;
    Assert(rule.RequireSecurity && rule.AllowUnencryptedSsids.SequenceEqual(new[] { "MCP-INT-TEMP" }),
      "Release permits only the explicit TEMP exception while corporate encryption remains required");
    var temp = Connection("MCP-INT-TEMP", false);
    Assert(Status(rule, temp) == "OK", "The reported connected unencrypted TEMP network passes its explicit exception");
    temp.SecurityEnabled = true;
    Assert(Status(rule, temp) == "OK", "The TEMP exception also permits an encrypted TEMP connection");
    var corp = Connection("MCP_INT_CORP", true);
    Assert(Status(rule, corp) == "OK", "Connected encrypted CORP remains accepted");
    corp.SecurityEnabled = false;
    Assert(Status(rule, corp) == "FALLA", "The TEMP exception cannot approve an unencrypted CORP connection");
    corp.SecurityKnown = false;
    Assert(Status(rule, corp) == "NO EVALUADO", "Unknown CORP encryption still cannot pass");
    temp.SecurityKnown = false;
    Assert(Status(rule, temp) == "OK", "TEMP does not request encryption metadata that its exception does not require");
    bool tempNeedsSecurity = NativeSecurityChecks.RequiresWifiSecurity(temp.Ssid, rule.RequireSecurity, rule.AllowUnencryptedSsids);
    bool corpNeedsSecurity = NativeSecurityChecks.RequiresWifiSecurity(corp.Ssid, rule.RequireSecurity, rule.AllowUnencryptedSsids);
    Assert(!tempNeedsSecurity && corpNeedsSecurity && WifiProfileReader.CanUseProfile(temp, false, tempNeedsSecurity, false) &&
      !WifiProfileReader.CanUseProfile(corp, false, corpNeedsSecurity, false), "SSID-only reader applies the encryption exception to TEMP without weakening CORP metadata checks");
    Assert(Status(rule, Connection("INVITADOS", false)) == "FALLA", "An unrelated open network remains rejected");
    Assert(Status(rule, Connection("MCP-INT-TEMP-INVITADOS", false)) == "FALLA", "A network name prefix cannot inherit the TEMP exception");
    Assert(Status(rule, Connection("mcp-int-temp", false)) == "FALLA", "TEMP matching remains case sensitive and exact");
    temp.Connected = false;
    Assert(Status(rule, temp) == "FALLA", "A disconnected or saved TEMP profile does not pass");
    temp.Connected = true; temp.Error = "Access denied"; temp.ErrorCode = 5;
    Assert(Status(rule, temp) == "NO EVALUADO", "A TEMP exception cannot bypass denied connection queries");
    temp.Error = null; temp.ErrorCode = 0;
    rule.RequireOneX = true;
    Assert(Status(rule, temp) == "FALLA", "An encryption exception does not disable an independently required 802.1X rule");
    rule.RequireOneX = false; rule.ProfileName = "Required profile";
    Assert(Status(rule, temp) == "FALLA", "An encryption exception does not disable a configured profile rule");
    rule.ProfileName = ""; rule.AllowUnencryptedSsids = null; temp.SecurityKnown = true; temp.SecurityEnabled = false;
    Assert(Status(rule, temp) == "FALLA", "A baseline without exceptions preserves the previous encryption requirement");
    foreach (var invalid in new[] { new[] { "INVITADOS" }, new[] { "*" }, new[] { "mcp-int-temp" }, new[] { "MCP-INT-TEMP", "MCP-INT-TEMP" } }) {
      var bad = Configuration(); bad.CorporateWifi.AllowUnencryptedSsids = invalid.ToList();
      bool rejected = false;
      try { SecurityPolicy.Validate(bad); } catch (InvalidOperationException) { rejected = true; }
      Assert(rejected && Status(bad.CorporateWifi, Connection("MCP-INT-TEMP", false)) == "NO EVALUADO",
        "Invalid encryption exceptions are rejected before approval: " + string.Join(", ", invalid));
    }
    return total;
  }
}
