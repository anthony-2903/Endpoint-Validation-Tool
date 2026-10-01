using System;
using System.Collections.Generic;
using System.IO;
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
        Set(form, "root", folder);
        Set(form, "device", new Device { Hostname = "EQUIPO-PRUEBA", Serial = "DEMO-001", Build = "26100" });
        Set(form, "baseline", new Baseline { BaselineVersion = "1.5.1" });
        Set(form, "started", new DateTime(2026,9,30,10,15,0));
        var results = (List<ScanResult>)Field(form, "results");
        results.AddRange(Sample());
        Call(form, "UpdateActionButtons");
        Assert(!((Button)Field(form, "revalidate")).Enabled && !((Button)Field(form, "openPdf")).Enabled, "New session disables revalidation and PDF until full scan completes");
        Set(form, "completeScan", true);
        Call(form, "CreateEvidence");
        Call(form, "UpdateActionButtons");
        string evidence = (string)Field(form, "evidenceFolder");
        Assert(File.Exists(Path.Combine(evidence, "Reporte.pdf")) && ((Button)Field(form, "openPdf")).Enabled, "Completed evidence includes automatic PDF and enables open button");
        string pdf = Path.Combine(evidence, "Reporte.pdf");
        var launch = PdfReportOpener.CreateStartInfo(pdf, @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe");
        Assert(launch.FileName.EndsWith("msedge.exe") && launch.Arguments.StartsWith("--new-window \"file:///") && launch.Arguments.Contains("Reporte.pdf"), "PDF opens directly in Edge with a quoted local file URI");
        Assert(PdfReportOpener.CreateStartInfo(pdf, null).FileName == Path.GetFullPath(pdf), "Default reader is available when Edge is absent");
        bool missingRejected = false;
        try { PdfReportOpener.CreateStartInfo(Path.Combine(folder, "missing.pdf"), null); } catch (FileNotFoundException) { missingRejected = true; }
        Assert(missingRejected, "Missing PDF produces explicit error rather than silently doing nothing");
        string specialPdf = Path.Combine(folder, "Reporte #1 español.pdf"); File.Copy(pdf, specialPdf);
        Assert(PdfReportOpener.CreateStartInfo(specialPdf, "msedge.exe").Arguments.Contains("%23") && PdfReportOpener.CreateStartInfo(specialPdf,"msedge.exe").Arguments.Contains("%20"), "Spaces and hash signs in PDF paths are URI escaped");
        string preview = PdfReportOpener.CreatePreviewCopy(pdf);
        Assert(Path.GetDirectoryName(preview) != Path.GetDirectoryName(pdf) && File.ReadAllBytes(preview).SequenceEqual(File.ReadAllBytes(pdf)), "PDF reader receives an identical temporary copy outside evidence");
        using (var opened = new FileStream(preview, FileMode.Open, FileAccess.Read, FileShare.Read)) {
          File.WriteAllBytes(pdf, File.ReadAllBytes(specialPdf));
          File.Delete(pdf);
          Assert(!File.Exists(pdf) && opened.Length > 0, "Open preview does not prevent overwriting or deleting evidence PDF");
          File.Copy(specialPdf, pdf);
          string secondPreview = PdfReportOpener.CreatePreviewCopy(pdf);
          Assert(File.Exists(secondPreview) && secondPreview != preview, "Locked preview does not block opening a newer report");
          File.Delete(secondPreview);
        }
        File.Delete(preview);
        Assert(((Button)Field(form, "revalidate")).Enabled, "Completed scan with pending controls enables revalidation");
        results.ForEach(r => { r.Status = "OK"; r.EvaluatedAt = "2026-09-30 10:30:00"; });
        Set(form, "revalidations", 1);
        Call(form, "CreateEvidence");
        Call(form, "UpdateActionButtons");
        Assert(evidence == (string)Field(form, "evidenceFolder") && Directory.GetFiles(Path.Combine(folder, "Evidence"), "Reporte.pdf", SearchOption.AllDirectories).Length == 1, "Partial validation overwrites current evidence without creating history");
        var json = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(evidence, "Resultado.json")));
        Assert((string)json["FinalResult"] == "APTO PARA ENTREGA" && File.ReadAllText(Path.Combine(evidence, "Resumen.txt")).Contains("APTO PARA ENTREGA"), "Updated JSON and text evidence use merged verdict");
        Assert(((Dictionary<string,object>)json["Execution"])["Revalidations"].ToString() == "1", "Evidence records revalidation count");
        Assert(!((Button)Field(form, "revalidate")).Enabled, "All OK scan disables unnecessary revalidation");
        Set(form, "isScanning", true); Call(form, "UpdateActionButtons");
        Assert(new[] {"scan","revalidate","openPdf","evidence","copySummary"}.All(name => !((Button)Field(form,name)).Enabled), "Concurrent scan and stale evidence actions disabled during validation");
        Set(form, "isScanning", false); Set(form, "evidenceReady", false); Call(form, "UpdateActionButtons");
        Assert(!((Button)Field(form,"openPdf")).Enabled && !((Button)Field(form,"evidence")).Enabled, "Failed evidence update does not expose previous PDF");
        Call(form, "ClearPreviousEvidence");
        Assert(Directory.GetFiles(Path.Combine(folder,"Evidence"), "*", SearchOption.AllDirectories).Length == 0, "New full scan removes previous temporary evidence");
        string legacyFolder = Path.Combine(folder,"Evidence","legacy"); Directory.CreateDirectory(legacyFolder);
        string legacyPdf = Path.Combine(legacyFolder,"Reporte.pdf"); File.WriteAllText(legacyPdf,"locked legacy report");
        File.WriteAllText(Path.Combine(legacyFolder,"Resumen.txt"), "old evidence");
        using (var opened = new FileStream(legacyPdf, FileMode.Open, FileAccess.Read, FileShare.Read)) {
          Call(form,"ClearPreviousEvidence");
          Assert(File.Exists(legacyPdf) && !File.Exists(Path.Combine(legacyFolder,"Resumen.txt")) && Field(form,"evidenceFolder") == null, "Legacy locked PDF does not abort full scan cleanup");
          Call(form,"CreateEvidence");
          Assert((string)Field(form,"evidenceFolder") != legacyFolder && File.Exists((string)Field(form,"pdfPath")), "New scan can generate evidence while legacy PDF remains open");
        }
        Call(form,"ClearPreviousEvidence");
        Assert(!Directory.Exists(legacyFolder) && Directory.GetFiles(Path.Combine(folder,"Evidence"), "*", SearchOption.AllDirectories).Length == 0, "Next scan removes legacy report once reader releases it");
      }
    } finally { if (Directory.Exists(folder)) Directory.Delete(folder,true); }
  }
  internal static void RenderPreview(string path) {
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var d = new Device { Hostname = "EQUIPO-PRUEBA", Serial = "DEMO-001", Manufacturer = "Fabricante de prueba",
      Model = "Portátil corporativo", SystemType = "x64", User = "usuario.demo", Domain = "CORPORATIVO",
      Windows = "Windows 11 Enterprise", Version = "24H2", Build = "26100", UBR = 5000 };
    var results = Sample();
    PdfReportWriter.Save(path, d, results, "1.5.1", "1.5.1", new DateTime(2026,9,30,10,15,0), new DateTime(2026,9,30,10,30,0), 1);
    results[3].Detected = string.Join("\n", Enumerable.Range(1, 110).Select(i => "Aplicación " + i + ": versión verificada; detección e información técnica de prueba."));
    results[3].Action = new string('W', 600) + " FIN-DETALLE-LARGO";
    PdfReportWriter.Save(Path.Combine(Path.GetDirectoryName(path), "Reporte-largo.pdf"), d, results, "1.5.1", "1.5.1", DateTime.Now, DateTime.Now, 1);
    Console.WriteLine("PDF preview: " + path);
    using (var form = new PreviewForm()) {
      form.ShowInTaskbar = false;
      form.StartPosition = FormStartPosition.Manual;
      form.Location = new Point(-20000, -20000);
      form.Opacity = 0;
      form.Show();
      Application.DoEvents();
      Set(form, "device", d);
      var rows = (List<ScanResult>)Field(form, "results"); rows.AddRange(Sample());
      Set(form,"selectedIndex",1);
      Call(form,"DisplayDevice"); Call(form,"Bind"); Call(form,"ShowDetails");
      foreach (var size in new[] { new Size(1100,780), new Size(880,620) }) {
        form.Size = size;
        typeof(Form).GetMethod("OnShown", BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[] { EventArgs.Empty });
        using (var bitmap = new Bitmap(form.Width, form.Height)) {
          form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
          bitmap.Save(Path.Combine(Path.GetDirectoryName(path), "Interfaz-" + size.Width + ".png"));
        }
      }
    }
  }
}
