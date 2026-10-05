using System;
using System.Security.Principal;

namespace EndpointReadinessScanner {
  internal static class StartupAccess {
    internal static string GetDenialReason() {
      return GetDenialReason(delegate {
        using (var identity = WindowsIdentity.GetCurrent()) {
          return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
      });
    }

    internal static string GetDenialReason(Func<bool> hasAdministratorPrivileges) {
      try {
        if (hasAdministratorPrivileges()) return null;
      } catch {
        return "No se pudieron verificar los permisos de administrador. Acceso bloqueado. No se iniciará el escaneo.";
      }
      return "Endpoint Readiness Scanner requiere permisos de administrador. Abra el ejecutable con Ejecutar como administrador y autorice la solicitud de Windows. No se iniciará el escaneo.";
    }
  }
}
