using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using EndpointReadinessScanner;

static class WorkflowTests {
  sealed class PreviewForm : ScannerForm { protected override void OnLoad(EventArgs e) {} }
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  static List<ScanResult> Sample() {
    return ScanWorkflow.ControlNames.Select((name, i) => new ScanResult { Name = name, Critical = true,
      Status = i == 1 ? "FALLA" : i == 5 ? "ADVERTENCIA" : i == 6 ? "NO EVALUADO" : "OK",
      EvaluatedAt = "2026-09-30 10:15:00", Expected = "Requisito según baseline corporativo.",
      Detected = "Información detectada durante la revisión del equipo.", Problem = i == 1 ? "Cifrado desactivado en C:." : "",
      Action = i == 1 ? "Active BitLocker y revalide el control." : "" }).ToList();
  }
  internal static int Run() {
    total = 0;
    var results = Sample();
    var original = results.ToArray();
    var calls = new int[7];
    var progress = new List<int>();
    var checks = Enumerable.Range(0, 7).Select(i => (Func<ScanResult>)(() => {
      calls[i]++; return new ScanResult { Name = ScanWorkflow.ControlNames[i], Critical = true, Status = "OK" };
    })).ToArray();
    Assert(!ScanWorkflow.IsReady(results), "Pending critical checks prevent readiness");
    int count = ScanWorkflow.RevalidateAsync(results, checks, (i, done, all) => { progress.Add(i); Assert(all == 3 && done == progress.Count, "Partial progress uses pending count"); }).GetAwaiter().GetResult();
    Assert(count == 3 && calls.SequenceEqual(new[] {0,1,0,0,0,1,1}), "Only failure warning and unevaluated checks execute");
    Assert(progress.SequenceEqual(new[] {1,5,6}), "Pending results preserve original order");
    Assert(new[] {0,2,3,4}.All(i => Object.ReferenceEquals(results[i], original[i]) && results[i].EvaluatedAt == original[i].EvaluatedAt), "OK results and original timestamps are preserved");
    Assert(new[] {1,5,6}.All(i => results[i].EvaluatedAt != null && results[i].EvaluatedAt != original[i].EvaluatedAt), "Revalidated checks receive new timestamps");
    Assert(ScanWorkflow.IsReady(results), "Merged results can become ready");
    results[0].Critical = false; results[0].Status = "NO EVALUADO";
    Assert(!ScanWorkflow.IsReady(results), "Unevaluated controls cannot approve delivery even if optional");
    results[0].Status = "OK"; results[0].Critical = true;
    var invalid = ScanWorkflow.EvaluateAsync(0, () => new ScanResult { Name = ScanWorkflow.ControlNames[0], Status = "APPROVED" }).GetAwaiter().GetResult();
    Assert(invalid.Status == "NO EVALUADO", "Unknown status is an unevaluated result");

    Assert(ScanWorkflow.RevalidateAsync(results, checks, null).GetAwaiter().GetResult() == 0 && calls.Sum() == 3, "All OK results execute no checks");
    results = Sample();
    checks[1] = () => { throw new IOException("Test API unavailable"); };
    ScanWorkflow.RevalidateAsync(results, checks, null).GetAwaiter().GetResult();
    Assert(results[1].Status == "NO EVALUADO" && results[1].Problem.Contains("API unavailable") && results[6].Status == "OK", "A failing API remains pending while subsequent checks finish");
    checks[1] = () => new ScanResult { Name = "Wrong control", Status = "OK" };
    Assert(ScanWorkflow.EvaluateAsync(1, checks[1]).GetAwaiter().GetResult().Status == "NO EVALUADO", "Wrong control result cannot pass");
    checks[1] = () => null;
    Assert(ScanWorkflow.EvaluateAsync(1, checks[1]).GetAwaiter().GetResult().Status == "NO EVALUADO", "Null check result cannot pass");
    Assert(!ScanWorkflow.IsReady(results.Take(6).ToList()), "Incomplete scan cannot be ready");
    bool rejected = false;
    try { ScanWorkflow.PendingIndices(results.Take(6).ToList()); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Partial revalidation requires a completed full scan");
    var d = new Device { Hostname = "EQUIPO-PRUEBA", Serial = "DEMO-001" };
    ScanWorkflow.ValidateRevalidationContext("baseline", "baseline", d, d);
    rejected = false;
    try { ScanWorkflow.ValidateRevalidationContext("old", "new", d, d); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Changed baseline requires full scan");
    rejected = false;
    try { ScanWorkflow.ValidateRevalidationContext("same", "same", d, new Device { Hostname = d.Hostname, Serial = "other" }); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Different device requires full scan");
    TestEvidenceAndButtons();
    return total;
  }
  static object Field(ScannerForm form, string name) { return typeof(ScannerForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form); }
  static void Set(ScannerForm form, string name, object value) { typeof(ScannerForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, value); }
  static void Call(ScannerForm form, string name) { typeof(ScannerForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null); }
  static void TestEvidenceAndButtons() {
    string folder = Path.Combine(Path.GetTempPath(), "EndpointEvidenceTest_" + Guid.NewGuid().ToString("N"));
    try {
      using (var form = new ScannerForm()) {
        var sound = (Button)Field(form, "soundToggle");
        var announcer = (ScanVoiceAnnouncer)Field(form, "voice");
        Call(form, "ToggleSound");
        Assert(announcer.Muted && sound.AccessibleName == "Activar sonido" && sound.Enabled, "Sound button mutes and remains available independently of scanning");
        Call(form, "ToggleSound");
        Assert(!announcer.Muted && sound.AccessibleName == "Silenciar sonido", "Sound button can enable the next announcement again");
        var volume = (TrackBar)Field(form, "soundLevel");
        volume.Value = 35;
        Assert(announcer.Volume == 35 && !announcer.Muted, "Volume slider controls announcement volume");
        volume.Value = 0;
        Assert(announcer.Volume == 0 && sound.AccessibleName == "Activar sonido", "Zero volume shows the muted icon");
        Call(form, "ToggleSound");
        Assert(announcer.Volume == 35 && volume.Value == 35 && !announcer.Muted, "Unmuting restores the last nonzero volume");
        bool identityRequired = false;
        try { Call(form, "CreateEvidence"); } catch (TargetInvocationException e) { identityRequired = e.InnerException is InvalidOperationException; }
        Assert(identityRequired && Field(form, "evidenceFolder") == null, "Evidence without operator identity is rejected before creating files");
        Set(form, "scanOperator", OperatorAuthTests.SampleIdentity());
        Set(form, "scanId", "33333333-3333-4333-8333-333333333333");
        Set(form, "storageRoot", folder);
        Set(form, "device", new Device { Hostname = "EQUIPO-PRUEBA", Serial = "DEMO-001", Build = "26100" });
        Set(form, "baseline", new JavaScriptSerializer().Deserialize<Baseline>(Encoding.UTF8.GetString(SecurityPolicy.EmbeddedBaseline()).TrimStart('\ufeff')));
        Set(form, "started", new DateTime(2026,9,30,10,15,0));
        var results = (List<ScanResult>)Field(form, "results"); results.AddRange(Sample());
        Call(form, "UpdateActionButtons");
        Assert(!((Button)Field(form, "scan")).Enabled, "Scanner cannot start without an authenticated operator session");
        Assert(!((Button)Field(form, "revalidate")).Enabled && !((Button)Field(form, "openPdf")).Enabled, "New session has no valid evidence");
        Set(form, "completeScan", true); Call(form, "CreateEvidence"); Call(form, "UpdateActionButtons");
        string first = (string)Field(form, "evidenceFolder"); string pdf = Path.Combine(first, "Reporte.pdf");
        Assert(File.Exists(pdf) && File.Exists(Path.Combine(first, "Integrity.json")), "Evidence includes PDF and integrity manifest");
        string originalJson = File.ReadAllText(Path.Combine(first, "Resultado.json"));
        File.WriteAllText(Path.Combine(first, "Documento-del-usuario.txt"), "DO NOT DELETE");
        DesktopLauncher.ValidateTarget(pdf);
        bool rejected = false; try { DesktopLauncher.ValidateTarget(Path.Combine(first, "Resultado.json")); } catch (InvalidOperationException) { rejected = true; }
        Assert(rejected, "Desktop opener rejects executable and non-PDF targets");
        results.ForEach(r => { r.Status = "OK"; r.EvaluatedAt = "2026-10-04 10:30:00"; });
        Set(form, "revalidations", 1); Set(form, "evidenceFolder", null); Call(form, "CreateEvidence"); Call(form, "UpdateActionButtons");
        string second = (string)Field(form, "evidenceFolder");
        Assert(first != second && File.Exists(pdf), "A new validation keeps prior evidence");
        Assert(File.ReadAllText(Path.Combine(first, "Resultado.json")) == originalJson && File.ReadAllText(Path.Combine(first, "Documento-del-usuario.txt")) == "DO NOT DELETE", "Earlier reports and user files remain unchanged");
        var json = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(second, "Resultado.json")));
        Assert((string)json["FinalResult"] == "APTO PARA ENTREGA" && ((string)json["BaselineSHA256"]).Length == 64, "Reports include verdict and approved baseline identity");
        var execution = (Dictionary<string,object>)json["Execution"];
        Assert(((string)execution["StartedAtUtc"]).EndsWith("Z") && ((string)execution["CompletedAtUtc"]).EndsWith("Z") && (string)execution["ClockSource"] == "EndpointLocalClock", "Evidence timestamps identify UTC and the untrusted endpoint clock");
        var reviewer = (Dictionary<string,object>)json["Operator"];
        Assert((string)reviewer["Email"] == "operador@example.test" && (string)json["ScanId"] == "33333333-3333-4333-8333-333333333333", "Evidence binds authenticated operator to the scan ID");
        string pdfContent = Encoding.GetEncoding(1252).GetString(File.ReadAllBytes(Path.Combine(second, "Reporte.pdf")));
        Assert(pdfContent.Contains("operador@example.test") && pdfContent.Contains("33333333-3333-4333-8333-333333333333") && !pdfContent.Contains("private-access-token"), "PDF identifies reviewer and scan without authentication tokens");
        var integrity = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(second, "Integrity.json")));
        var hashes = (Dictionary<string,object>)integrity["Files"];
        Assert((string)hashes["Reporte.pdf"] == SecurityPolicy.Hash(File.ReadAllBytes(Path.Combine(second, "Reporte.pdf"))), "Manifest matches the PDF bytes");
        Assert(EvidenceStore.IsCompleteRun(second), "Scanner publishes only a complete verified run with its completion marker");
        Set(form, "evidenceFolder", first);
        using (var previousLocked = new FileStream(pdf, FileMode.Open, FileAccess.Read, FileShare.None)) {
          Call(form, "CreateEvidence");
          Assert((string)Field(form, "evidenceFolder") != first && EvidenceStore.IsCompleteRun((string)Field(form, "evidenceFolder")), "Retrying evidence generation never overwrites a locked historical report");
        }
        Assert(!((Button)Field(form, "revalidate")).Enabled, "All-OK session disables unnecessary partial scan");
        Set(form, "isScanning", true); Call(form, "UpdateActionButtons");
        Assert(new[] {"scan","revalidate","openPdf","evidence","copySummary"}.All(name => !((Button)Field(form,name)).Enabled), "Actions are disabled while scanning");
        Set(form, "isScanning", false); Set(form, "evidenceReady", false); Call(form, "UpdateActionButtons");
        Assert(!((Button)Field(form,"openPdf")).Enabled && !((Button)Field(form,"evidence")).Enabled, "Failed evidence cannot expose an earlier report as current");
      }
    } finally {
      if (!Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) throw new Exception("Invalid temporary cleanup path");
      if (Directory.Exists(folder)) Directory.Delete(folder,true);
    }
  }
  static Device PreviewDevice() {
    return new Device { Hostname = "EQUIPO-PRUEBA", Serial = "DEMO-001", Manufacturer = "Fabricante de prueba",
      Model = "Portátil corporativo", SystemType = "x64", User = "usuario.demo", Domain = "CORPORATIVO",
      Windows = "Windows 11 Enterprise", Version = "24H2", Build = "26100", UBR = 5000 };
  }
  internal static void RenderPreview(string path) {
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var d = PreviewDevice();
    var results = Sample();
    PdfReportWriter.Save(path, d, results, SecurityPolicy.Version, SecurityPolicy.Version, new DateTime(2026,9,30,10,15,0), new DateTime(2026,9,30,10,30,0), 1, OperatorAuthTests.SampleIdentity(), "33333333-3333-4333-8333-333333333333");
    results[3].Detected = string.Join("\n", Enumerable.Range(1, 110).Select(i => "Aplicación " + i + ": versión verificada; detección e información técnica de prueba."));
    results[3].Action = new string('W', 600) + " FIN-DETALLE-LARGO";
    PdfReportWriter.Save(Path.Combine(Path.GetDirectoryName(path), "Reporte-largo.pdf"), d, results, SecurityPolicy.Version, SecurityPolicy.Version, DateTime.Now, DateTime.Now, 1, OperatorAuthTests.SampleIdentity(), "33333333-3333-4333-8333-333333333333");
    Console.WriteLine("PDF preview: " + path);
    RenderInterfacePreview(Path.GetDirectoryName(path));
  }
  internal static void RenderOperatorReport(string path, OperatorIdentity identity) {
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    PdfReportWriter.Save(path, PreviewDevice(), Sample(), SecurityPolicy.Version, SecurityPolicy.Version,
      DateTime.Now, DateTime.Now, 0, identity, Guid.NewGuid().ToString());
    Console.WriteLine("PASS: Sample PDF generated with the real verified operator profile; equipment and results are simulated.");
  }
  internal static void RenderInterfacePreview(string folder) {
    Directory.CreateDirectory(folder);
    OperatorAuthTests.Preview(folder);
    using (var form = new PreviewForm()) {
      form.ShowInTaskbar = false;
      form.StartPosition = FormStartPosition.Manual;
      form.Location = new Point(-20000, -20000);
      form.Opacity = 0;
      form.Show();
      Application.DoEvents();
      Set(form, "device", PreviewDevice());
      var rows = (List<ScanResult>)Field(form, "results"); rows.AddRange(Sample());
      rows[5].Detected = "1 actualización pendiente en el catálogo local\r\n1. Actualización de seguridad de prueba para Windows 11 | KB5000001 | pendiente de descarga/instalación";
      rows[6].Detected = "Interfaz de prueba | Acceso denegado (5): permisos de ubicación | SSID: No disponible | Seguridad: No disponible";
      rows[6].Problem = "Windows denegó la consulta Wi-Fi; no se puede aprobar sin verificar la conexión.";
      rows[6].Action = "Abra Revisar permisos de ubicación y compruebe el acceso de aplicaciones de escritorio. Si está administrado por la organización, consulte al administrador; después revalide.";
      Set(form,"selectedIndex",1);
      Call(form,"DisplayDevice"); Call(form,"Bind"); Call(form,"ShowDetails");
      foreach (var size in new[] { new Size(1100,780), new Size(1920,1080), new Size(3840,2160), new Size(880,620), new Size(1100,780) }) {
        form.Size = size;
        typeof(Form).GetMethod("OnShown", BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[] { EventArgs.Empty });
        Application.DoEvents();
        using (var bitmap = new Bitmap(form.Width, form.Height)) {
          form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
          bitmap.Save(Path.Combine(folder, "Interfaz-" + size.Width + ".png"));
        }
        var header = (Control)Field(form, "header");
        using (var bitmap = new Bitmap(header.Width, header.Height)) {
          header.DrawToBitmap(bitmap, header.ClientRectangle);
          bitmap.Save(Path.Combine(folder, "Cabecera-" + size.Width + ".png"));
        }
      }
      foreach (int index in new[] { 5, 6 }) {
        Set(form,"selectedIndex", index); Call(form,"ShowDetails"); Application.DoEvents();
        using (var bitmap = new Bitmap(form.Width, form.Height)) {
          form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
          bitmap.Save(Path.Combine(folder, index == 5 ? "Detalle-Windows-Update.png" : "Detalle-Wifi-Permisos.png"));
        }
        if (index == 6) {
          var dossier = (ControlDetailsView)Field(form,"details");
          var scroll = (Panel)typeof(ControlDetailsView).GetField("content", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(dossier);
          scroll.AutoScrollPosition = new Point(0, 10000); Application.DoEvents();
          using (var bitmap = new Bitmap(dossier.Width, dossier.Height)) {
            dossier.DrawToBitmap(bitmap, dossier.ClientRectangle);
            bitmap.Save(Path.Combine(folder, "Wifi-Boton-Permisos.png"));
          }
        }
      }
    }
    Console.WriteLine("UI preview: " + folder);
  }
}
