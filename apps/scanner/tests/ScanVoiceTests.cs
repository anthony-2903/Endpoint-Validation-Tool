using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading;
using EndpointReadinessScanner;

static class ScanVoiceTests {
  sealed class FakeWaveOutput : IWaveOutput {
    internal int Writes, Opens, Resets;
    internal readonly List<uint> Volumes = new List<uint>();
    internal bool FailVolume;
    readonly IntPtr expected = new IntPtr(42);
    public uint Open(out IntPtr handle, ref WaveFormat format) { handle = expected; Opens++; return 0; }
    public uint Prepare(IntPtr handle, IntPtr header, uint size) { return 0; }
    public uint Write(IntPtr handle, IntPtr header, uint size) { Writes++; return 0; }
    public uint Volume(IntPtr handle, uint value) {
      if (handle != expected) throw new Exception("Volume must target the opened stream, never a device ID");
      Volumes.Add(value); return FailVolume ? 8u : 0;
    }
    public uint Reset(IntPtr handle) { Resets++; return 0; }
    public uint Unprepare(IntPtr handle, IntPtr header, uint size) { return 0; }
    public uint Close(IntPtr handle) { return 0; }
  }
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
    var audioPlan = new List<string> { "intro" };
    var loud = RecordedVoicePack.CreateWave(audioPlan, 100);
    var quiet = RecordedVoicePack.CreateWave(audioPlan, 50);
    var silent = RecordedVoicePack.CreateWave(audioPlan, 0);
    var output = new FakeWaveOutput();
    using (var player = new NativeWavePlayer(output)) {
      player.Play(loud, 100);
      player.SetVolume(20); player.SetVolume(0); player.SetVolume(75);
      Assert(output.Writes == 1 && output.Opens == 1 && output.Resets == 0,
        "Live volume and silence use the same running stream without restarting the announcement");
      Assert(output.Volumes.SequenceEqual(new[] { 0xffffffffu, NativeWavePlayer.StereoVolume(20), 0u, NativeWavePlayer.StereoVolume(75) }),
        "Each slider change reaches the active output with equal left and right volume");
      output.FailVolume = true;
      bool reported = false;
      try { player.SetVolume(40); } catch (IOException) { reported = true; }
      Assert(reported, "Unsupported device volume changes are reported instead of silently succeeding");
      output.FailVolume = false;
    }
    Assert(output.Resets == 1, "Disposing playback resets the device before releasing its buffers");
    bool gainCorrect = loud.Length == quiet.Length && loud.Length == silent.Length;
    for (int i = 44; i < loud.Length; i += 2) {
      short original = (short)(loud[i] | loud[i + 1] << 8);
      short reduced = (short)(quiet[i] | quiet[i + 1] << 8);
      gainCorrect &= reduced == original * 50 / 100 && silent[i] == 0 && silent[i + 1] == 0;
    }
    Assert(gainCorrect, "Volume scales actual signed PCM samples without changing timing or WAV length");
    using (var mutedVoice = new ScanVoiceAnnouncer(message => { throw new Exception("Muted audio must not be attempted"); })) {
      Assert(!mutedVoice.Muted, "Sound starts enabled for each session");
      mutedVoice.SetMuted(true);
      mutedVoice.AnnounceResults(CompletedControls());
      mutedVoice.AnnounceIncompleteScan();
      mutedVoice.Speak("This must remain silent.");
      foreach (string field in new[] { "synthesizer", "recordedPlayer" })
        Assert(typeof(ScanVoiceAnnouncer).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(mutedVoice) == null,
          "Muted announcements do not allocate audio: " + field);
      mutedVoice.SetMuted(false);
      Assert(!mutedVoice.Muted, "Sound can be enabled again without replaying old announcements");
    }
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
    optional[0].Status = "NO EVALUADO";
    Assert(!ScanWorkflow.IsReady(optional) && RecordedVoicePack.BuildPlan(optional).Last() == "not_ready", "Optional unevaluated controls block both UI and recorded approval");
    Assert(ScanVoiceAnnouncer.BuildSummary(optional).Contains("no est"), "Unevaluated control is spoken as pending");
    optional[0].Status = "ADVERTENCIA";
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
  internal static void AudioSmoke() {
    using (var player = new NativeWavePlayer()) {
      player.Play(RecordedVoicePack.CreateWave(new List<string> { "intro", "count_7_7", "ready" }), 15);
      Thread.Sleep(1000);
      player.SetVolume(60); Thread.Sleep(1000);
      player.SetVolume(0); Thread.Sleep(400);
      player.SetVolume(30); Thread.Sleep(1000);
    }
    Console.WriteLine("PASS: Live Windows playback accepted 15 -> 60 -> 0 -> 30 volume on one stream.");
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
