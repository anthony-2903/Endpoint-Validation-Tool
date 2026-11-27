using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace EndpointReadinessScanner {
  internal static class SecurityPolicy {
    internal const string Version = "1.6.17";
    internal static string Hash(byte[] value) {
      using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", "").ToLowerInvariant();
    }
    internal static byte[] EmbeddedBaseline() {
      using (var stream = typeof(SecurityPolicy).Assembly.GetManifestResourceStream("EndpointReadinessScanner.ApprovedBaseline.json")) {
        if (stream == null) throw new InvalidOperationException("La compilación no contiene su baseline integrado.");
        using (var data = new MemoryStream()) { stream.CopyTo(data); return data.ToArray(); }
      }
    }
    internal static string ApprovedBaselineHash() { return Hash(EmbeddedBaseline()); }
    internal static byte[] ReadBaseline(string applicationDirectory) {
      byte[] embedded = EmbeddedBaseline();
      byte[] bytes;
      try { bytes = File.ReadAllBytes(Path.Combine(applicationDirectory, "Baseline.json")); }
      catch (FileNotFoundException) { return embedded; }
      catch (DirectoryNotFoundException) { return embedded; }
      // A supplied file must match the release. Permission and I/O failures must
      // remain visible rather than silently ignoring an unreadable configuration.
      VerifyBaseline(bytes, Hash(embedded));
      return bytes;
    }
    internal static void VerifyBaseline(byte[] bytes, string approvedHash) {
      if (!string.Equals(Hash(bytes), approvedHash, StringComparison.Ordinal))
        throw new InvalidOperationException("Baseline.json no coincide con la configuración de esta versión. Utilice los archivos de la misma versión; cambiar requisitos requiere recompilar. No se realizará el escaneo.");
    }
    internal static void Validate(Baseline value) {
      if (value == null || string.IsNullOrWhiteSpace(value.BaselineVersion)) throw new InvalidOperationException("Falta la versión del baseline.");
      if (value.BitLocker == null || value.BitLocker.MinimumEncryptionPercentage < 0 || value.BitLocker.MinimumEncryptionPercentage > 100)
        throw new InvalidOperationException("Porcentaje de BitLocker inválido (0–100).");
      if (value.WindowsUpdate == null || !new[] { "Default", "Managed", "WindowsUpdate" }.Contains(value.WindowsUpdate.UpdateSource ?? "Default"))
        throw new InvalidOperationException("Fuente de Windows Update inválida.");
      if (value.ScanTimeoutSeconds < 5 || value.ScanTimeoutSeconds > 300) throw new InvalidOperationException("ScanTimeoutSeconds debe estar entre 5 y 300.");
      ValidateRules(value.SecurityAgents, "agentes"); ValidateRules(value.RequiredSoftware, "software");
      var wifi = value.CorporateWifi;
      if (wifi != null && wifi.AllowUnencryptedSsids != null && wifi.AllowUnencryptedSsids.Count > 0) {
        var accepted = new[] { wifi.Ssid }.Concat(wifi.AlternativeSsids ?? new List<string>()).Where(ssid => !string.IsNullOrWhiteSpace(ssid)).Distinct(StringComparer.Ordinal).ToList();
        string error = NativeSecurityChecks.WifiConfigurationError(accepted, wifi.AllowUnencryptedSsids);
        if (error != null) throw new InvalidOperationException(error);
      }
      if (value.LocalAdministrators != null && value.LocalAdministrators.AllowedMembers != null && value.LocalAdministrators.AllowedMembers.Any(string.IsNullOrWhiteSpace))
        throw new InvalidOperationException("AllowedMembers contiene un miembro vacío.");
      string adminError = LocalAdminInspection.ConfigurationError(value.LocalAdministrators);
      if (adminError != null) throw new InvalidOperationException(adminError);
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
        if (AgentInspection.Names(rule).Concat(rule.ServiceDisplayNames ?? new List<string>()).Any(name => string.IsNullOrWhiteSpace(name) || name.Length > 160 || name.Any(char.IsControl)))
          throw new InvalidOperationException("Nombre de servicio inválido: " + rule.Name);
        if (rule.ServiceNames != null && rule.ServiceNames.Any(string.IsNullOrWhiteSpace))
          throw new InvalidOperationException("Alias de servicio vacío: " + rule.Name);
        if (rule.ServiceExecutableNames != null && rule.ServiceExecutableNames.Any(name => string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
          throw new InvalidOperationException("Nombre de ejecutable del agente inválido: " + rule.Name);
        if (rule.RegistryInstallKeys != null && rule.RegistryInstallKeys.Any(path => string.IsNullOrWhiteSpace(path) || !path.StartsWith(@"SOFTWARE\", StringComparison.OrdinalIgnoreCase) || path.Length > 240 || path.Contains("..") || path.Any(char.IsControl)))
          throw new InvalidOperationException("Ruta de registro del agente inválida: " + rule.Name);
      }
    }
    internal static ProtectionCheck EvaluateAdmins(IList<string> allowed, IList<string> members, bool requireCorporateStandard = false) {
      if (members == null) return new ProtectionCheck("NO EVALUADO", "No se pudo consultar el grupo de administradores.");
      if (allowed == null || allowed.Count == 0)
        return requireCorporateStandard ? new ProtectionCheck("ADVERTENCIA", "El modo estricto exige definir AllowedMembers.") : new ProtectionCheck("OK", "Inventario consultado; no se configuró una lista de comparación de administradores.");
      var unexpected = members.Where(member => !allowed.Contains(member, StringComparer.OrdinalIgnoreCase)).ToList();
      return new ProtectionCheck(unexpected.Any() ? "FALLA" : "OK", unexpected.Any() ? "Miembros fuera de la lista configurada: " + string.Join(", ", unexpected) : "Los miembros cumplen la lista configurada.");
    }
    internal static string WindowsConfigurationError(WindowsRule rule, bool requireCorporateStandard = false) {
      int build;
      if (rule == null) return "Falta la sección Windows del baseline.";
      if (rule.MinimumUBR < 0) return "MinimumUBR debe ser mayor o igual a cero.";
      if (!string.IsNullOrWhiteSpace(rule.MinimumBuild) && (!int.TryParse(rule.MinimumBuild, out build) || build <= 0))
        return "MinimumBuild debe ser un número positivo o quedar vacío.";
      if (requireCorporateStandard && (string.IsNullOrWhiteSpace(rule.Edition) || string.IsNullOrWhiteSpace(rule.MinimumBuild)))
        return "El modo estricto exige definir Edition y MinimumBuild.";
      if (rule.MinimumUBR > 0 && string.IsNullOrWhiteSpace(rule.MinimumBuild))
        return "Un MinimumUBR mayor que cero requiere MinimumBuild para identificar el build al que corresponde.";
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
    internal static ProtectionCheck EvaluateWindows(WindowsRule rule, Device device, IEnumerable<string> hotfixes, bool requireCorporateStandard = false) {
      int currentBuild;
      if (device == null || string.IsNullOrWhiteSpace(device.Windows) || !int.TryParse(device.Build, out currentBuild) || currentBuild <= 0 || device.UBR < 0 || hotfixes == null)
        return new ProtectionCheck("NO EVALUADO", "No se pudo obtener el inventario completo de Windows / KB.");
      string configurationError = WindowsConfigurationError(rule, requireCorporateStandard);
      if (configurationError != null) return new ProtectionCheck("ADVERTENCIA", "Inventario consultado; revise la configuración. " + configurationError);
      var problems = new List<string>();
      if (!System.Text.RegularExpressions.Regex.IsMatch(device.Windows, @"^Windows (10|11)(\s|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        problems.Add("Se requiere Windows 10 o Windows 11.");
      if (!string.IsNullOrWhiteSpace(rule.Edition)) {
        if (string.IsNullOrWhiteSpace(device.EditionId)) return new ProtectionCheck("NO EVALUADO", "No se pudo consultar EditionID para comprobar la edición exacta de Windows.");
        if (!string.Equals(CanonicalEdition(rule.Edition), device.EditionId.Trim(), StringComparison.OrdinalIgnoreCase)) problems.Add("Edición requerida: " + rule.Edition + "; EditionID detectado: " + device.EditionId);
      }
      if (!string.IsNullOrWhiteSpace(rule.MinimumBuild)) {
        int minimumBuild = int.Parse(rule.MinimumBuild);
        if (currentBuild < minimumBuild) problems.Add("Build mínimo: " + minimumBuild);
        if (currentBuild == minimumBuild && device.UBR < rule.MinimumUBR) problems.Add("UBR mínimo: " + rule.MinimumUBR);
      }
      foreach (string required in rule.ApprovedKB ?? new List<string>())
        if (!hotfixes.Contains(required, StringComparer.OrdinalIgnoreCase)) problems.Add("KB faltante: " + required);
      string scope = "Criterios: Windows 10/11; edición: " + (string.IsNullOrWhiteSpace(rule.Edition) ? "sin restricción" : rule.Edition) +
        "; build mínimo: " + (string.IsNullOrWhiteSpace(rule.MinimumBuild) ? "sin mínimo" : rule.MinimumBuild + "; UBR mínimo en ese build: " + rule.MinimumUBR) +
        "; KB requeridas: " + (rule.ApprovedKB == null || rule.ApprovedKB.Count == 0 ? "ninguna configurada" : string.Join(", ", rule.ApprovedKB));
      return new ProtectionCheck(problems.Any() ? "FALLA" : "OK", problems.Any() ? string.Join("\r\n", problems) : scope);
    }
    internal static string CanonicalEdition(string edition) {
      string value = System.Text.RegularExpressions.Regex.Replace((edition ?? "").Trim(), @"^Windows\s+(?:10|11)\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
      switch (value.ToLowerInvariant()) {
        case "pro": return "Professional";
        case "pro n": return "ProfessionalN";
        case "pro education": return "ProfessionalEducation";
        case "pro education n": return "ProfessionalEducationN";
        case "pro for workstations": return "ProfessionalWorkstation";
        case "pro n for workstations": return "ProfessionalWorkstationN";
        case "home": return "Core";
        case "home n": return "CoreN";
        case "home single language": return "CoreSingleLanguage";
        case "enterprise multi-session": return "ServerRdsh";
        default: return value;
      }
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
      if (rule.RequireNoPendingUpdates && count > 0) problems.Add(WindowsUpdateDetails.CountText(count) + ".");
      if (rule.RequireNoReboot && reboot) problems.Add("Hay un reinicio pendiente para completar actualizaciones.");
      if (problems.Count > 0) return new ProtectionCheck("ADVERTENCIA", string.Join("\r\n", problems));
      if (!rule.Online && rule.RequireFreshCatalog) return new ProtectionCheck("ADVERTENCIA", "Consulta local completada; se exige comprobar la vigencia del catálogo mediante una consulta en línea.");
      return new ProtectionCheck("OK", rule.Online ? "Consulta en línea completada; cumple las reglas de pendientes y reinicio configuradas." : "Consulta local completada; cumple las reglas de pendientes y reinicio configuradas. La vigencia del catálogo no se comprobó ni se exige en esta configuración.");
    }
    internal static ProtectionCheck EvaluateBitLocker(BitLockerRule rule, int protection, int conversion, int percentage) {
      if (percentage < 0 || percentage > 100 || conversion < 0 || conversion > 5 || protection < 0 || protection > 2 || protection == 2)
        return new ProtectionCheck("NO EVALUADO", "Estado de BitLocker desconocido.");
      bool ready = percentage >= rule.MinimumEncryptionPercentage && (!rule.RequireProtection || protection == 1) && conversion != 3 && conversion != 5;
      return new ProtectionCheck(ready ? "OK" : "FALLA", "Protección: " + (protection == 1 ? "activa" : "inactiva") + "; cifrado: " + percentage + "%; estado de conversión: " + conversion);
    }
    internal static ProtectionCheck EvaluateAgent(Rule rule, SoftwareInfo app, string serviceState, bool requireCorporateStandard = false) {
      if (app == null) return new ProtectionCheck(rule.Required ? "FALLA" : "OK", "No instalado" + (rule.Required ? "" : " (opcional)"));
      if (AgentInspection.RequiresService(rule) && serviceState != "Running")
        return new ProtectionCheck(rule.Required ? (serviceState == "Unknown" ? "NO EVALUADO" : "FALLA") : "OK", "Servicio requerido: " + serviceState);
      if (requireCorporateStandard && rule.Required && string.IsNullOrWhiteSpace(rule.MinimumVersion)) return new ProtectionCheck("NO EVALUADO", "El modo estricto exige definir una versión mínima para este agente.");
      Version current, minimum;
      if (!string.IsNullOrWhiteSpace(rule.MinimumVersion)) {
        if (!System.Version.TryParse(app.DisplayVersion, out current)) return new ProtectionCheck(rule.Required ? "NO EVALUADO" : "OK", "No se pudo comprobar la versión instalada.");
        if (!System.Version.TryParse(rule.MinimumVersion, out minimum) || current < minimum)
          return new ProtectionCheck(rule.Required ? "FALLA" : "OK", "Versión inferior a " + rule.MinimumVersion);
      }
      return new ProtectionCheck("OK", "Instalado; versión " + (string.IsNullOrWhiteSpace(app.DisplayVersion) ? "no disponible" : app.DisplayVersion) + (AgentInspection.RequiresService(rule) ? "; servicio Running" : "") + (string.IsNullOrWhiteSpace(rule.MinimumVersion) ? "; sin mínimo de versión definido" : ""));
    }
  }
}
