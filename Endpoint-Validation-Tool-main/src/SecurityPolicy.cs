using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace EndpointReadinessScanner {
  internal static class SecurityPolicy {
    internal const string Version = "1.6.5";
    internal static string Hash(byte[] value) {
      using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", "").ToLowerInvariant();
    }
    internal static string ApprovedBaselineHash() {
      using (var stream = typeof(SecurityPolicy).Assembly.GetManifestResourceStream("EndpointReadinessScanner.ApprovedBaseline.json")) {
        if (stream == null) throw new InvalidOperationException("La compilación no contiene un baseline aprobado.");
        using (var data = new MemoryStream()) { stream.CopyTo(data); return Hash(data.ToArray()); }
      }
    }
    internal static void VerifyBaseline(byte[] bytes, string approvedHash) {
      if (!string.Equals(Hash(bytes), approvedHash, StringComparison.Ordinal))
        throw new InvalidOperationException("Baseline.json no coincide con la configuración de esta versión. Solicite una versión aprobada a TI; no se realizará el escaneo.");
    }
    internal static void Validate(Baseline value) {
      if (value == null || string.IsNullOrWhiteSpace(value.BaselineVersion)) throw new InvalidOperationException("Falta la versión del baseline.");
      if (value.BitLocker == null || value.BitLocker.MinimumEncryptionPercentage < 0 || value.BitLocker.MinimumEncryptionPercentage > 100)
        throw new InvalidOperationException("Porcentaje de BitLocker inválido (0–100).");
      if (value.WindowsUpdate == null || !new[] { "Default", "Managed", "WindowsUpdate" }.Contains(value.WindowsUpdate.UpdateSource ?? "Default"))
        throw new InvalidOperationException("Fuente de Windows Update inválida.");
      if (value.ScanTimeoutSeconds < 5 || value.ScanTimeoutSeconds > 300) throw new InvalidOperationException("ScanTimeoutSeconds debe estar entre 5 y 300.");
      ValidateRules(value.SecurityAgents, "agentes"); ValidateRules(value.RequiredSoftware, "software");
    }
    static void ValidateRules(List<Rule> rules, string group) {
      if (rules == null || rules.Count == 0 || rules.Any(r => r == null || string.IsNullOrWhiteSpace(r.Name)))
        throw new InvalidOperationException("Lista de " + group + " incompleta.");
      if (rules.Select(r => r.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rules.Count)
        throw new InvalidOperationException("Hay requisitos duplicados de " + group + ".");
      foreach (var rule in rules) {
        Version version;
        if (!string.IsNullOrWhiteSpace(rule.MinimumVersion) && !System.Version.TryParse(rule.MinimumVersion, out version))
          throw new InvalidOperationException("Versión mínima inválida: " + rule.Name);
        if (rule.DisplayNamePatterns != null && rule.DisplayNamePatterns.Any(pattern => string.IsNullOrWhiteSpace(pattern) || pattern.Length > 160))
          throw new InvalidOperationException("Prefijo de nombre inválido: " + rule.Name);
        if (rule.DetectionKind != null && !new[] { "Registry", "Antivirus", "Firewall" }.Contains(rule.DetectionKind))
          throw new InvalidOperationException("Método de detección no soportado: " + rule.Name);
      }
    }
    internal static string WindowsConfigurationError(WindowsRule rule) {
      int build;
      if (rule == null || string.IsNullOrWhiteSpace(rule.Edition) || !int.TryParse(rule.MinimumBuild, out build) || build <= 0 || rule.MinimumUBR < 0)
        return "TI debe definir Edition, MinimumBuild y MinimumUBR antes de aprobar Windows.";
      if (rule.ApprovedKB != null && rule.ApprovedKB.Any(k => string.IsNullOrWhiteSpace(k) || !System.Text.RegularExpressions.Regex.IsMatch(k, @"^KB\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
        return "ApprovedKB contiene un identificador inválido.";
      return null;
    }
    internal static string WindowsInventory(Device device, IEnumerable<string> hotfixes) {
      string identity = device == null ? "Windows: no disponible" : "Windows: " + (device.Windows ?? "no disponible") + "; build: " + (device.Build ?? "no disponible") + "." + device.UBR;
      string fixes = hotfixes == null ? "No disponible" : string.Join(", ", hotfixes);
      if (fixes.Length == 0) fixes = "Ninguna KB devuelta por QFE";
      return identity + "\r\nKB inventariadas (QFE; cobertura limitada): " + fixes;
    }
    internal static ProtectionCheck EvaluateWindows(WindowsRule rule, Device device, IEnumerable<string> hotfixes) {
      int currentBuild;
      if (device == null || string.IsNullOrWhiteSpace(device.Windows) || !int.TryParse(device.Build, out currentBuild) || currentBuild <= 0 || device.UBR < 0 || hotfixes == null)
        return new ProtectionCheck("NO EVALUADO", "No se pudo obtener el inventario completo de Windows / KB.");
      string configurationError = WindowsConfigurationError(rule);
      if (configurationError != null) return new ProtectionCheck("ADVERTENCIA", "Inventario consultado; aprobación pendiente. " + configurationError);
      var problems = new List<string>();
      int minimumBuild = int.Parse(rule.MinimumBuild);
      if (device.Windows.IndexOf(rule.Edition, StringComparison.OrdinalIgnoreCase) < 0) problems.Add("Edición requerida: " + rule.Edition);
      if (currentBuild < minimumBuild) problems.Add("Build mínimo: " + minimumBuild);
      if (currentBuild == minimumBuild && device.UBR < rule.MinimumUBR) problems.Add("UBR mínimo: " + rule.MinimumUBR);
      foreach (string required in rule.ApprovedKB ?? new List<string>())
        if (!hotfixes.Contains(required, StringComparer.OrdinalIgnoreCase)) problems.Add("KB faltante: " + required);
      return new ProtectionCheck(problems.Any() ? "FALLA" : "OK", string.Join("\r\n", problems));
    }
    internal static int UpdateServer(string source) {
      if (source == null || source == "Default") return 0;
      if (source == "Managed") return 1;
      if (source == "WindowsUpdate") return 2;
      throw new InvalidOperationException("Fuente de actualizaciones inválida.");
    }
    internal static ProtectionCheck EvaluateUpdates(WindowsUpdateRule rule, int resultCode, int count, bool reboot) {
      if (resultCode != 2 || count < 0) return new ProtectionCheck("NO EVALUADO", "La búsqueda de Windows Update no terminó correctamente; código " + resultCode + ".");
      var problems = new List<string>();
      if (rule.RequireNoPendingUpdates && count > 0) problems.Add(count + " actualización(es) pendiente(s).");
      if (rule.RequireNoReboot && reboot) problems.Add("Hay un reinicio pendiente para completar actualizaciones.");
      if (problems.Count > 0) return new ProtectionCheck("ADVERTENCIA", string.Join("\r\n", problems));
      if (!rule.Online && rule.RequireNoPendingUpdates) return new ProtectionCheck("ADVERTENCIA", "Consulta local completada sin pendientes conocidos; falta verificar la vigencia del catálogo con la fuente autorizada por TI.");
      return new ProtectionCheck("OK", "Sin incumplimientos de Windows Update según el baseline.");
    }
    internal static ProtectionCheck EvaluateBitLocker(BitLockerRule rule, int protection, int conversion, int percentage) {
      if (percentage < 0 || percentage > 100 || conversion < 0 || conversion > 5 || protection < 0 || protection > 2 || protection == 2)
        return new ProtectionCheck("NO EVALUADO", "Estado de BitLocker desconocido.");
      bool ready = percentage >= rule.MinimumEncryptionPercentage && (!rule.RequireProtection || protection == 1) && conversion != 3 && conversion != 5;
      return new ProtectionCheck(ready ? "OK" : "FALLA", "Protección: " + (protection == 1 ? "activa" : "inactiva") + "; cifrado: " + percentage + "%; estado de conversión: " + conversion);
    }
    internal static ProtectionCheck EvaluateAgent(Rule rule, SoftwareInfo app, string serviceState) {
      if (app == null) return new ProtectionCheck(rule.Required ? "FALLA" : "OK", "No instalado" + (rule.Required ? "" : " (opcional)"));
      if (!string.IsNullOrWhiteSpace(rule.ServiceName) && serviceState != "Running")
        return new ProtectionCheck(rule.Required ? (serviceState == "Unknown" ? "NO EVALUADO" : "FALLA") : "OK", "Servicio " + rule.ServiceName + ": " + serviceState);
      if (rule.Required && string.IsNullOrWhiteSpace(rule.MinimumVersion)) return new ProtectionCheck("NO EVALUADO", "TI debe definir una versión mínima para este agente.");
      Version current, minimum;
      if (!string.IsNullOrWhiteSpace(rule.MinimumVersion)) {
        if (!System.Version.TryParse(app.DisplayVersion, out current)) return new ProtectionCheck(rule.Required ? "NO EVALUADO" : "OK", "No se pudo comprobar la versión instalada.");
        if (!System.Version.TryParse(rule.MinimumVersion, out minimum) || current < minimum)
          return new ProtectionCheck(rule.Required ? "FALLA" : "OK", "Versión inferior a " + rule.MinimumVersion);
      }
      return new ProtectionCheck("OK", "Instalado; versión " + (app.DisplayVersion ?? "no disponible") + (string.IsNullOrWhiteSpace(rule.ServiceName) ? "" : "; servicio Running") + (string.IsNullOrWhiteSpace(rule.MinimumVersion) ? "; sin mínimo de versión definido" : ""));
    }
  }
}
