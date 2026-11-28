using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace EndpointReadinessScanner {
  internal sealed class ProtectionCheck {
    internal string Status;
    internal string Details;
    internal ProtectionCheck(string status, string details) { Status = status; Details = details; }
  }

  internal sealed class WifiConnection {
    internal string Name;
    internal Guid InterfaceId;
    internal string Source;
    internal int ErrorCode;
    internal bool SecurityKnown = true, OneXKnown = true;
    internal bool Connected;
    internal byte[] Ssid;
    internal string Error;
    internal bool SecurityEnabled, OneXEnabled;
    internal string ProfileName;
    internal int AuthAlgorithm, CipherAlgorithm;
  }

  // Read-only Windows APIs. No shell processes, connection changes, or key queries.
  internal static class NativeSecurityChecks {
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wscapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern int WscGetSecurityProviderHealth(uint providers, out int health);

    internal static ProtectionCheck ReadAntivirus() {
      try {
        int health;
        int hr = WscGetSecurityProviderHealth(4, out health); // WSC_SECURITY_PROVIDER_ANTIVIRUS
        return EvaluateAntivirus(hr, health);
      } catch (Exception e) { return new ProtectionCheck("NO EVALUADO", "Centro de seguridad no disponible: " + e.Message); }
    }

    internal static ProtectionCheck EvaluateAntivirus(int hr, int health) {
      if (hr != 0) return new ProtectionCheck("NO EVALUADO", "No se pudo consultar el Centro de seguridad (HRESULT 0x" + hr.ToString("X8") + ").");
      switch (health) {
        case 0: return new ProtectionCheck("OK", "ACTIVO: el Centro de seguridad informa antivirus en buen estado.");
        case 1: return new ProtectionCheck("NO EVALUADO", "El Centro de seguridad no supervisa el antivirus.");
        case 2: return new ProtectionCheck("FALLA", "Antivirus desactivado o en mal estado según el Centro de seguridad.");
        case 3: return new ProtectionCheck("FALLA", "Antivirus suspendido; no protege activamente el equipo.");
        default: return new ProtectionCheck("NO EVALUADO", "Estado de antivirus desconocido: " + health);
      }
    }

    internal static ProtectionCheck EvaluateFirewall(int currentProfiles, IDictionary<int, bool> enabled) {
      if (currentProfiles == 0 || (currentProfiles & ~7) != 0)
        return new ProtectionCheck("NO EVALUADO", "No se pudieron identificar los perfiles de firewall en uso.");
      var details = new List<string>();
      bool disabled = false;
      foreach (int profile in new[] { 1, 2, 4 }) {
        if ((currentProfiles & profile) == 0) continue;
        bool on;
        if (!enabled.TryGetValue(profile, out on)) return new ProtectionCheck("NO EVALUADO", "No se pudo consultar un perfil de firewall en uso.");
        string name = profile == 1 ? "Dominio" : profile == 2 ? "Privado" : "Público";
        details.Add(name + ": " + (on ? "ACTIVO" : "DESACTIVADO"));
        disabled |= !on;
      }
      return new ProtectionCheck(disabled ? "FALLA" : "OK", "Perfiles en uso: " + string.Join(", ", details));
    }

    internal static string WifiConfigurationError(IList<string> acceptedSsids, IList<string> allowUnencryptedSsids) {
      if (acceptedSsids == null || acceptedSsids.Count == 0 || acceptedSsids.Count > 8 || acceptedSsids.Any(ssid => string.IsNullOrWhiteSpace(ssid) || Encoding.UTF8.GetByteCount(ssid) > 32))
        return "Lista de SSID aprobados inválida.";
      if (allowUnencryptedSsids != null && (allowUnencryptedSsids.Count > 8 ||
          allowUnencryptedSsids.Any(ssid => string.IsNullOrWhiteSpace(ssid) || !acceptedSsids.Contains(ssid, StringComparer.Ordinal)) ||
          allowUnencryptedSsids.Distinct(StringComparer.Ordinal).Count() != allowUnencryptedSsids.Count))
        return "Las excepciones de cifrado deben ser SSID aceptados, exactos y sin duplicados.";
      return null;
    }
    internal static bool RequiresWifiSecurity(byte[] ssid, bool requireSecurity, IList<string> allowUnencryptedSsids) {
      return requireSecurity && (ssid == null || allowUnencryptedSsids == null ||
        !allowUnencryptedSsids.Any(name => !string.IsNullOrWhiteSpace(name) && ssid.SequenceEqual(Encoding.UTF8.GetBytes(name))));
    }
    internal static ProtectionCheck EvaluateWifi(string requiredSsid, IList<WifiConnection> connections, bool requireSecurity = false, bool requireOneX = false, string profileName = null, IList<string> allowUnencryptedSsids = null) {
      return EvaluateWifi(new[] { requiredSsid }, connections, requireSecurity, requireOneX, profileName, allowUnencryptedSsids);
    }
    internal static ProtectionCheck EvaluateWifi(IList<string> acceptedSsids, IList<WifiConnection> connections, bool requireSecurity = false, bool requireOneX = false, string profileName = null, IList<string> allowUnencryptedSsids = null) {
      string configurationError = WifiConfigurationError(acceptedSsids, allowUnencryptedSsids);
      if (configurationError != null) return new ProtectionCheck("NO EVALUADO", configurationError);
      if (connections == null) return new ProtectionCheck("NO EVALUADO", "No se pudieron consultar las interfaces Wi-Fi.");
      var expected = acceptedSsids.Select(Encoding.UTF8.GetBytes).ToList();
      var details = connections.Select(c => "Interfaz: " + c.Name + " | Estado: " +
        (c.Error != null ? "NO EVALUADO (" + c.Error + ")" : c.Connected ? "Conectado" : "No conectado") +
        " | SSID: " + (c.Connected && c.Ssid != null ? Encoding.UTF8.GetString(c.Ssid) : "No disponible") + " | Seguridad: " + (c.Error == null && c.SecurityKnown ? c.SecurityEnabled.ToString() : "No disponible") + " | 802.1X: " + (c.Error == null && c.OneXKnown ? c.OneXEnabled.ToString() : "No disponible") + " | Perfil: " + c.ProfileName + " | Fuente: " + (c.Source ?? "API WLAN")).ToList();
      string detected = details.Count == 0 ? "No se detectaron interfaces Wi-Fi." : string.Join("\r\n", details);
      bool match = connections.Any(c => c.Error == null && c.Connected && c.Ssid != null && expected.Any(ssid => c.Ssid.SequenceEqual(ssid)) && (!RequiresWifiSecurity(c.Ssid, requireSecurity, allowUnencryptedSsids) || (c.SecurityKnown && c.SecurityEnabled)) && (!requireOneX || (c.OneXKnown && c.OneXEnabled)) && (string.IsNullOrWhiteSpace(profileName) || string.Equals(c.ProfileName, profileName, StringComparison.Ordinal)));
      bool unknown = connections.Any(c => c.Error != null || (c.Connected && c.Ssid != null && expected.Any(ssid => c.Ssid.SequenceEqual(ssid)) && ((RequiresWifiSecurity(c.Ssid, requireSecurity, allowUnencryptedSsids) && !c.SecurityKnown) || (requireOneX && !c.OneXKnown))));
      return new ProtectionCheck(match ? "OK" : unknown ? "NO EVALUADO" : "FALLA", detected);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WlanInterface {
      internal Guid Id;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Description;
      internal int State;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Dot11Ssid {
      internal uint Length;
      [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] internal byte[] Bytes;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct WlanAssociation {
      internal Dot11Ssid Ssid;
      internal int BssType;
      [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] internal byte[] Bssid;
      internal int PhyType;
      internal uint PhyIndex, SignalQuality, RxRate, TxRate;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WlanConnectionAttributes {
      internal int State, Mode;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string ProfileName;
      internal WlanAssociation Association;
      internal int SecurityEnabled, OneXEnabled, AuthAlgorithm, CipherAlgorithm;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wlanapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiatedVersion, out IntPtr handle);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wlanapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wlanapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr interfaces);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wlanapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern uint WlanQueryInterface(IntPtr handle, ref Guid id, int opcode, IntPtr reserved, out uint size, out IntPtr data, out int valueType);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wlanapi.dll", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    static extern void WlanFreeMemory(IntPtr memory);

    static void Verify(uint error) { if (error != 0) throw new Win32Exception((int)error); }

    internal static List<WifiConnection> ReadWifi(bool requireNativeProfile = false, bool requireSecurity = false, bool requireOneX = false, IList<string> allowUnencryptedSsids = null) {
      IntPtr handle = IntPtr.Zero, interfaces = IntPtr.Zero;
      try {
        uint version;
        Verify(WlanOpenHandle(2, IntPtr.Zero, out version, out handle));
        Verify(WlanEnumInterfaces(handle, IntPtr.Zero, out interfaces));
        int count = Marshal.ReadInt32(interfaces);
        int interfaceSize = Marshal.SizeOf(typeof(WlanInterface));
        var result = new List<WifiConnection>();
        var profiles = new List<WifiConnection>();
        try { profiles = WifiProfileReader.Read(); } catch { }
        for (int i = 0; i < count; i++) {
          var info = (WlanInterface)Marshal.PtrToStructure(IntPtr.Add(interfaces, 8 + i * interfaceSize), typeof(WlanInterface));
          var connection = new WifiConnection { Name = info.Description, InterfaceId = info.Id, Connected = info.State == 1,
            Source = "API WLAN", SecurityKnown = false, OneXKnown = false };
          if (info.State == 1) { // wlan_interface_state_connected
            var supported = WifiProfileReader.Match(info.Id, profiles);
            bool profileNeedsSecurity = RequiresWifiSecurity(supported == null ? null : supported.Ssid, requireSecurity, allowUnencryptedSsids);
            if (WifiProfileReader.CanUseProfile(supported, requireNativeProfile, profileNeedsSecurity, requireOneX)) {
              supported.Name = info.Description; result.Add(supported); continue;
            }
            IntPtr data = IntPtr.Zero;
            try {
              uint size; int type;
              Verify(WlanQueryInterface(handle, ref info.Id, 7, IntPtr.Zero, out size, out data, out type));
              if (size < Marshal.SizeOf(typeof(WlanConnectionAttributes))) throw new InvalidOperationException("Respuesta WLAN incompleta.");
              var attributes = (WlanConnectionAttributes)Marshal.PtrToStructure(data, typeof(WlanConnectionAttributes));
              if (attributes.Association.Ssid.Length > 32) throw new InvalidOperationException("SSID WLAN inválido.");
              connection.Connected = attributes.State == 1;
              connection.SecurityEnabled = attributes.SecurityEnabled != 0; connection.OneXEnabled = attributes.OneXEnabled != 0;
              connection.SecurityKnown = true; connection.OneXKnown = true;
              connection.ProfileName = attributes.ProfileName; connection.AuthAlgorithm = attributes.AuthAlgorithm; connection.CipherAlgorithm = attributes.CipherAlgorithm;
              connection.Ssid = attributes.Association.Ssid.Bytes.Take((int)attributes.Association.Ssid.Length).ToArray();
            } catch (Exception e) {
              var native = e as Win32Exception;
              connection.ErrorCode = native == null ? 0 : native.NativeErrorCode;
              connection.Error = connection.ErrorCode == 5 ? "Acceso denegado (5): Windows puede exigir permisos de ubicación para consultar esta conexión Wi-Fi." : e.Message;
            }
            finally { if (data != IntPtr.Zero) WlanFreeMemory(data); }
          }
          result.Add(connection);
        }
        return result;
      } finally {
        if (interfaces != IntPtr.Zero) WlanFreeMemory(interfaces);
        if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
      }
    }
  }
}
