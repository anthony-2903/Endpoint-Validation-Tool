using System;
using System.IO;
using System.Runtime.InteropServices;

namespace EndpointReadinessScanner {
  [StructLayout(LayoutKind.Sequential, Pack = 2)]
  internal struct WaveFormat {
    internal ushort Format, Channels;
    internal uint SampleRate, ByteRate;
    internal ushort Alignment, Bits, Extra;
  }
  [StructLayout(LayoutKind.Sequential)]
  internal struct WaveBuffer {
    internal IntPtr Data;
    internal uint Length, Recorded;
    internal UIntPtr User;
    internal uint Flags, Loops;
    internal IntPtr Next;
    internal UIntPtr Reserved;
  }
  internal interface IWaveOutput {
    uint Open(out IntPtr handle, ref WaveFormat format);
    uint Prepare(IntPtr handle, IntPtr header, uint size);
    uint Write(IntPtr handle, IntPtr header, uint size);
    uint Volume(IntPtr handle, uint volume);
    uint Reset(IntPtr handle);
    uint Unprepare(IntPtr handle, IntPtr header, uint size);
    uint Close(IntPtr handle);
  }

  // One instance handle: changing its volume does not change Windows master volume.
  // Buffers remain allocated until reset + unprepare confirm the driver released them.
  internal sealed class NativeWavePlayer : IDisposable {
    readonly IWaveOutput output;
    IntPtr handle, data, header;
    bool prepared;
    readonly uint headerSize = (uint)Marshal.SizeOf(typeof(WaveBuffer));
    internal NativeWavePlayer() : this(new WindowsWaveOutput()) {}
    internal NativeWavePlayer(IWaveOutput output) { this.output = output; }
    static void Check(uint result) {
      if (result != 0) throw new IOException("La salida de audio devolvió el código " + result + ".");
    }
    internal static uint StereoVolume(int percent) {
      if (percent < 0 || percent > 100) throw new ArgumentOutOfRangeException("percent");
      uint channel = (uint)(percent * 65535 / 100);
      return channel | channel << 16;
    }
    internal void SetVolume(int percent) {
      uint value = StereoVolume(percent);
      if (handle != IntPtr.Zero) Check(output.Volume(handle, value));
    }
    internal void Play(byte[] wave, int percent) {
      StereoVolume(percent);
      byte[] pcm;
      using (var stream = new MemoryStream(wave, false)) pcm = RecordedVoicePack.ReadPcm(stream);
      Stop();
      var format = new WaveFormat { Format = 1, Channels = 1, SampleRate = 24000, ByteRate = 48000, Alignment = 2, Bits = 16 };
      try {
        Check(output.Open(out handle, ref format));
        SetVolume(percent);
        data = Marshal.AllocHGlobal(pcm.Length);
        Marshal.Copy(pcm, 0, data, pcm.Length);
        header = Marshal.AllocHGlobal((int)headerSize);
        Marshal.StructureToPtr(new WaveBuffer { Data = data, Length = (uint)pcm.Length }, header, false);
        Check(output.Prepare(handle, header, headerSize)); prepared = true;
        Check(output.Write(handle, header, headerSize));
      } catch { Stop(); throw; }
    }
    internal void Stop() {
      if (handle != IntPtr.Zero) {
        Check(output.Reset(handle));
        if (prepared) { Check(output.Unprepare(handle, header, headerSize)); prepared = false; }
        Check(output.Close(handle)); handle = IntPtr.Zero;
      }
      if (header != IntPtr.Zero) { Marshal.FreeHGlobal(header); header = IntPtr.Zero; }
      if (data != IntPtr.Zero) { Marshal.FreeHGlobal(data); data = IntPtr.Zero; }
    }
    public void Dispose() { Stop(); }
  }

  internal sealed class WindowsWaveOutput : IWaveOutput {
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr handle, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutSetVolume(IntPtr handle, uint volume);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr handle);
    public uint Open(out IntPtr handle, ref WaveFormat format) { return waveOutOpen(out handle, 0xffffffff, ref format, IntPtr.Zero, IntPtr.Zero, 0); }
    public uint Prepare(IntPtr handle, IntPtr header, uint size) { return waveOutPrepareHeader(handle, header, size); }
    public uint Write(IntPtr handle, IntPtr header, uint size) { return waveOutWrite(handle, header, size); }
    public uint Volume(IntPtr handle, uint value) { return waveOutSetVolume(handle, value); }
    public uint Reset(IntPtr handle) { return waveOutReset(handle); }
    public uint Unprepare(IntPtr handle, IntPtr header, uint size) { return waveOutUnprepareHeader(handle, header, size); }
    public uint Close(IntPtr handle) { return waveOutClose(handle); }
  }
}
