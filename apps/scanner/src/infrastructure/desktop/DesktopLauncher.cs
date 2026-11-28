using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace EndpointReadinessScanner {
  // Delegate opening local files to the existing, unelevated desktop shell.
  // Never fall back to launching a reader or Explorer from the elevated scanner.
  internal static class DesktopLauncher {
    internal const string LocationSettingsUri = "ms-settings:privacy-location";
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", ExactSpelling = true)]
    static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(IntPtr token, int kind, out int elevation, int length, out int returned);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", ExactSpelling = true)]
    static extern bool CloseHandle(IntPtr handle);

    internal static void ValidateTarget(string target) {
      if (string.IsNullOrWhiteSpace(target) || (!Directory.Exists(target) && !File.Exists(target)))
        throw new FileNotFoundException("La evidencia ya no existe.", target);
      EvidenceStore.RejectLinks(Path.GetFullPath(target));
      if (!Directory.Exists(target) && !string.Equals(Path.GetExtension(target), ".pdf", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Solo se permite abrir la carpeta de evidencia o un PDF.");
    }
    static void VerifyDesktop(int window) {
      uint id; GetWindowThreadProcessId(new IntPtr(window), out id);
      if (id == 0) throw new InvalidOperationException("No se pudo identificar la sesión de escritorio.");
      using (var process = Process.GetProcessById((int)id)) {
        IntPtr token;
        if (!OpenProcessToken(process.Handle, 8, out token)) throw new InvalidOperationException("No se pudo verificar el escritorio.");
        try {
          int elevation, returned;
          if (!GetTokenInformation(token, 20, out elevation, 4, out returned) || elevation != 0)
            throw new InvalidOperationException("El escritorio debe ejecutarse sin elevación para abrir evidencia.");
        } finally { CloseHandle(token); }
      }
    }
    internal static void Open(string target) {
      ValidateTarget(target);
      LaunchThroughDesktop(Path.GetFullPath(target));
    }
    internal static void OpenLocationSettings() { LaunchThroughDesktop(LocationSettingsUri); }
    static void LaunchThroughDesktop(string target) {
      object shell = null, windows = null, browser = null, document = null, application = null;
      try {
        shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        windows = ((dynamic)shell).Windows();
        object location = 0, root = 0; int window;
        browser = ((dynamic)windows).FindWindowSW(ref location, ref root, 8, out window, 1);
        if (browser == null) throw new InvalidOperationException("No hay una sesión de escritorio disponible.");
        VerifyDesktop(window);
        document = ((dynamic)browser).Document;
        application = ((dynamic)document).Application;
        ((dynamic)application).ShellExecute(target, "", "", "open", 1);
      } catch (Exception e) {
        throw new InvalidOperationException("No se pudo abrir mediante el escritorio sin elevación. Abra manualmente: " + target, e);
      } finally {
        foreach (object value in new[] { application, document, browser, windows, shell })
          if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
      }
    }
  }
}
