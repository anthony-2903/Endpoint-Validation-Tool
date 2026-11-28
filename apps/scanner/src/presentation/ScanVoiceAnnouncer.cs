using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Speech.Synthesis;

namespace EndpointReadinessScanner {
  // Local Windows speech. Audio errors must never change the scan verdict.
  internal sealed class ScanVoiceAnnouncer : IDisposable {
    readonly Action<string> reportError;
    SpeechSynthesizer synthesizer;
    NativeWavePlayer recordedPlayer;
    bool disposed;
    internal bool Muted { get; private set; }
    internal int Volume { get; private set; }

    internal void SetVolume(int volume) {
      if (volume < 0 || volume > 100) throw new ArgumentOutOfRangeException("volume");
      Volume = volume;
      if (synthesizer != null) synthesizer.Volume = volume;
      try { if (recordedPlayer != null) recordedPlayer.SetVolume(volume); }
      catch (Exception e) { Report("No se pudo ajustar el volumen: " + DiagnosticLog.Describe(e)); }
    }

    internal void SetMuted(bool muted) {
      Muted = muted;
      if (muted) Cancel();
    }

    internal ScanVoiceAnnouncer(Action<string> reportError) { this.reportError = reportError; Volume = 100; }

    internal void AnnounceResults(IEnumerable<ScanResult> results) {
      if (disposed || Muted || Volume == 0) return;
      var controls = results == null ? null : results.ToList();
      try {
        var plan = RecordedVoicePack.BuildPlan(controls);
        if (plan == null) { Speak(BuildSummary(controls)); return; }
        Cancel();
        recordedPlayer = new NativeWavePlayer();
        recordedPlayer.Play(RecordedVoicePack.CreateWave(plan), Volume);
      } catch (Exception e) {
        Report("No se pudo reproducir la voz grabada; se usará la voz local: " + DiagnosticLog.Describe(e));
        Speak(BuildSummary(controls));
      }
    }

    internal void AnnounceIncompleteScan() { AnnounceResults(null); }

    internal static string BuildSummary(IEnumerable<ScanResult> results) {
      var controls = results == null ? new List<ScanResult>() : results.ToList();
      if (controls.Count == 0)
        return "No se pudo completar el escaneo. El equipo no está apto para entrega. Revise el resultado en pantalla.";
      int complete = controls.Count(r => r.Status == "OK");
      var sentences = new List<string> {
        "La revisión del equipo ha terminado.",
        complete + " de " + controls.Count + " controles están completos."
      };
      AddGroup(sentences, "Hay fallas en ", controls.Where(r => r.Status == "FALLA"));
      AddGroup(sentences, "Hay advertencias en ", controls.Where(r => r.Status == "ADVERTENCIA"));
      AddGroup(sentences, "No se pudieron evaluar ", controls.Where(r => r.Status != "OK" && r.Status != "FALLA" && r.Status != "ADVERTENCIA"));
      bool ready = controls.All(ScanWorkflow.AllowsDelivery);
      sentences.Add(ready ? "El equipo está apto para entrega." : "El equipo no está apto para entrega.");
      return string.Join(" ", sentences);
    }

    static void AddGroup(List<string> sentences, string prefix, IEnumerable<ScanResult> controls) {
      var names = controls.Select(r => SpeechName(r.Name)).ToList();
      if (names.Count == 0) return;
      string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " y " + names.Last();
      sentences.Add(prefix + list + ".");
    }

    static string SpeechName(string name) {
      if (name == "Windows / KB") return "Windows y parches de seguridad";
      if (name == "Windows Update") return "Actualizaciones de Windows";
      if (name == "Wi-Fi corporativa") return "Wi fi corporativa";
      return name;
    }

    internal static bool SelectSpanishVoice(SpeechSynthesizer speech) {
      var spanish = speech.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "es")
        .OrderByDescending(v => v.VoiceInfo.Culture.Name == CultureInfo.CurrentUICulture.Name).FirstOrDefault();
      if (spanish == null) return false;
      speech.SelectVoice(spanish.VoiceInfo.Name);
      return true;
    }

    internal static PromptBuilder BuildPrompt(string message, CultureInfo culture) {
      var prompt = new PromptBuilder(culture);
      var sentences = message.Split(new[] { ". " }, StringSplitOptions.RemoveEmptyEntries);
      for (int i = 0; i < sentences.Length; i++) {
        if (i > 0) prompt.AppendBreak(TimeSpan.FromMilliseconds(i == sentences.Length - 1 ? 450 : 180));
        string sentence = sentences[i].Trim().TrimEnd('.') + ".";
        if (i == sentences.Length - 1) prompt.AppendText(sentence, PromptEmphasis.Moderate);
        else prompt.AppendText(sentence);
      }
      return prompt;
    }

    internal void Speak(string message) {
      if (disposed || Muted || Volume == 0 || string.IsNullOrWhiteSpace(message)) return;
      try {
        Cancel();
        if (synthesizer == null) {
          synthesizer = new SpeechSynthesizer();
          if (!SelectSpanishVoice(synthesizer)) Report("No hay una voz española compatible instalada; se usará la voz predeterminada de Windows.");
          synthesizer.SetOutputToDefaultAudioDevice();
          synthesizer.Rate = -1;
          synthesizer.Volume = Volume;
          synthesizer.SpeakCompleted += OnSpeakCompleted;
        }
        synthesizer.SpeakAsyncCancelAll();
        synthesizer.SpeakAsync(BuildPrompt(message, synthesizer.Voice.Culture));
      } catch (Exception e) {
        Report("No se pudo reproducir el anuncio: " + DiagnosticLog.Describe(e));
        ReleaseSynthesizer();
      }
    }

    void OnSpeakCompleted(object sender, SpeakCompletedEventArgs e) {
      if (!e.Cancelled && e.Error != null) Report("Error de reproducción: " + DiagnosticLog.Describe(e.Error));
    }

    internal void Cancel() {
      ReleaseRecording();
      try { if (synthesizer != null) synthesizer.SpeakAsyncCancelAll(); }
      catch (Exception e) { Report("No se pudo detener la voz: " + DiagnosticLog.Describe(e)); }
    }

    void Report(string message) {
      try { if (reportError != null) reportError(message); } catch { /* Logging is optional for speech. */ }
    }

    void ReleaseSynthesizer() {
      var speech = synthesizer;
      synthesizer = null;
      if (speech == null) return;
      try { speech.SpeakCompleted -= OnSpeakCompleted; speech.Dispose(); }
      catch (Exception e) { Report("No se pudo liberar el motor de voz: " + DiagnosticLog.Describe(e)); }
    }

    void ReleaseRecording() {
      try { if (recordedPlayer != null) { recordedPlayer.Stop(); recordedPlayer.Dispose(); } }
      catch (Exception e) { Report("No se pudo detener el audio grabado: " + DiagnosticLog.Describe(e)); }
      finally { recordedPlayer = null; }
    }

    public void Dispose() {
      if (disposed) return;
      disposed = true;
      Cancel();
      ReleaseSynthesizer();
    }
  }
}
