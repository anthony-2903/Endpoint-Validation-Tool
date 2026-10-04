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
      return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EndpointReadinessScanner");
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
      PrivateDirectory(storageRoot);
      string evidence = Path.Combine(storageRoot, "Evidence"); PrivateDirectory(evidence);
      string id = Regex.Replace(serial ?? "UNKNOWN", @"[^a-zA-Z0-9._-]", "_");
      if (id.Length > 100) id = id.Substring(0, 100);
      string folder = Path.Combine(evidence, timestamp.ToString("yyyy"), timestamp.ToString("MM"), id + "_" + timestamp.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N"));
      RejectLinks(folder); Directory.CreateDirectory(folder); RejectLinks(folder);
      return folder;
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
