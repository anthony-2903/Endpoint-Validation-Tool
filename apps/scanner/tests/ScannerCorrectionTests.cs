using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EndpointReadinessScanner;

static class ScannerCorrectionTests {
  static int total;
  static void Assert(bool value, string name) { total++; if (!value) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
  internal static int Run() {
    total = 0;
    TestEdition(); TestSoftware(); TestTimeouts(); TestPublication();
    return total;
  }
  static void TestEdition() {
    var rule = new WindowsRule { Edition = "Pro", MinimumBuild = "26100" };
    var device = new Device { Windows = "Windows 11 Pro Education", EditionId = "ProfessionalEducation", Build = "26100", UBR = 1 };
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "FALLA", "Pro Education cannot satisfy the exact Pro edition policy");
    device.EditionId = "Professional"; device.Windows = "Windows 11 Pro";
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "OK", "Pro alias matches the exact Professional EditionID");
    device.EditionId = null;
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "NO EVALUADO", "DisplayName alone cannot approve an exact Windows edition");
    device.EditionId = "ProfessionalN";
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "FALLA", "Professional N does not silently satisfy Professional");
    rule.Edition = "Pro N";
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "OK", "Explicit Pro N alias matches ProfessionalN");
    device.UBR = -1;
    Assert(SecurityPolicy.EvaluateWindows(rule, device, new string[0], true).Status == "NO EVALUADO", "Unknown UBR cannot be treated as a known zero revision");
  }
  static void TestSoftware() {
    var rule = new Rule { Name = "Google Chrome", Required = true, MinimumVersion = "130.0" };
    var app = new SoftwareInfo { DisplayName = "Google Chrome", DisplayVersion = "999.0", DisplayIcon = @"""C:\AuditFixture\chrome.exe"",0" };
    var inventory = new SoftwareInventory(); inventory.Apps.Add(app);
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => null).Status == "NO EVALUADO", "A fabricated registry entry with no binary cannot approve software");
    app.InstallLocation = @"C:\MissingAuditInstallation";
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => path.StartsWith(app.InstallLocation, StringComparison.OrdinalIgnoreCase) ? null :
      new BinaryProduct { ProductName = "Google Chrome", Version = "130.0" }).Status == "NO EVALUADO", "A stale explicit installation path cannot borrow proof from a different installation");
    app.InstallLocation = null;
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => new BinaryProduct { ProductName = "Unrelated product", Version = "999.0" }).Status == "NO EVALUADO", "A real but unrelated executable cannot satisfy a Chrome registry label");
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => { throw new UnauthorizedAccessException(); }).Status == "NO EVALUADO", "An inaccessible binary cannot be reported as verified installation");
    var older = SoftwareVerification.Evaluate(rule, inventory, path => new BinaryProduct { ProductName = "Google Chrome", Version = "129.0" });
    Assert(older.Status == "FALLA", "The actual binary version overrides an inflated registry DisplayVersion");
    var verified = SoftwareVerification.Evaluate(rule, inventory, path => new BinaryProduct { ProductName = "Google Chrome", Version = "130.1" });
    Assert(verified.Status == "OK" && verified.Details.Contains("130.1") && !verified.Details.Contains("999.0"), "Verified product metadata supplies the reported software version");
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => new BinaryProduct { ProductName = "Google Chrome", Version = "invalid" }).Status == "NO EVALUADO", "Unreadable file version cannot approve installation");
    app.UserScoped = true;
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => { throw new Exception("Must not probe another profile"); }).Status == "NO EVALUADO", "HKCU inventory cannot silently approve software for the endpoint recipient");
    app.UserScoped = false; inventory.Apps.Clear(); inventory.Errors.Add("Access denied");
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => null).Status == "NO EVALUADO", "Partial registry inventory does not become a false missing-installation result");
    inventory.Errors.Clear();
    Assert(SoftwareVerification.Evaluate(rule, inventory, path => null).Status == "FALLA", "An absent required registered product remains a failure");
    foreach (string path in new[] { @"\\server\share\chrome.exe", @"C:\Audit\chrome.exe --execute", @"C:\Audit\chrome.exe:stream", @"C:\Audit\..\chrome.exe", "https://example.test/chrome.exe" })
      Assert(SoftwareVerification.LocalExecutable(path) == null, "Unsafe software candidate is rejected before file access: " + path);
    Assert(SoftwareVerification.LocalExecutable(@"""C:\Program Files\Chrome\chrome.exe"",-1") == @"C:\Program Files\Chrome\chrome.exe", "DisplayIcon can identify a local executable without executing its arguments");

    // A real file on disk with independent metadata: the compiled test binary
    // identifies APPTA, so relabeling it as Chrome must fail.
    var actual = SoftwareVerification.ReadBinary(System.Windows.Forms.Application.ExecutablePath);
    app.DisplayIcon = @"C:\AuditFixture\chrome.exe"; inventory.Apps.Add(app);
    Assert(actual != null && SoftwareVerification.Evaluate(rule, inventory, path => actual).Status == "NO EVALUADO", "An actual APPTA executable relabeled in inventory cannot impersonate Chrome");
    app.DisplayIcon = @"C:\Downloads\ChromeSetup.exe";
    bool installerRead = false;
    var installer = SoftwareVerification.Evaluate(rule, inventory, path => {
      if (!path.EndsWith("ChromeSetup.exe", StringComparison.OrdinalIgnoreCase)) return null;
      installerRead = true; return new BinaryProduct { ProductName = "Google Chrome", Version = "999.0" };
    });
    Assert(!installerRead && installer.Status == "NO EVALUADO", "A Chrome installer with matching product metadata cannot replace the installed browser executable");
  }
  static void TestTimeouts() {
    using (var query = ScannerForm.DeviceQuery("SELECT SerialNumber FROM Win32_BIOS"))
      Assert(query.Options.Timeout == TimeSpan.FromSeconds(5), "Initial device WMI queries have an explicit provider timeout");
    var completion = new TaskCompletionSource<Device>();
    bool timedOut = false;
    try { ScanWorkflow.AwaitQueryAsync(completion.Task, TimeSpan.Zero).GetAwaiter().GetResult(); }
    catch (TimeoutException) { timedOut = true; }
    Assert(timedOut, "An initial metadata query cannot wait indefinitely in the UI");
    bool idleRejected = false;
    try { ScanWorkflow.EnsureIdle(); } catch (InvalidOperationException) { idleRejected = true; }
    Assert(idleRejected, "A timed out native query prevents overlapping scans until it actually terminates");
    completion.SetResult(new Device { Hostname = "LATE-SIMULATED-DEVICE" });
    ScanWorkflow.EnsureIdle();
    Assert(ScanWorkflow.ReadWithTimeoutAsync(() => 42, TimeSpan.FromSeconds(1)).GetAwaiter().GetResult() == 42, "The scanner can query again after the old query has ended");

    using (var release = new ManualResetEventSlim(false)) {
      var finished = new TaskCompletionSource<bool>();
      timedOut = false;
      try { ScannerForm.RunOnSta(() => { release.Wait(); finished.SetResult(true); return new ScanResult(); }, 0); }
      catch (TimeoutException) { timedOut = true; }
      Assert(timedOut, "A stuck STA Windows Update callback has a bounded wait");
      idleRejected = false;
      try { ScanWorkflow.EnsureIdle(); } catch (InvalidOperationException) { idleRejected = true; }
      Assert(idleRejected, "The detached STA query remains tracked after its caller times out");
      release.Set();
      finished.Task.GetAwaiter().GetResult();
      // Wait for the STA completion task itself, without polling or sleeping.
      Task[] pending;
      var field = typeof(ScanWorkflow).GetField("lingering", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
      var tasks = (List<Task>)field.GetValue(null);
      lock (tasks) pending = tasks.ToArray();
      Task.WhenAll(pending).GetAwaiter().GetResult();
      ScanWorkflow.EnsureIdle();
    }
  }
  static void WriteSet(string folder) {
    foreach (string name in new[] { "Reporte.pdf", "Resultado.json", "Resumen.txt", "Auditoria.log" })
      File.WriteAllText(Path.Combine(folder, name), "SIMULATED " + name);
  }
  static void TestPublication() {
    string root = Path.Combine(Path.GetTempPath(), "ApptaPublicationTest_" + Guid.NewGuid().ToString("N"));
    try {
      string executable = System.Windows.Forms.Application.ExecutablePath;
      string published = EvidenceStore.PublishRun(root, "SIMULATED", DateTime.Now, executable, "test-baseline", "test-policy", WriteSet);
      Assert(EvidenceStore.IsCompleteRun(published) && File.Exists(Path.Combine(published, "Completion.json")), "Only a sealed complete evidence set receives its final directory");
      byte[] original = File.ReadAllBytes(Path.Combine(published, "Resultado.json"));
      foreach (string failure in new[] { "pdf", "json", "manifest", "completion", "rename" }) {
        FileStream held = null;
        bool rejected = false; string staging = null;
        try {
          EvidenceStore.PublishRun(root, "SIMULATED", DateTime.Now, executable, "test-baseline", "test-policy", folder => {
            staging = folder;
            if (failure == "pdf") throw new IOException("Injected PDF write failure");
            File.WriteAllText(Path.Combine(folder, "Reporte.pdf"), "SIMULATED PDF");
            if (failure == "json") throw new IOException("Injected JSON write failure");
            WriteSet(folder);
            if (failure == "manifest" || failure == "completion")
              held = new FileStream(Path.Combine(folder, failure == "manifest" ? "Integrity.json" : "Completion.json"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            if (failure == "rename") Directory.CreateDirectory(folder.Substring(0, folder.Length - ".incomplete".Length));
          });
        } catch (IOException) { rejected = true; }
        finally { if (held != null) held.Dispose(); }
        Assert(rejected && staging.EndsWith(".incomplete") && !EvidenceStore.IsCompleteRun(staging), "A failed " + failure + " stage never becomes a published complete run");
        if (failure == "pdf") Assert(!File.Exists(Path.Combine(staging, "Resultado.json")), "A PDF failure leaves no approved JSON");
        Assert(File.ReadAllBytes(Path.Combine(published, "Resultado.json")).SequenceEqual(original) && EvidenceStore.IsCompleteRun(published), "A failed " + failure + " stage preserves previously published evidence");
      }
      File.AppendAllText(Path.Combine(published, "Reporte.pdf"), "CHANGED");
      Assert(!EvidenceStore.IsCompleteRun(published), "Completion verification detects a changed report against its manifest");
    } finally {
      string actual = Path.GetFullPath(root);
      if (Path.GetDirectoryName(actual) != Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) || !Path.GetFileName(actual).StartsWith("ApptaPublicationTest_"))
        throw new InvalidOperationException("Unexpected fixture cleanup path");
      if (Directory.Exists(actual)) Directory.Delete(actual, true);
    }
  }
}
