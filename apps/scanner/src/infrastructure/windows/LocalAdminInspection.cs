using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace EndpointReadinessScanner {
  internal sealed class AdminIdentity {
    internal string Sid, Name;
    internal int Kind;
    internal bool? Disabled;
  }
  internal sealed class AdminInventory {
    internal string ComputerName, GroupName, Error;
    internal bool Complete;
    internal readonly List<AdminIdentity> LocalUsers = new List<AdminIdentity>();
    internal readonly List<AdminIdentity> Members = new List<AdminIdentity>();
  }
  internal sealed class AdminMemberPage {
    internal uint Status;
    internal UIntPtr Resume;
    internal readonly List<AdminIdentity> Members = new List<AdminIdentity>();
  }
  internal static class LocalAdminInspection {
    internal const string AdministratorsSid = "S-1-5-32-544";
    [StructLayout(LayoutKind.Sequential)]
    internal struct MemberInfo {
      internal IntPtr Sid;
      internal int Kind;
      internal IntPtr Name;
    }
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint NetLocalGroupGetMembers(string server, string group, uint level, out IntPtr buffer,
      uint preferredLength, out uint entriesRead, out uint totalEntries, ref UIntPtr resume);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("netapi32.dll", ExactSpelling = true)]
    static extern uint NetApiBufferFree(IntPtr buffer);

    static AdminMemberPage ReadPage(string group, UIntPtr resume) {
      IntPtr buffer = IntPtr.Zero;
      try {
        uint count, total;
        uint status = NetLocalGroupGetMembers(null, group, 2, out buffer, uint.MaxValue, out count, out total, ref resume);
        var page = new AdminMemberPage { Status = status, Resume = resume };
        if (status != 0 && status != 234) return page;
        if (count > 100000 || (count > 0 && buffer == IntPtr.Zero)) throw new InvalidOperationException("Respuesta de miembros administrativos inválida.");
        int size = Marshal.SizeOf(typeof(MemberInfo));
        for (int i = 0; i < count; i++) {
          var member = (MemberInfo)Marshal.PtrToStructure(IntPtr.Add(buffer, checked(i * size)), typeof(MemberInfo));
          if (member.Sid == IntPtr.Zero) throw new InvalidOperationException("Un miembro administrativo no tiene SID verificable.");
          page.Members.Add(new AdminIdentity { Sid = new SecurityIdentifier(member.Sid).Value, Kind = member.Kind,
            Name = member.Name == IntPtr.Zero ? "" : Marshal.PtrToStringUni(member.Name) });
        }
        return page;
      } finally { if (buffer != IntPtr.Zero) NetApiBufferFree(buffer); }
    }
    internal static List<AdminIdentity> ReadMemberPages(Func<UIntPtr, AdminMemberPage> read) {
      var result = new List<AdminIdentity>();
      var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      UIntPtr resume = UIntPtr.Zero;
      for (int index = 0; index < 256; index++) {
        var page = read(resume);
        if (page == null) throw new InvalidOperationException("No se recibió el inventario administrativo.");
        if (page.Status != 0 && page.Status != 234) throw new Win32Exception((int)page.Status);
        foreach (var member in page.Members) {
          if (member == null || string.IsNullOrWhiteSpace(member.Sid) || !seen.Add(member.Sid))
            throw new InvalidOperationException("Inventario administrativo incompleto o cambiante; vuelva a validar.");
          result.Add(member);
        }
        if (page.Status == 0) return result;
        if (page.Members.Count == 0 || page.Resume.Equals(UIntPtr.Zero) || page.Resume.Equals(resume))
          throw new InvalidOperationException("No se pudo completar la lista de administradores.");
        resume = page.Resume;
      }
      throw new InvalidOperationException("La enumeración administrativa no pudo completarse.");
    }
    internal static AdminInventory Read(int timeoutSeconds) {
      var inventory = new AdminInventory { ComputerName = Environment.MachineName };
      try {
        // Only local SAM accounts are queried; domain-wide account enumeration is avoided.
        using (var query = new ManagementObjectSearcher("SELECT Name,SID,Disabled,LocalAccount FROM Win32_UserAccount WHERE LocalAccount=True")) {
          query.Options.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
          using (var rows = query.Get()) foreach (ManagementObject user in rows) using (user) {
            string name = Convert.ToString(user["Name"]), sid = Convert.ToString(user["SID"]);
            if (!Convert.ToBoolean(user["LocalAccount"]) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(sid))
              throw new InvalidOperationException("No se pudo identificar una cuenta local por su SID.");
            sid = new SecurityIdentifier(sid).Value;
            inventory.LocalUsers.Add(new AdminIdentity { Name = name, Sid = sid, Kind = 1,
              Disabled = user["Disabled"] == null ? (bool?)null : Convert.ToBoolean(user["Disabled"]) });
          }
        }
        if (inventory.LocalUsers.Count == 0) throw new InvalidOperationException("No se pudo confirmar el inventario de cuentas locales.");
        var account = (NTAccount)new SecurityIdentifier(AdministratorsSid).Translate(typeof(NTAccount));
        inventory.GroupName = account.Value.Substring(account.Value.LastIndexOf('\\') + 1);
        inventory.Members.AddRange(ReadMemberPages(resume => ReadPage(inventory.GroupName, resume)));
        inventory.Complete = true;
      } catch (Exception error) { inventory.Error = error.Message; }
      return inventory;
    }
    static AdminIdentity LocalUser(AdminInventory inventory, AdminIdentity member) {
      return inventory.LocalUsers.FirstOrDefault(user => !string.IsNullOrWhiteSpace(user.Sid) &&
        string.Equals(user.Sid, member.Sid, StringComparison.OrdinalIgnoreCase));
    }
    static string Label(AdminInventory inventory, AdminIdentity member) {
      var local = LocalUser(inventory, member);
      return local != null ? inventory.ComputerName + "\\" + local.Name :
        string.IsNullOrWhiteSpace(member.Name) ? member.Sid : member.Name;
    }
    internal static string ConfigurationError(AdminRule rule) {
      if (rule == null || rule.RequiredLocalUsers == null) return null;
      var names = rule.RequiredLocalUsers;
      if (names.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > 20 || name.EndsWith(".", StringComparison.Ordinal) ||
          name.Any(character => char.IsControl(character) || "\"/\\[]:;|=,+*?<>".IndexOf(character) >= 0)) ||
          names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
        return "RequiredLocalUsers debe contener nombres locales sin dominio, válidos y sin duplicados.";
      return null;
    }
    internal static ProtectionCheck Evaluate(AdminRule rule, AdminInventory inventory, bool requireCorporateStandard) {
      if (inventory == null || !inventory.Complete || !string.IsNullOrWhiteSpace(inventory.Error) || string.IsNullOrWhiteSpace(inventory.ComputerName) || inventory.LocalUsers.Count == 0)
        return new ProtectionCheck("NO EVALUADO", "No se pudo completar el inventario de administradores y cuentas locales." +
          (inventory == null || string.IsNullOrWhiteSpace(inventory.Error) ? "" : " " + inventory.Error));
      rule = rule ?? new AdminRule();
      string configurationError = ConfigurationError(rule);
      if (configurationError != null) return new ProtectionCheck("ADVERTENCIA", configurationError);
      if (inventory.Members.Any(member => member == null || string.IsNullOrWhiteSpace(member.Sid)) ||
          inventory.LocalUsers.Any(user => user == null || string.IsNullOrWhiteSpace(user.Sid) || string.IsNullOrWhiteSpace(user.Name)) ||
          inventory.LocalUsers.Select(user => user.Sid).Distinct(StringComparer.OrdinalIgnoreCase).Count() != inventory.LocalUsers.Count)
        return new ProtectionCheck("NO EVALUADO", "El inventario no contiene identidades locales completas y únicas.");
      var problems = new List<string>();
      var unknown = new List<string>();
      if (inventory.Members.Count == 0) problems.Add("El grupo Administradores no tiene miembros verificables.");
      if (rule.RequireLocalAccountsOnly) foreach (var member in inventory.Members.Where(member => LocalUser(inventory, member) == null)) {
        if (member.Kind == 1 || member.Kind == 2 || member.Kind == 3 || member.Kind == 4 || member.Kind == 5 || member.Kind == 9)
          problems.Add("Miembro que no es una cuenta local de usuario: " + Label(inventory, member));
        else unknown.Add("No se pudo confirmar el origen de: " + Label(inventory, member));
      }
      foreach (string required in rule.RequiredLocalUsers ?? new List<string>()) {
        var local = inventory.LocalUsers.FirstOrDefault(user => string.Equals(user.Name, required, StringComparison.OrdinalIgnoreCase));
        if (local == null) problems.Add("No existe la cuenta local requerida: " + inventory.ComputerName + "\\" + required);
        else if (!inventory.Members.Any(member => string.Equals(member.Sid, local.Sid, StringComparison.OrdinalIgnoreCase)))
          problems.Add("La cuenta local " + inventory.ComputerName + "\\" + local.Name + " no pertenece a Administradores.");
      }
      if (rule.AllowedMembers != null && rule.AllowedMembers.Count > 0) {
        var allowed = SecurityPolicy.EvaluateAdmins(rule.AllowedMembers, inventory.Members.Select(member => Label(inventory, member)).ToList());
        if (allowed.Status != "OK") problems.Add(allowed.Details);
      }
      if (problems.Count > 0) return new ProtectionCheck("FALLA", string.Join("\r\n", problems.Concat(unknown)));
      if (unknown.Count > 0) return new ProtectionCheck("NO EVALUADO", string.Join("\r\n", unknown));
      if (!rule.RequireLocalAccountsOnly && (rule.RequiredLocalUsers == null || rule.RequiredLocalUsers.Count == 0) &&
          (rule.AllowedMembers == null || rule.AllowedMembers.Count == 0) && requireCorporateStandard)
        return new ProtectionCheck("ADVERTENCIA", "El modo estricto exige definir una regla de administradores.");
      return new ProtectionCheck("OK", "Los miembros de Administradores cumplen las reglas configuradas.");
    }
    internal static string Expected(AdminRule rule) {
      if (rule == null) return "Consultar los miembros de Administradores.";
      string expected = rule.RequireLocalAccountsOnly ? "Solo cuentas locales de usuario en Administradores; no se admiten cuentas ni grupos de dominio." : "Consultar los miembros de Administradores.";
      if (rule.RequiredLocalUsers != null && rule.RequiredLocalUsers.Count > 0)
        expected += " Cuentas locales obligatorias en el grupo: " + string.Join(", ", rule.RequiredLocalUsers) + ".";
      if (rule.AllowedMembers != null && rule.AllowedMembers.Count > 0) expected += " Lista permitida: " + string.Join(", ", rule.AllowedMembers) + ".";
      return expected;
    }
    internal static string Details(AdminInventory inventory) {
      if (inventory == null) return "Inventario no disponible.";
      var lines = new List<string> { "CUENTAS LOCALES ADMINISTRADORAS:" };
      var memberSids = new HashSet<string>(inventory.Members.Select(member => member.Sid), StringComparer.OrdinalIgnoreCase);
      foreach (bool admin in new[] { true, false }) {
        if (!admin) { lines.Add(""); lines.Add("CUENTAS LOCALES SIN PRIVILEGIOS ADMINISTRATIVOS:"); }
        var users = inventory.LocalUsers.Where(user => memberSids.Contains(user.Sid) == admin).ToList();
        if (users.Count == 0) lines.Add("- Ninguna");
        foreach (var user in users) lines.Add("- " + inventory.ComputerName + "\\" + user.Name +
          (user.Disabled == true ? " (deshabilitado)" : user.Disabled == null ? " (estado no informado)" : ""));
      }
      var others = inventory.Members.Where(member => LocalUser(inventory, member) == null).ToList();
      if (others.Count > 0) {
        lines.Add(""); lines.Add("MIEMBROS QUE NO SON CUENTAS LOCALES DE USUARIO O NO SE PUDIERON IDENTIFICAR:");
        lines.AddRange(others.Select(member => "- " + Label(inventory, member)));
      }
      if (!inventory.Complete || !string.IsNullOrWhiteSpace(inventory.Error)) lines.Add("Inventario incompleto: " + inventory.Error);
      return string.Join("\r\n", lines);
    }
  }
}
