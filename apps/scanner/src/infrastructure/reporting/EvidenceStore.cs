using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace EndpointReadinessScanner {
  internal static class EvidenceStore {
    internal static string DefaultRoot() {
      return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApptaScanner");
    }
    internal static void RejectLinks(string path) {
      for (var current = new DirectoryInfo(Path.GetFullPath(path)); current != null; current = current.Parent) {
        if ((Directory.Exists(current.FullName) || File.Exists(current.FullName)) &&
            (File.GetAttributes(current.FullName) & FileAttributes.ReparsePoint) != 0)
          throw new IOException("No se permite guardar evidencia a través de enlaces de directorio: " + current.FullName);
      }
    }
    internal static void PrivateDirectory(string path) {
      RejectLinks(path); Directory.CreateDirectory(path); RejectLinks(path);
      var security = new DirectorySecurity(); security.SetAccessRuleProtection(true, false);
      var user = WindowsIdentity.GetCurrent().User;
      if (user == null) throw new IOException("No se pudo identificar al usuario que guarda la evidencia.");
      foreach (var sid in new[] { user, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
        security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
          InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
      Directory.SetAccessControl(path, security);
    }
    internal static string NewRun(string storageRoot, string serial, DateTime timestamp) {
      return NewRun(storageRoot, serial, timestamp, false);
    }
    static string NewRun(string storageRoot, string serial, DateTime timestamp, bool provisional) {
      PrivateDirectory(storageRoot);
      string evidence = Path.Combine(storageRoot, "Evidence"); PrivateDirectory(evidence);
      string id = Regex.Replace(serial ?? "UNKNOWN", @"[^a-zA-Z0-9._-]", "_");
      if (id.Length > 100) id = id.Substring(0, 100);
      string folder = Path.Combine(evidence, timestamp.ToString("yyyy"), timestamp.ToString("MM"), id + "_" + timestamp.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N") + (provisional ? ".incomplete" : ""));
      RejectLinks(folder); Directory.CreateDirectory(folder); RejectLinks(folder);
      return folder;
    }
    internal static string PublishRun(string storageRoot, string serial, DateTime timestamp, string scannerPath,
      string baselineHash, string baselineVersion, Action<string> writeFiles) {
      if (writeFiles == null) throw new ArgumentNullException("writeFiles");
      string staging = NewRun(storageRoot, serial, timestamp, true);
      string destination = staging.Substring(0, staging.Length - ".incomplete".Length);
      // A failed write is retained only in an explicitly incomplete directory.
      // Never reuse or remove an earlier run, and never expose staging to the UI.
      writeFiles(staging);
      Seal(staging, scannerPath, baselineHash, baselineVersion);
      var completion = new { State = "Complete", PublicationId = Path.GetFileName(destination), ClockSource = "EndpointLocalClock", CompletedAtUtc = DateTime.UtcNow.ToString("o"),
        ManifestSHA256 = SecurityPolicy.Hash(File.ReadAllBytes(Path.Combine(staging, "Integrity.json"))) };
      File.WriteAllText(Path.Combine(staging, "Completion.json"), new JavaScriptSerializer().Serialize(completion));
      if (!VerifyFiles(staging)) throw new IOException("La evidencia no pudo verificarse antes de publicarla.");
      RejectLinks(staging); RejectLinks(destination);
      // Same parent/volume: a single directory rename publishes the complete set.
      // An existing destination is an error, never an overwrite.
      Directory.Move(staging, destination);
      return destination;
    }
    internal static bool IsCompleteRun(string folder) {
      return !string.IsNullOrWhiteSpace(folder) && !folder.TrimEnd(Path.DirectorySeparatorChar).EndsWith(".incomplete", StringComparison.OrdinalIgnoreCase) && VerifyFiles(folder);
    }
    static bool VerifyFiles(string folder) {
      try {
        RejectLinks(folder);
        var json = new JavaScriptSerializer();
        foreach (string name in new[] { "Reporte.pdf", "Resultado.json", "Resumen.txt", "Auditoria.log", "Integrity.json", "Completion.json" }) {
          string path = Path.Combine(folder, name); RejectLinks(path);
          if (!File.Exists(path) || new FileInfo(path).Length == 0) return false;
        }
        var completion = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(folder, "Completion.json")));
        if ((string)completion["State"] != "Complete" || (string)completion["ManifestSHA256"] != SecurityPolicy.Hash(File.ReadAllBytes(Path.Combine(folder, "Integrity.json")))) return false;
        var manifest = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(folder, "Integrity.json")));
        var hashes = (Dictionary<string, object>)manifest["Files"];
        foreach (string name in new[] { "Reporte.pdf", "Resultado.json", "Resumen.txt", "Auditoria.log" })
          if ((string)hashes[name] != SecurityPolicy.Hash(File.ReadAllBytes(Path.Combine(folder, name)))) return false;
        return true;
      } catch { return false; }
    }
    internal static void Seal(string folder, string scannerPath, string baselineHash, string baselineVersion) {
      var files = new Dictionary<string, string>();
      foreach (string name in new[] { "Reporte.pdf", "Resultado.json", "Resumen.txt", "Auditoria.log" })
        files[name] = SecurityPolicy.Hash(File.ReadAllBytes(Path.Combine(folder, name)));
      var integrity = new { ScannerVersion = SecurityPolicy.Version, ScannerSHA256 = SecurityPolicy.Hash(File.ReadAllBytes(scannerPath)),
        BaselineVersion = baselineVersion, BaselineSHA256 = baselineHash, Files = files,
        IntegrityNotice = "Hashes para detectar cambios frente a una copia aprobada. Este manifiesto no está firmado y no prueba inmutabilidad por sí solo." };
      File.WriteAllText(Path.Combine(folder, "Integrity.json"), new JavaScriptSerializer().Serialize(integrity));
    }
  }
}
