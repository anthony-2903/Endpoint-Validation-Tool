using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace EndpointReadinessScanner {
  internal static class PdfReportOpener {
    internal static ProcessStartInfo CreateStartInfo(string reportPath, string edgePath) {
      if (string.IsNullOrWhiteSpace(reportPath) || !File.Exists(reportPath))
        throw new FileNotFoundException("El reporte PDF ya no existe. Inicie un nuevo escaneo para generarlo.", reportPath);
      string fullPath = Path.GetFullPath(reportPath);
      if (!string.IsNullOrWhiteSpace(edgePath))
        return new ProcessStartInfo(edgePath, "--new-window \"" + new Uri(fullPath).AbsoluteUri + "\"") { UseShellExecute = true };
      return new ProcessStartInfo(fullPath) { UseShellExecute = true, Verb = "open" };
    }

    internal static string FindEdge() {
      const string appKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe";
      foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine }) {
        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 }) {
          try {
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            using (var key = root.OpenSubKey(appKey)) {
              string candidate = key == null ? null : key.GetValue(null) as string;
              if (!string.IsNullOrWhiteSpace(candidate)) {
                candidate = candidate.Trim('"');
                if (File.Exists(candidate)) return candidate;
              }
            }
          } catch (Exception) { /* Continue with standard installation locations. */ }
        }
      }
      foreach (string folder in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }) {
        if (string.IsNullOrWhiteSpace(folder)) continue;
        string candidate = Path.Combine(folder, @"Microsoft\Edge\Application\msedge.exe");
        if (File.Exists(candidate)) return candidate;
      }
      return null;
    }

    internal static string Open(string reportPath) {
      string preview = CreatePreviewCopy(reportPath);
      string edge = FindEdge();
      try {
        Process.Start(CreateStartInfo(preview, edge));
        return edge == null ? "lector predeterminado" : "Microsoft Edge";
      } catch (System.ComponentModel.Win32Exception) {
        if (edge == null) throw;
        Process.Start(CreateStartInfo(preview, null));
        return "lector predeterminado (respaldo)";
      }
    }

    internal static string CreatePreviewCopy(string reportPath) {
      // Readers can hold PDFs open without sharing deletion or writes. Keep those locks outside Evidence.
      CreateStartInfo(reportPath, null);
      string folder = Path.Combine(Path.GetTempPath(), "EndpointReadinessScanner", "PdfPreview");
      Directory.CreateDirectory(folder);
      foreach (string old in Directory.GetFiles(folder, "Reporte-*.pdf")) {
        try { File.Delete(old); } catch (IOException) {} catch (UnauthorizedAccessException) {}
      }
      string preview = Path.Combine(folder, "Reporte-" + Guid.NewGuid().ToString("N") + ".pdf");
      File.Copy(reportPath, preview);
      return preview;
    }
  }
}
