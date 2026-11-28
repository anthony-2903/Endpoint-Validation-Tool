using System;
using System.IO;

namespace EndpointReadinessScanner {
  internal static class PdfReportOpener {
    internal static string Open(string reportPath) {
      DesktopLauncher.Open(reportPath);
      return "lector de la sesión de escritorio sin elevación";
    }
  }
}
