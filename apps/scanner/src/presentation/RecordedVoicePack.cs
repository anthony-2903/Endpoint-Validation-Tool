using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace EndpointReadinessScanner {
  internal static class RecordedVoicePack {
    const string Prefix = "EndpointReadinessScanner.Voice.";
    const int SampleRate = 24000;
    internal static readonly IDictionary<string, string> ControlClips = new Dictionary<string, string>(StringComparer.Ordinal) {
      { "Administradores locales", "control_admins" }, { "BitLocker", "control_bitlocker" },
      { "Agentes de seguridad", "control_agents" }, { "Software base", "control_software" },
      { "Windows / KB", "control_windows" }, { "Windows Update", "control_updates" },
      { "Wi-Fi corporativa", "control_wifi" }
    };

    internal static List<string> BuildPlan(IEnumerable<ScanResult> results) {
      var controls = results == null ? new List<ScanResult>() : results.ToList();
      if (controls.Count == 0) return new List<string> { "incomplete" };
      if (controls.Count > 7 || controls.Any(r => r == null || !ControlClips.ContainsKey(r.Name)))
        return null; // Unknown future controls use the text-to-speech fallback, never an incorrect recording.
      var plan = new List<string> { "intro", "count_" + controls.Count(r => r.Status == "OK") + "_" + controls.Count };
      AddGroup(plan, "failures", controls.Where(r => r.Status == "FALLA"));
      AddGroup(plan, "warnings", controls.Where(r => r.Status == "ADVERTENCIA"));
      AddGroup(plan, "unevaluated", controls.Where(r => r.Status != "OK" && r.Status != "FALLA" && r.Status != "ADVERTENCIA"));
      plan.Add(controls.All(ScanWorkflow.AllowsDelivery) ? "ready" : "not_ready");
      return plan;
    }

    static void AddGroup(List<string> plan, string heading, IEnumerable<ScanResult> controls) {
      var group = controls.ToList();
      if (group.Count == 0) return;
      plan.Add(heading);
      plan.AddRange(group.Select(r => ControlClips[r.Name]));
    }

    internal static byte[] CreateWave(IList<string> plan) {
      return CreateWave(plan, 100);
    }

    internal static byte[] CreateWave(IList<string> plan, int volume) {
      if (volume < 0 || volume > 100) throw new ArgumentOutOfRangeException("volume");
      if (plan == null || plan.Count == 0) throw new ArgumentException("No hay un anuncio grabado para este resultado.");
      using (var pcm = new MemoryStream()) {
        for (int i = 0; i < plan.Count; i++) {
          using (var resource = typeof(RecordedVoicePack).Assembly.GetManifestResourceStream(Prefix + plan[i] + ".wav")) {
            if (resource == null) throw new FileNotFoundException("Falta el audio integrado: " + plan[i]);
            byte[] samples = ReadPcm(resource);
            if (volume != 100) {
              for (int offset = 0; offset < samples.Length; offset += 2) {
                short sample = (short)(samples[offset] | samples[offset + 1] << 8);
                short scaled = (short)(sample * volume / 100);
                samples[offset] = (byte)(scaled & 255);
                samples[offset + 1] = (byte)((scaled >> 8) & 255);
              }
            }
            pcm.Write(samples, 0, samples.Length);
          }
          if (i < plan.Count - 1) {
            int pauseMs = i == plan.Count - 2 ? 350 : plan[i].StartsWith("control_", StringComparison.Ordinal) ? 90 : 140;
            byte[] pause = new byte[SampleRate * 2 * pauseMs / 1000];
            pcm.Write(pause, 0, pause.Length);
          }
        }
        using (var wav = new MemoryStream()) {
          using (var writer = new BinaryWriter(wav, Encoding.ASCII, true)) {
            writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write((int)pcm.Length + 36);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
            writer.Write((short)1); writer.Write((short)1); writer.Write(SampleRate);
            writer.Write(SampleRate * 2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write((int)pcm.Length);
            writer.Write(pcm.ToArray());
          }
          return wav.ToArray();
        }
      }
    }

    internal static byte[] ReadPcm(Stream stream) {
      using (var reader = new BinaryReader(stream, Encoding.ASCII, true)) {
        if (new string(reader.ReadChars(4)) != "RIFF") throw new InvalidDataException("Audio WAV inválido.");
        reader.ReadUInt32();
        if (new string(reader.ReadChars(4)) != "WAVE") throw new InvalidDataException("Formato WAV inválido.");
        bool validFormat = false;
        byte[] data = null;
        while (stream.Position + 8 <= stream.Length) {
          string chunk = new string(reader.ReadChars(4));
          uint size = reader.ReadUInt32();
          if (size > stream.Length - stream.Position || size > 24000000) throw new InvalidDataException("Audio truncado o demasiado grande.");
          long end = stream.Position + size;
          if (chunk == "fmt ") {
            if (size < 16) throw new InvalidDataException("Cabecera PCM incompleta.");
            ushort format = reader.ReadUInt16(), channels = reader.ReadUInt16();
            uint sampleRate = reader.ReadUInt32(), byteRate = reader.ReadUInt32();
            ushort alignment = reader.ReadUInt16(), bits = reader.ReadUInt16();
            validFormat = format == 1 && channels == 1 && sampleRate == SampleRate && byteRate == SampleRate * 2 && alignment == 2 && bits == 16;
          } else if (chunk == "data") data = reader.ReadBytes((int)size);
          stream.Position = end + (size % 2);
        }
        if (!validFormat || data == null || data.Length == 0 || data.Length % 2 != 0)
          throw new InvalidDataException("Se requiere PCM mono de 24 kHz y 16 bits.");
        return data;
      }
    }
  }
}
