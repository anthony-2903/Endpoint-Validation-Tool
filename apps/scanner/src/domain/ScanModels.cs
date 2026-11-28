using System;
using System.Collections.Generic;

namespace EndpointReadinessScanner {


  /// <summary>Regla reutilizable para software o servicios requeridos.</summary>
  public class Rule {
    public string Name { get; set; }
    public string ServiceName { get; set; }
    public List<string> ServiceNames { get; set; }
    public List<string> ServiceDisplayNames { get; set; }
    public List<string> RegistryInstallKeys { get; set; }
    public List<string> ServiceExecutableNames { get; set; }
    public bool Required { get; set; }
    public string MinimumVersion { get; set; }
    public string DetectionKind { get; set; }
    public List<string> DisplayNamePatterns { get; set; }
  }

  /// <summary>Miembros permitidos del grupo local Administradores.</summary>
  public class AdminRule { public List<string> AllowedMembers { get; set; } public bool RequireLocalAccountsOnly { get; set; } public List<string> RequiredLocalUsers { get; set; } }

  /// <summary>Parámetros esperados para BitLocker.</summary>
  public class BitLockerRule { public bool Required { get; set; } public int MinimumEncryptionPercentage { get; set; } public bool RequireProtection { get; set; } }

  /// <summary>Edición y nivel mínimo de Windows aprobado.</summary>
  public class WindowsRule { public string Edition { get; set; } public string MinimumBuild { get; set; } public int MinimumUBR { get; set; } public List<string> ApprovedKB { get; set; } }

  /// <summary>Determina si el equipo debe estar al día y sin reinicio pendiente.</summary>
  public class WindowsUpdateRule { public bool Required { get; set; } public bool RequireNoPendingUpdates { get; set; } public bool RequireNoReboot { get; set; } public string UpdateSource { get; set; } public bool Online { get; set; } public bool RequireFreshCatalog { get; set; } }

  /// <summary>Define la red Wi-Fi corporativa requerida.</summary>
  public class CorporateWifiRule { public bool Required { get; set; } public string Ssid { get; set; } public List<string> AlternativeSsids { get; set; } public List<string> AllowUnencryptedSsids { get; set; } public bool RequireSecurity { get; set; } public bool RequireOneX { get; set; } public string ProfileName { get; set; } }

  /// <summary>Archivo Baseline.json deserializado para el escaneo.</summary>
  public class Baseline {
    public string BaselineVersion { get; set; }
    public bool RequireCorporateStandard { get; set; }
    public int ScanTimeoutSeconds { get; set; }
    public AdminRule LocalAdministrators { get; set; }
    public BitLockerRule BitLocker { get; set; }
    public List<Rule> SecurityAgents { get; set; }
    public List<Rule> RequiredSoftware { get; set; }
    public WindowsRule Windows { get; set; }
    public WindowsUpdateRule WindowsUpdate { get; set; }
    public CorporateWifiRule CorporateWifi { get; set; }
  }

  /// <summary>Datos de identificación recopilados localmente del equipo.</summary>
  public class Device {
    public string Hostname;
    public string User;
    public string Domain;
    public string Manufacturer;
    public string Model;
    public string Serial;
    public string SystemType; // Laptop / Desktop / Mini PC / Workstation
    public string ValidationDate;
    public string Windows;
    public string EditionId;
    public string Version;
    public string Build;
    public int UBR;
  }

  /// <summary>Información de software detectado en el sistema.</summary>
  public class SoftwareInfo {
    public string DisplayName { get; set; }
    public string DisplayVersion { get; set; }
    public string InstallLocation { get; set; }
    public string DisplayIcon { get; set; }
    public bool UserScoped { get; set; }
    public string VerifiedExecutable { get; set; }
  }

  /// <summary>Resultado visible y exportable de un control.</summary>
  public class ScanResult {
    public string Name { get; set; }
    public bool Critical { get; set; }
    public string Status { get; set; }
    public string Expected { get; set; }
    public string Detected { get; set; }
    public string Problem { get; set; }
    public string Action { get; set; }
    public string EvaluatedAt { get; set; }
    public string Icon { get { return Status == "OK" ? "✓" : Status == "FALLA" ? "✕" : Status == "ADVERTENCIA" ? "!" : "?"; } }
  }


}
