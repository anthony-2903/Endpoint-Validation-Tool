using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EndpointReadinessScanner {
  internal sealed class PendingUpdateInfo {
    internal string Title;
    internal readonly List<string> KBs = new List<string>();
    internal bool? Downloaded;
    internal string Error;
  }
  internal static class WindowsUpdateDetails {
    internal static string CountText(int count) { return count == 1 ? "1 actualización pendiente" : count + " actualizaciones pendientes"; }
    internal static string Describe(PendingUpdateInfo update, int index) {
      string title = string.IsNullOrWhiteSpace(update.Title) ? "Nombre no disponible" : update.Title.Trim();
      var kbs = update.KBs.Where(kb => kb != null && Regex.IsMatch(kb, @"^(?:KB)?\d+$", RegexOptions.IgnoreCase))
        .Select(kb => kb.StartsWith("KB", StringComparison.OrdinalIgnoreCase) ? kb.ToUpperInvariant() : "KB" + kb).Distinct().ToList();
      string download = update.Downloaded.HasValue ? (update.Downloaded.Value ? "descargada, pendiente de instalación" : "pendiente de descarga/instalación") : "descarga no verificada";
      return index + ". " + title + " | " + (kbs.Count == 0 ? "KB no informada" : string.Join(", ", kbs)) + " | " + download + (update.Error == null ? "" : " | " + update.Error);
    }
    internal static string List(IList<PendingUpdateInfo> updates) {
      return string.Join("\r\n", updates.Select((update, index) => Describe(update, index + 1)));
    }
  }
}
