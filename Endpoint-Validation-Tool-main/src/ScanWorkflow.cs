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

    static readonly List<Task> lingering = new List<Task>();
    internal static void EnsureIdle() {
      lock (lingering) {
        lingering.RemoveAll(task => task.IsCompleted);
        if (lingering.Count != 0) throw new InvalidOperationException("Una consulta anterior sigue terminando. Espere antes de iniciar otro escaneo.");
      }
    }
    static void ObserveFault(Task task) { task.ContinueWith(done => { var observed = done.Exception; }, TaskContinuationOptions.OnlyOnFaulted); }
    internal static async Task<ScanResult> EvaluateAsync(int index, Func<ScanResult> check, int timeoutSeconds = 60) {
      ScanResult result;
      try {
        var task = Task.Run(check);
        if (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))) != task) {
          lock (lingering) lingering.Add(task);
          ObserveFault(task);
          throw new TimeoutException("La consulta excedió " + timeoutSeconds + " segundos. El control no puede aprobarse.");
        }
        result = await task;
        if (result == null || result.Name != ControlNames[index]) throw new InvalidOperationException("El control devolvió un resultado inválido.");
      } catch (Exception e) {
        result = new ScanResult { Name = ControlNames[index], Critical = true, Status = "NO EVALUADO",
          Expected = "Consultar el control según el baseline.", Detected = "No disponible.", Problem = e.Message,
          Action = "Revise el error y revalide el control." };
      }
      result.EvaluatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
      return result;
    }

    internal static async Task<int> RevalidateAsync(IList<ScanResult> results, IList<Func<ScanResult>> checks, Action<int, int, int> progress, int timeoutSeconds = 60) {
      var pending = PendingIndices(results);
      if (checks == null || checks.Count != ControlNames.Length) throw new ArgumentException("Lista de controles incompleta.");
      for (int i = 0; i < pending.Count; i++) {
        int index = pending[i];
        results[index] = await EvaluateAsync(index, checks[index], timeoutSeconds);
        if (progress != null) progress(index, i + 1, pending.Count);
      }
      return pending.Count;
    }
    internal static async Task<int> RevalidateForDeliveryAsync(IList<ScanResult> results, IList<Func<ScanResult>> checks,
      Action<int, int, int> progress, int timeoutSeconds = 60) {
      int count = await RevalidateAsync(results, checks, progress, timeoutSeconds);
      if (!IsReady(results)) return count;
      for (int i = 0; i < ControlNames.Length; i++) {
        results[i] = await EvaluateAsync(i, checks[i], timeoutSeconds);
        if (progress != null) progress(i, i + 1, ControlNames.Length);
      }
      return count + ControlNames.Length;
    }
  }
}
