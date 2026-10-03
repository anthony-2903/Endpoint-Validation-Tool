using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading;
using EndpointReadinessScanner;

static class ScanVoiceTests {
  static int total;
  static void Assert(bool condition, string name) {
    total++;
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
  }
  static List<ScanResult> CompletedControls() {
    return new[] { "Administradores locales", "BitLocker", "Agentes de seguridad", "Software base",
      "Windows / KB", "Windows Update", "Wi-Fi corporativa" }
      .Select(name => new ScanResult { Name = name, Critical = true, Status = "OK" }).ToList();
  }
  static List<ScanResult> MixedControls() {
    var controls = CompletedControls();
    controls[1].Status = "FALLA";
    controls[5].Status = "ADVERTENCIA";
    controls[6].Status = "NO EVALUADO";
    return controls;
  }
  internal static int Run() {
    string allOk = ScanVoiceAnnouncer.BuildSummary(CompletedControls());
    Assert(allOk.Contains("7 de 7 controles están completos."), "Voice uses actual control count");
    Assert(allOk.EndsWith("El equipo está apto para entrega."), "All required controls OK announces ready");
    Assert(!allOk.Contains("Hay advertencias") && !allOk.Contains("Hay fallas"), "Ready announcement has no missing controls");
    string mixed = ScanVoiceAnnouncer.BuildSummary(MixedControls());
    Assert(mixed.Contains("4 de 7 controles están completos."), "Mixed announcement counts completed controls");
    Assert(mixed.Contains("Hay fallas en BitLocker."), "Failed control spoken by name");
    Assert(mixed.Contains("Hay advertencias en Actualizaciones de Windows."), "Warning control spoken by name");
    Assert(mixed.Contains("No se pudieron evaluar Wi fi corporativa."), "Unevaluated control spoken by name");
    Assert(mixed.EndsWith("El equipo no está apto para entrega."), "Mixed result announces not ready at the end");
    var allFailed = CompletedControls(); allFailed.ForEach(r => r.Status = "FALLA");
    string failed = ScanVoiceAnnouncer.BuildSummary(allFailed);
    Assert(failed.Contains("0 de 7 controles están completos.") && failed.Contains("Windows y parches de seguridad"), "No completed controls and readable Windows patch name");
    Assert(failed.Contains(" y Wi fi corporativa."), "Multiple missing controls joined naturally");
    Assert(ScanVoiceAnnouncer.BuildSummary(new[] { new ScanResult { Name = "Control único", Status = "OK", Critical = true } })
      .Contains("1 de 1 controles"), "Control count is not hardcoded to seven");
    Assert(ScanVoiceAnnouncer.BuildSummary(null).Contains("no está apto"), "Absent results cannot announce ready");
    Assert(ScanVoiceAnnouncer.BuildSummary(new ScanResult[0]).Contains("No se pudo completar"), "Empty results announce incomplete scan");
    var unknown = CompletedControls(); unknown[0].Status = "DESCONOCIDO";
    Assert(ScanVoiceAnnouncer.BuildSummary(unknown).Contains("No se pudieron evaluar Administradores locales."), "Unknown status cannot be omitted");
    var optional = CompletedControls(); optional[0].Critical = false; optional[0].Status = "ADVERTENCIA";
    Assert(ScanVoiceAnnouncer.BuildSummary(optional).EndsWith("El equipo está apto para entrega."), "Voice verdict uses same critical-control rule as scanner");
    var privateDetails = CompletedControls(); privateDetails[1].Status = "FALLA"; privateDetails[1].Detected = "PRIVATE-SERIAL-123";
    Assert(!ScanVoiceAnnouncer.BuildSummary(privateDetails).Contains("PRIVATE-SERIAL-123"), "Voice reads general control names rather than detailed device data");
    string markup = ScanVoiceAnnouncer.BuildPrompt(mixed, System.Globalization.CultureInfo.GetCultureInfo("es-MX")).ToXml();
    Assert(markup.Contains("<break") && markup.Contains("450ms"), "Narration pauses before final verdict");
    Assert(markup.Contains("<emphasis") && markup.Contains("moderate"), "Narration emphasizes final verdict");
    string escaped = ScanVoiceAnnouncer.BuildPrompt("Control <seguridad> & red.", System.Globalization.CultureInfo.GetCultureInfo("es-MX")).ToXml();
    Assert(escaped.Contains("&lt;seguridad&gt;") && escaped.Contains("&amp;"), "Control names cannot inject speech markup");
    using (var voice = new ScanVoiceAnnouncer(null)) { voice.Cancel(); voice.Dispose(); voice.Speak("No audio should play."); }
    Assert(true, "Uninitialized cancellation and repeated disposal are safe");
    var mixedPlan = RecordedVoicePack.BuildPlan(MixedControls());
    Assert(mixedPlan.SequenceEqual(new[] { "intro", "count_4_7", "failures", "control_bitlocker",
      "warnings", "control_updates", "unevaluated", "control_wifi", "not_ready" }), "Recorded message includes correct count, missing controls and final verdict");
    Assert(RecordedVoicePack.BuildPlan(CompletedControls()).SequenceEqual(new[] { "intro", "count_7_7", "ready" }), "Ready recording has no failure or warning headings");
    Assert(RecordedVoicePack.BuildPlan(null).SequenceEqual(new[] { "incomplete" }), "Interrupted scan uses complete recorded error announcement");
    Assert(RecordedVoicePack.BuildPlan(new[] { new ScanResult { Name = "Future unknown control", Critical = true, Status = "FALLA" } }) == null,
      "Unknown controls use accurate speech fallback rather than the wrong recording");
    var tooMany = CompletedControls(); tooMany.Add(new ScanResult { Name = "BitLocker", Status = "OK", Critical = true });
    Assert(RecordedVoicePack.BuildPlan(tooMany) == null, "Unsupported future count uses speech fallback");
    Assert(RecordedVoicePack.BuildPlan(optional).Last() == "ready", "Recording verdict respects critical-control rule");
    foreach (string resource in typeof(RecordedVoicePack).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("EndpointReadinessScanner.Voice."))) {
      using (var stream = typeof(RecordedVoicePack).Assembly.GetManifestResourceStream(resource)) {
        byte[] samples = RecordedVoicePack.ReadPcm(stream);
        if (!samples.Any(b => b != 0)) throw new Exception("Silent voice asset: " + resource);
      }
    }
    Assert(typeof(RecordedVoicePack).Assembly.GetManifestResourceNames().Count(n => n.StartsWith("EndpointReadinessScanner.Voice.")) == 49,
      "All 49 neural voice clips embedded and contain valid nonsilent PCM");
    byte[] composed = RecordedVoicePack.CreateWave(mixedPlan);
    using (var stream = new MemoryStream(composed)) {
      Assert(RecordedVoicePack.ReadPcm(stream).Length > 1000, "Combined neural narration is a valid WAV");
    }
    bool invalidRejected = false;
    try { using (var invalid = new MemoryStream(new byte[44])) RecordedVoicePack.ReadPcm(invalid); }
    catch (InvalidDataException) { invalidRejected = true; }
    Assert(invalidRejected, "Malformed voice data rejected");
    for (int scenario = 0; scenario < 16384; scenario++) {
      var controls = CompletedControls(); int state = scenario;
      foreach (var control in controls) { control.Status = new[] { "OK", "FALLA", "ADVERTENCIA", "NO EVALUADO" }[state % 4]; state /= 4; }
      var plan = RecordedVoicePack.BuildPlan(controls);
      if (plan[1] != "count_" + controls.Count(r => r.Status == "OK") + "_7" || plan.Last() != (scenario == 0 ? "ready" : "not_ready"))
        throw new Exception("Incorrect recorded announcement scenario: " + scenario);
      foreach (var control in controls) {
        if (plan.Contains(RecordedVoicePack.ControlClips[control.Name]) != (control.Status != "OK"))
          throw new Exception("Missing control announced incorrectly: " + control.Name);
      }
    }
    Assert(true, "All 16384 status combinations announce correct count, pending controls and verdict");
    return total;
  }

  internal static void RenderPreview(string path) {
    File.WriteAllBytes(path, RecordedVoicePack.CreateWave(RecordedVoicePack.BuildPlan(MixedControls())));
    Console.WriteLine("Preview voice: Camila Neural (es-PE), embedded offline recordings.");
    byte[] audio = File.ReadAllBytes(path);
    if (audio.Length < 1000 || System.Text.Encoding.ASCII.GetString(audio, 0, 4) != "RIFF")
      throw new Exception("Speech preview did not produce valid WAV audio.");
    Console.WriteLine("Offline neural narration verified; WAV bytes: " + audio.Length);
    Console.WriteLine("Preview saved: " + path);
  }
}
