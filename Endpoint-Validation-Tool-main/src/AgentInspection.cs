using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.ServiceProcess;
using Microsoft.Win32;

namespace EndpointReadinessScanner {
  internal sealed class SoftwareInventory {
    internal readonly List<SoftwareInfo> Apps = new List<SoftwareInfo>();
    internal readonly List<string> Errors = new List<string>();
    internal readonly Dictionary<SoftwareInfo, string> Sources = new Dictionary<SoftwareInfo, string>();
  }
  internal sealed class AgentService {
    internal string Name, DisplayName, State;
  }
  internal sealed class ServiceInventory {
    internal readonly List<AgentService> Services = new List<AgentService>();
    internal string Error;
  }
  internal static class AgentInspection {
    internal static IEnumerable<string> Names(Rule rule) {
      return new[] { rule.ServiceName }.Concat(rule.ServiceNames ?? new List<string>()).Where(name => !string.IsNullOrWhiteSpace(name));
    }
    internal static bool RequiresService(Rule rule) { return Names(rule).Any() || (rule.ServiceDisplayNames != null && rule.ServiceDisplayNames.Count > 0); }
    internal static bool MatchesService(Rule rule, AgentService service) {
      return Names(rule).Contains(service.Name, StringComparer.OrdinalIgnoreCase) ||
        (rule.ServiceDisplayNames != null && rule.ServiceDisplayNames.Contains(service.DisplayName, StringComparer.OrdinalIgnoreCase));
    }
    internal static string ClassifyServiceError(Exception error) {
      for (var cause = error; cause != null; cause = cause.InnerException) {
        var native = cause as Win32Exception;
        if (native != null && native.NativeErrorCode == 1060) return "NotInstalled";
      }
      return "Unknown";
    }
    internal static ServiceInventory ReadServices(IList<Rule> rules) {
      var inventory = new ServiceInventory();
      ServiceController[] services = null;
      try {
        services = ServiceController.GetServices();
        foreach (var service in services) {
          try {
          var item = new AgentService { Name = service.ServiceName, DisplayName = service.DisplayName };
          if (!rules.Any(rule => MatchesService(rule, item))) continue;
          try { item.State = service.Status.ToString(); }
          catch (Exception error) { item.State = ClassifyServiceError(error); }
          inventory.Services.Add(item);
          } catch { inventory.Error = "El inventario de servicios está incompleto: una entrada no pudo leerse."; }
        }
      } catch { inventory.Error = "No se pudo consultar el inventario de servicios de Windows."; }
      finally { if (services != null) foreach (var service in services) service.Dispose(); }
      return inventory;
    }
    internal static string ServiceState(Rule rule, ServiceInventory inventory, out string detail) {
      if (!RequiresService(rule)) { detail = "Sin servicio requerido"; return "NotRequired"; }
      var matches = inventory.Services.Where(service => MatchesService(rule, service)).ToList();
      detail = string.Join("; ", matches.Select(service => service.Name + " (" + service.DisplayName + "): " + service.State));
      if (matches.Count == 0) {
        detail = inventory.Error ?? ("Servicios esperados no encontrados: " + string.Join(", ", Names(rule).Concat(rule.ServiceDisplayNames ?? new List<string>())));
        return inventory.Error == null ? "NotInstalled" : "Unknown";
      }
      if (matches.Any(service => service.State == "Running")) return "Running";
      if (inventory.Error != null || matches.Any(service => service.State == "Unknown")) return "Unknown";
      return matches[0].State;
    }
    internal static bool MatchesSoftware(SoftwareInfo app, Rule rule) {
      if (app == null || string.IsNullOrWhiteSpace(app.DisplayName)) return false;
      return new[] { rule.Name }.Concat(rule.DisplayNamePatterns ?? new List<string>()).Any(prefix => {
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var value = app.DisplayName.Trim(); prefix = prefix.Trim();
        return value.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
          (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && value.Length > prefix.Length && " -([".Contains(value[prefix.Length]));
      });
    }
    internal static SoftwareInventory ReadSoftware(IList<Rule> rules) {
      var result = new SoftwareInventory();
      foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
      foreach (var view in Environment.Is64BitOperatingSystem ? new[] { RegistryView.Registry64, RegistryView.Registry32 } : new[] { RegistryView.Registry32 }) {
        string source = hive + "/" + view;
        try {
          using (var root = RegistryKey.OpenBaseKey(hive, view)) {
            using (var uninstall = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) {
              if (uninstall != null) foreach (var key in uninstall.GetSubKeyNames()) {
                try {
                  using (var entry = uninstall.OpenSubKey(key)) {
                    if (entry == null) { result.Errors.Add(source + ": una entrada de software no pudo leerse."); continue; }
                    var name = Convert.ToString(entry.GetValue("DisplayName"));
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var app = new SoftwareInfo { DisplayName = name.Trim(), DisplayVersion = Convert.ToString(entry.GetValue("DisplayVersion")).Trim(), InstallLocation = Convert.ToString(entry.GetValue("InstallLocation")).Trim() };
                    result.Apps.Add(app); result.Sources[app] = source + "/Uninstall";
                  }
                } catch { result.Errors.Add(source + ": una entrada de software no pudo leerse."); }
              }
            }
            if (hive == RegistryHive.LocalMachine) foreach (var rule in rules.Where(rule => rule.RegistryInstallKeys != null))
            foreach (var path in rule.RegistryInstallKeys) {
              try {
                using (var key = root.OpenSubKey(path)) {
                  if (key == null) continue;
                  // Some vendor agents register a service and product key without an
                  // uninstall entry. A DWORD version is not guessed as System.Version.
                  var version = key.GetValue("Version") as string;
                  var app = new SoftwareInfo { DisplayName = rule.Name, DisplayVersion = version ?? "", InstallLocation = "" };
                  result.Apps.Add(app); result.Sources[app] = source + "/" + path;
                }
              } catch { result.Errors.Add(source + "/" + path + ": registro del agente no disponible."); }
            }
          }
        } catch { result.Errors.Add(source + ": inventario de software no disponible."); }
      }
      return result;
    }
    internal static ProtectionCheck Evaluate(Rule rule, SoftwareInfo app, string state, bool inventoryIncomplete, bool strict) {
      if (app == null && rule.Required && (inventoryIncomplete || state == "Running" || state == "Unknown"))
        return new ProtectionCheck("NO EVALUADO", state == "Running" ? "Servicio detectado, pero no se pudo confirmar el registro de instalación del producto." : "No se pudo confirmar la instalación: inventario incompleto o servicio no verificable.");
      return SecurityPolicy.EvaluateAgent(rule, app, state, strict);
    }
  }
}
