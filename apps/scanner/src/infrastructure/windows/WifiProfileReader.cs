using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace EndpointReadinessScanner {
  // Supported SSID-only WinRT API: no BSSID, nearby-network scan or coordinates.
  // Reflection loads the projection provided by Windows/.NET Framework, without
  // bundling a Windows SDK or executing another program.
  internal static class WifiProfileReader {
    static object Property(object target, string name) { return target.GetType().GetProperty(name).GetValue(target, null); }
    internal static List<WifiConnection> Read() {
      var type = Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows, ContentType=WindowsRuntime", false);
      if (type == null) throw new InvalidOperationException("La API de perfiles Wi-Fi no está disponible.");
      var result = new List<WifiConnection>();
      var profiles = (IEnumerable)type.GetMethod("GetConnectionProfiles").Invoke(null, null);
      foreach (var profile in profiles) {
        try {
          if (!(bool)Property(profile, "IsWlanConnectionProfile")) continue;
          int level = Convert.ToInt32(profile.GetType().GetMethod("GetNetworkConnectivityLevel").Invoke(profile, null));
          if (level == 0) continue;
          var adapter = Property(profile, "NetworkAdapter");
          if (adapter == null) continue;
          var wlan = Property(profile, "WlanConnectionProfileDetails");
          var ssid = (string)wlan.GetType().GetMethod("GetConnectedSsid").Invoke(wlan, null);
          if (string.IsNullOrEmpty(ssid) || Encoding.UTF8.GetByteCount(ssid) > 32) continue;
          var security = Property(profile, "NetworkSecuritySettings");
          string authentication = Convert.ToString(Property(security, "NetworkAuthenticationType"));
          string encryption = Convert.ToString(Property(security, "NetworkEncryptionType"));
          var connection = new WifiConnection {
            InterfaceId = (Guid)Property(adapter, "NetworkAdapterId"), Connected = true,
            Ssid = Encoding.UTF8.GetBytes(ssid), ProfileName = Convert.ToString(Property(profile, "ProfileName")),
            Source = "Windows NetworkInformation / GetConnectedSsid",
          };
          ApplySecurity(connection, authentication, encryption);
          result.Add(connection);
        } catch { /* The native reader can still inspect this interface. */ }
      }
      return result;
    }
    internal static void ApplySecurity(WifiConnection connection, string authentication, string encryption) {
      var encrypted = new[] { "Wep", "Wep40", "Wep104", "Tkip", "Ccmp", "WpaUseGroup", "RsnUseGroup", "Gcmp", "Gcmp128", "Gcmp256", "Ccmp256" };
      connection.SecurityKnown = encryption == "None" || Array.IndexOf(encrypted, encryption) >= 0;
      connection.SecurityEnabled = connection.SecurityKnown && encryption != "None";
      var enterprise = new[] { "Wpa", "Rsna", "Wpa3", "Wpa3Enterprise", "Wpa3Enterprise192Bits" };
      var known = new[] { "None", "Open80211", "SharedKey80211", "Wpa", "WpaPsk", "WpaNone", "Rsna", "RsnaPsk", "Wpa3", "Wpa3Sae", "Owe", "Wpa3Enterprise", "Wpa3Enterprise192Bits" };
      connection.OneXKnown = Array.IndexOf(known, authentication) >= 0;
      connection.OneXEnabled = Array.IndexOf(enterprise, authentication) >= 0;
    }
    internal static bool CanUseProfile(WifiConnection profile, bool requireNativeProfile, bool requireSecurity, bool requireOneX) {
      // Use the supported SSID-only API when it verifies every configured rule.
      // An unknown optional authentication type must not trigger a BSSID query.
      return !requireNativeProfile && profile != null && profile.Error == null && profile.Connected &&
        profile.Ssid != null && profile.Ssid.Length > 0 && profile.Ssid.Length <= 32 &&
        (!requireSecurity || profile.SecurityKnown) && (!requireOneX || profile.OneXKnown);
    }
    internal static WifiConnection Match(Guid interfaceId, IList<WifiConnection> profiles) {
      foreach (var profile in profiles)
        if (profile.InterfaceId == interfaceId && profile.Connected && profile.Ssid != null) return profile;
      return null;
    }
  }
}
