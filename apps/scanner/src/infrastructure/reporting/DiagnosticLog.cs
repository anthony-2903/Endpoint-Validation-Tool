using System;
using System.IO;
using System.Text;

namespace EndpointReadinessScanner {
  // Optional diagnostics only. Never rotate or remove scan evidence.
  internal static class DiagnosticLog {
    internal const int MaxFileBytes = 1024 * 1024;
    internal const int ArchiveCount = 3;
    const int MaxMessageCharacters = 2048;
    static readonly object Sync = new object();
    static readonly Encoding Utf8 = new UTF8Encoding(false);

    internal static string Describe(Exception error) {
      return error == null ? "Unknown error" : error.GetType().Name + " (0x" + error.HResult.ToString("X8") + ")";
    }

    internal static bool TryWrite(string storageRoot, string name, string message) {
      try {
        Write(storageRoot, name, message);
        return true;
      } catch { return false; } // A locked or unavailable diagnostic must not change the scan verdict.
    }

    static void Write(string storageRoot, string name, string message) {
      if (name != "Scanner.log" && name != "StartupErrors.log")
        throw new ArgumentException("Unsupported diagnostic log name.", "name");
      var clean = new StringBuilder();
      string value = message ?? "";
      for (int i = 0; i < Math.Min(value.Length, MaxMessageCharacters); i++)
        clean.Append(char.IsControl(value[i]) ? ' ' : value[i]);
      if (value.Length > MaxMessageCharacters) clean.Append(" [truncated]");
      byte[] entry = Utf8.GetBytes(DateTime.Now.ToString("s") + " " + clean + Environment.NewLine);
      lock (Sync) {
        string folder = Path.Combine(storageRoot, "Logs");
        EvidenceStore.PrivateDirectory(folder);
        string path = Path.Combine(folder, name);
        // Validate every source and destination before removing or moving an archive.
        for (int i = 0; i <= ArchiveCount; i++) {
          string candidate = i == 0 ? path : path + "." + i;
          EvidenceStore.RejectLinks(candidate);
          if (Directory.Exists(candidate)) throw new IOException("A diagnostic path is a directory.");
        }
        if (File.Exists(path) && new FileInfo(path).Length + entry.Length > MaxFileBytes) {
          string oldest = path + "." + ArchiveCount;
          if (File.Exists(oldest)) File.Delete(oldest);
          for (int i = ArchiveCount - 1; i >= 1; i--) {
            string previous = path + "." + i;
            if (File.Exists(previous)) File.Move(previous, path + "." + (i + 1));
          }
          File.Move(path, path + ".1");
        }
        using (var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
          file.Write(entry, 0, entry.Length);
      }
    }
  }
}
