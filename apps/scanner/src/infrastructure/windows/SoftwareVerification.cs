using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EndpointReadinessScanner {
  internal sealed class BinaryProduct {
    internal string ProductName, Version;
  }
  internal static class SoftwareVerification {
    // Hints are locations to inspect, never commands to execute. File product
    // metadata must independently match the expected product before approval.
    static readonly Dictionary<string, string[]> Hints = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
      { "Adobe Acrobat Reader", new[] { "AcroRd32.exe", "Reader\\AcroRd32.exe", "Acrobat.exe", "Acrobat\\Acrobat.exe", "Adobe\\Acrobat Reader DC\\Reader\\AcroRd32.exe", "Adobe\\Acrobat DC\\Acrobat\\Acrobat.exe" } },
      { "Microsoft 365 / Office", new[] { "WINWORD.EXE", "EXCEL.EXE", "root\\Office16\\WINWORD.EXE", "Office16\\WINWORD.EXE", "Microsoft Office\\root\\Office16\\WINWORD.EXE", "Microsoft Office\\Office16\\WINWORD.EXE" } },
      { "Autodesk DWG TrueView", new[] { "dwgviewr.exe" } },
      { "K-Lite Codec Pack", new[] { "CodecTweakTool.exe", "Tools\\CodecTweakTool.exe", "K-Lite Codec Pack\\Tools\\CodecTweakTool.exe" } },
      { "Huawei IdeaShare", new[] { "IdeaShare.exe", "Huawei\\IdeaShare\\IdeaShare.exe" } },
      { "Google Chrome", new[] { "chrome.exe", "Application\\chrome.exe", "Google\\Chrome\\Application\\chrome.exe" } },
      { "Google Earth Pro", new[] { "googleearth.exe", "client\\googleearth.exe", "Google\\Google Earth Pro\\client\\googleearth.exe" } },
      { "Microsoft Teams", new[] { "ms-teams.exe", "Teams.exe" } },
      { "Power BI", new[] { "PBIDesktop.exe", "bin\\PBIDesktop.exe", "Microsoft Power BI Desktop\\bin\\PBIDesktop.exe" } },
      { "Citrix Workspace", new[] { "SelfService.exe", "SelfServicePlugin\\SelfService.exe", "Citrix\\ICA Client\\SelfServicePlugin\\SelfService.exe" } },
      { "Xerox Workplace Cloud Client", new[] { "XeroxWorkplaceCloudClient.exe" } },
    };
    static readonly Dictionary<string, string[]> Products = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
      { "Adobe Acrobat Reader", new[] { "Adobe Acrobat", "Adobe Reader", "Acrobat Reader" } },
      { "Microsoft 365 / Office", new[] { "Microsoft Office", "Microsoft 365" } },
      { "K-Lite Codec Pack", new[] { "K-Lite Codec Pack", "Codec Tweak Tool", "CodecTweakTool" } },
      { "Google Earth Pro", new[] { "Google Earth", "Google Earth Pro" } },
      { "Power BI", new[] { "Microsoft Power BI", "Microsoft Power BI Desktop" } },
      { "Citrix Workspace", new[] { "Citrix Workspace", "Citrix ICA Client", "Citrix Self-Service Plug-in" } },
    };
    internal static string LocalExecutable(string value) {
      if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 || value.Any(char.IsControl)) return null;
      value = Environment.ExpandEnvironmentVariables(value.Trim());
      var match = Regex.Match(value, "^(?:\"([^\"]+\\.exe)\"|(.+?\\.exe))(?:\\s*,\\s*-?\\d+)?$", RegexOptions.IgnoreCase);
      if (!match.Success) return null;
      string path = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
      if (!Regex.IsMatch(path, @"^[A-Za-z]:\\") || path.Substring(2).Contains(":") || path.Split('\\').Any(part => part == "..")) return null;
      try { return Path.GetFullPath(path); } catch { return null; }
    }
    internal static BinaryProduct ReadBinary(string path) {
      // Reject network/device paths before probing existence. Reading version
      // resources does not execute the binary and does not validate its signature.
      path = LocalExecutable(path);
      if (path == null || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed) return null;
      EvidenceStore.RejectLinks(path);
      if (!File.Exists(path)) return null;
      var info = FileVersionInfo.GetVersionInfo(path);
      return new BinaryProduct { ProductName = info.ProductName,
        Version = AgentInspection.VersionFromFile(info.ProductVersion, info.FileVersion) };
    }
    static IEnumerable<string> Candidates(SoftwareInfo app, Rule rule) {
      var candidates = new List<string>();
      string[] hints;
      if (Hints.TryGetValue(rule.Name, out hints)) {
        string icon = LocalExecutable(app.DisplayIcon);
        bool iconInScope = string.IsNullOrWhiteSpace(app.InstallLocation);
        if (!iconInScope && app.InstallLocation.Length < 4096) {
          try {
            string scope = LocalExecutable(Path.Combine(app.InstallLocation.Trim().Trim('"'), "scope-check.exe"));
            iconInScope = scope != null && icon != null && icon.StartsWith(Path.GetDirectoryName(scope).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
          } catch { iconInScope = false; }
        }
        if (icon != null && iconInScope && hints.Any(hint => string.Equals(Path.GetFileName(hint), Path.GetFileName(icon), StringComparison.OrdinalIgnoreCase))) candidates.Add(icon);
        // If registration names a location, verify that location rather than
        // silently rescuing a stale/fabricated entry with another installation.
        var roots = !string.IsNullOrWhiteSpace(app.InstallLocation) ? new[] { app.InstallLocation } :
          new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
        foreach (string root in roots.Where(root => !string.IsNullOrWhiteSpace(root) && root.Length < 4096 && !root.Any(char.IsControl)))
          foreach (string hint in hints) {
            string path;
            try { path = LocalExecutable(Path.Combine(root.Trim().Trim('"'), hint)); } catch { continue; }
            if (path != null) candidates.Add(path);
          }
      }
      return candidates.Distinct(StringComparer.OrdinalIgnoreCase);
    }
    static bool MatchesProduct(string product, Rule rule) {
      string[] products;
      var aliases = Products.TryGetValue(rule.Name, out products) ? products : new[] { rule.Name }.Concat(rule.DisplayNamePatterns ?? new List<string>()).ToArray();
      return AgentInspection.MatchesSoftware(new SoftwareInfo { DisplayName = product }, new Rule { Name = rule.Name, DisplayNamePatterns = aliases.ToList() });
    }
    internal static SoftwareInfo FindVerified(IEnumerable<SoftwareInfo> apps, Rule rule, Func<string, BinaryProduct> read) {
      if (apps == null || rule == null) return null;
      var verified = new List<SoftwareInfo>();
      foreach (var app in apps.Where(app => app != null && !app.UserScoped && AgentInspection.MatchesSoftware(app, rule)))
        foreach (string path in Candidates(app, rule)) {
          try {
            var binary = read(path); Version version;
            if (binary == null || !MatchesProduct(binary.ProductName, rule) || !Version.TryParse(binary.Version, out version)) continue;
            verified.Add(new SoftwareInfo { DisplayName = app.DisplayName, DisplayVersion = binary.Version,
              InstallLocation = Path.GetDirectoryName(path), VerifiedExecutable = path });
          } catch { /* A candidate that cannot be verified cannot approve the rule. */ }
        }
      return verified.OrderByDescending(app => Version.Parse(app.DisplayVersion)).FirstOrDefault();
    }
    internal static ProtectionCheck Evaluate(Rule rule, SoftwareInventory inventory, Func<string, BinaryProduct> read) {
      var matches = inventory.Apps.Where(app => AgentInspection.MatchesSoftware(app, rule)).ToList();
      var verified = FindVerified(matches, rule, read);
      if (verified == null) {
        if (!rule.Required) return new ProtectionCheck("OK", "Opcional; instalación no verificada.");
        if (matches.Count > 0 || inventory.Errors.Count > 0 || rule.Name == "Microsoft Teams")
          return new ProtectionCheck("NO EVALUADO", "No se pudo confirmar un ejecutable del producto y su versión. " +
            (matches.Any(app => app.UserScoped) ? "Las entradas por usuario no acreditan instalación para el destinatario del equipo. " : "") +
            "Un registro o paquete MSIX sin verificación independiente no acredita instalación funcional.");
        return new ProtectionCheck("FALLA", "No se encontró una instalación registrada del producto.");
      }
      string detail = "Binario verificado: " + verified.VerifiedExecutable + "; versión del archivo: " + verified.DisplayVersion +
        ". Verifica presencia y metadatos; no certifica firma, ejecución funcional ni salud en consola.";
      Version minimum;
      if (!string.IsNullOrWhiteSpace(rule.MinimumVersion)) {
        if (!Version.TryParse(rule.MinimumVersion, out minimum)) return new ProtectionCheck("NO EVALUADO", "Versión mínima inválida.");
        if (Version.Parse(verified.DisplayVersion) < minimum) return new ProtectionCheck(rule.Required ? "FALLA" : "OK", detail + " Mínimo requerido: " + minimum);
      }
      return new ProtectionCheck("OK", detail);
    }
  }
}
