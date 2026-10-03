using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EndpointReadinessScanner {
  internal static class ScanWorkflow {
    internal static readonly string[] ControlNames = { "Administradores locales", "BitLocker", "Agentes de seguridad",
      "Software base", "Windows / KB", "Windows Update", "Wi-Fi corporativa" };

    internal static bool IsComplete(IList<ScanResult> results) {
      return results != null && results.Count == ControlNames.Length &&
        results.Select((r, i) => r != null && r.Name == ControlNames[i]).All(value => value);
    }

    internal static List<int> PendingIndices(IList<ScanResult> results) {
      if (!IsComplete(results)) throw new InvalidOperationException("Primero ejecute un escaneo completo de los siete controles.");
      return Enumerable.Range(0, results.Count).Where(i => results[i].Status != "OK").ToList();
    }

    internal static bool IsReady(IList<ScanResult> results) {
      return IsComplete(results) && results.All(r => !r.Critical || r.Status == "OK");
    }

    internal static void ValidateRevalidationContext(string scannedBaseline, string currentBaseline, Device original, Device current) {
      if (scannedBaseline != currentBaseline)
        throw new InvalidOperationException("Baseline.json cambió desde el escaneo anterior. Inicie un escaneo completo para aplicar los nuevos requisitos a todos los controles.");
      if (original == null || current == null || !string.Equals(original.Hostname, current.Hostname, StringComparison.OrdinalIgnoreCase) ||
          !string.Equals(original.Serial, current.Serial, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("El equipo no coincide con el escaneo anterior. Inicie un escaneo completo.");
    }

    internal static async Task<ScanResult> EvaluateAsync(int index, Func<ScanResult> check) {
      ScanResult result;
      try {
        result = await Task.Run(check);
        if (result == null || result.Name != ControlNames[index]) throw new InvalidOperationException("El control devolvió un resultado inválido.");
      } catch (Exception e) {
        result = new ScanResult { Name = ControlNames[index], Critical = true, Status = "NO EVALUADO",
          Expected = "Consultar el control según el baseline.", Detected = "No disponible.", Problem = e.Message,
          Action = "Revise el error y revalide el control." };
      }
      result.EvaluatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
      return result;
    }

    internal static async Task<int> RevalidateAsync(IList<ScanResult> results, IList<Func<ScanResult>> checks, Action<int, int, int> progress) {
      var pending = PendingIndices(results);
      if (checks == null || checks.Count != ControlNames.Length) throw new ArgumentException("Lista de controles incompleta.");
      for (int i = 0; i < pending.Count; i++) {
        int index = pending[i];
        results[index] = await EvaluateAsync(index, checks[index]);
        if (progress != null) progress(index, i + 1, pending.Count);
      }
      return pending.Count;
    }
  }
}
