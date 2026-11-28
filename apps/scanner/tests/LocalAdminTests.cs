using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using EndpointReadinessScanner;

static class LocalAdminTests {
  const string MachineSid = "S-1-5-21-100-200-300";
  const string DomainSid = "S-1-5-21-900-800-700";
  static int total;
  static void Assert(bool value, string name) {
    total++; if (!value) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
  }
  static AdminIdentity User(string name, string sid) { return new AdminIdentity { Name = name, Sid = sid, Kind = 1, Disabled = false }; }
  static AdminIdentity Member(string name, string sid, int kind = 1) { return new AdminIdentity { Name = name, Sid = sid, Kind = kind }; }
  static AdminInventory Inventory() {
    var value = new AdminInventory { ComputerName = "PC", GroupName = "Administrators", Complete = true };
    value.LocalUsers.Add(User("Administrator", MachineSid + "-500"));
    value.LocalUsers.Add(User("4dm0ns1t3", MachineSid + "-1001"));
    value.Members.Add(Member("PC\\Administrator", MachineSid + "-500"));
    value.Members.Add(Member("PC\\4dm0ns1t3", MachineSid + "-1001"));
    return value;
  }
  static AdminRule Rule() { return new AdminRule { RequireLocalAccountsOnly = true, RequiredLocalUsers = new List<string> { "4dm0ns1t3" }, AllowedMembers = new List<string>() }; }
  static string Status(AdminInventory value, AdminRule rule = null, bool strict = false) { return LocalAdminInspection.Evaluate(rule ?? Rule(), value, strict).Status; }
  static AdminMemberPage Page(uint status, ulong resume, params AdminIdentity[] members) {
    var page = new AdminMemberPage { Status = status, Resume = new UIntPtr(resume) }; page.Members.AddRange(members); return page;
  }
  internal static int Run() {
    total = 0;
    var baseline = new JavaScriptSerializer().Deserialize<Baseline>(Encoding.UTF8.GetString(SecurityPolicy.EmbeddedBaseline()).TrimStart('\ufeff'));
    Assert(baseline.LocalAdministrators.RequireLocalAccountsOnly && baseline.LocalAdministrators.RequiredLocalUsers.SequenceEqual(new[] { "4dm0ns1t3" }), "Release requires local-only administrators and the exact required local account");
    Assert(Status(Inventory()) == "OK", "Screenshot configuration with local Administrator and local 4dm0ns1t3 passes");
    var onlyRequired = Inventory(); onlyRequired.Members.RemoveAt(0);
    Assert(Status(onlyRequired) == "OK", "The required local support account can be the only administrator; a built-in account name is not mandated");
    var inventory = Inventory(); inventory.LocalUsers[0].Disabled = true;
    Assert(Status(inventory) == "OK", "A disabled built-in Administrator membership does not invalidate the requested local-only rule");
    inventory = Inventory(); inventory.LocalUsers.Add(User("LocalSupport", MachineSid + "-1002")); inventory.Members.Add(Member("PC\\LocalSupport", MachineSid + "-1002"));
    Assert(Status(inventory) == "OK", "Other local user accounts are permitted when the baseline does not restrict their names");
    inventory = Inventory(); inventory.Members.Add(Member("DOMAIN\\Employee", DomainSid + "-1100"));
    Assert(Status(inventory) == "FALLA", "A domain user in Administrators fails even with optional corporate standards");
    inventory = Inventory(); inventory.Members.Add(Member("DOMAIN\\Domain Admins", DomainSid + "-512", 2));
    Assert(Status(inventory) == "FALLA", "A domain group in Administrators fails without expanding its membership");
    inventory = Inventory(); inventory.Members.Add(Member("AzureAD\\Operator", "S-1-12-1-100-200-300-400"));
    Assert(Status(inventory) == "FALLA", "A cloud identity is not mistaken for a local SAM user");
    inventory = Inventory(); inventory.Members.Add(Member("BUILTIN\\Users", "S-1-5-32-545", 4));
    Assert(Status(inventory) == "FALLA", "A group cannot satisfy a rule permitting only local user accounts");
    inventory = Inventory(); inventory.Members.RemoveAt(1);
    Assert(Status(inventory) == "FALLA", "An existing required local user without administrative membership fails");
    inventory = Inventory(); inventory.Members.RemoveAt(1); inventory.LocalUsers.RemoveAt(1);
    Assert(Status(inventory) == "FALLA", "A missing 4dm0ns1t3 local account fails");
    inventory = Inventory(); inventory.Members[1] = Member("DOMAIN\\4dm0ns1t3", DomainSid + "-1001");
    Assert(Status(inventory) == "FALLA", "A same-named domain account cannot replace the required local administrator");
    inventory = Inventory(); inventory.Members.Add(Member("PC\\4dm0ns1t3", DomainSid + "-1200"));
    Assert(Status(inventory) == "FALLA", "An apparently local display name cannot override a nonlocal SID");
    inventory = Inventory(); inventory.LocalUsers[1].Name = "4DM0NS1T3";
    Assert(Status(inventory) == "OK", "Required SAM account comparison follows Windows case-insensitive names");
    inventory = Inventory(); inventory.LocalUsers[0].Name = "RenamedAdministrator"; inventory.GroupName = "Administradores";
    Assert(Status(inventory) == "OK", "Renamed built-in accounts and localized administrator group names preserve SID membership");
    inventory = Inventory(); inventory.Members.Clear();
    Assert(Status(inventory) == "FALLA", "An empty administrator group cannot approve the endpoint");
    inventory = Inventory(); inventory.Complete = false;
    Assert(Status(inventory) == "NO EVALUADO", "A partial member inventory cannot produce OK");
    inventory = Inventory(); inventory.Error = "Access denied";
    Assert(Status(inventory) == "NO EVALUADO", "An account-query permission error cannot produce OK");
    inventory = Inventory(); inventory.LocalUsers.Clear();
    Assert(Status(inventory) == "NO EVALUADO", "Unavailable local SAM identities cannot approve member origin");
    inventory = Inventory(); inventory.LocalUsers.Add(User("Conflicting", MachineSid + "-1001"));
    Assert(Status(inventory) == "NO EVALUADO", "Conflicting local identities cannot be used to approve member origin");
    inventory = Inventory(); inventory.ComputerName = "";
    Assert(Status(inventory) == "NO EVALUADO", "An unidentified local host cannot approve the administrator inventory");
    inventory = Inventory(); inventory.Members.Add(Member("Unresolved", DomainSid + "-1400", 8));
    Assert(Status(inventory) == "NO EVALUADO", "An unresolved identity prevents approval instead of being silently ignored");
    Assert(Status(Inventory(), null, true) == "OK", "The explicit local-only policy is enforced independently of the optional legacy name list");
    var rule = Rule(); rule.AllowedMembers.Add("PC\\4dm0ns1t3");
    Assert(Status(Inventory(), rule) == "FALLA", "An additional configured member allowlist remains enforced");
    rule = Rule(); rule.RequiredLocalUsers = new List<string> { "PC\\4dm0ns1t3" };
    Assert(LocalAdminInspection.ConfigurationError(rule) != null, "Required local names must not be domain-qualified");
    rule.RequiredLocalUsers = new List<string> { "4dm0ns1t3", "4DM0NS1T3" };
    Assert(LocalAdminInspection.ConfigurationError(rule) != null, "Duplicate required accounts differing only by case are rejected");
    foreach (string invalid in new[] { "", "*", "name.", "local/name" }) {
      rule.RequiredLocalUsers = new List<string> { invalid };
      Assert(LocalAdminInspection.ConfigurationError(rule) != null, "Invalid local account requirement is rejected: " + invalid);
    }
    var details = LocalAdminInspection.Details(Inventory());
    Assert(details.Contains("PC\\4dm0ns1t3") && LocalAdminInspection.Expected(Rule()).Contains("4dm0ns1t3"), "Evidence identifies the required local administrator and its rule");
    Assert(LocalAdminInspection.AdministratorsSid == "S-1-5-32-544" && Marshal.SizeOf(typeof(LocalAdminInspection.MemberInfo)) == (IntPtr.Size == 8 ? 24 : 12), "Administrator enumeration uses the language-independent SID and correct native structure layout");
    int pages = 0;
    var members = LocalAdminInspection.ReadMemberPages(resume => ++pages == 1 ? Page(234, 1, Inventory().Members[0]) : Page(0, 0, Inventory().Members[1]));
    Assert(pages == 2 && members.Count == 2, "All native membership pages are read before approval");
    bool rejected = false;
    try { LocalAdminInspection.ReadMemberPages(resume => Page(5, 0)); } catch (Win32Exception) { rejected = true; }
    Assert(rejected, "Native access denied does not become an empty successful membership list");
    rejected = false;
    try { LocalAdminInspection.ReadMemberPages(resume => Page(234, 0, Inventory().Members[0])); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "A non-progressing partial native enumeration is rejected");
    rejected = false; pages = 0;
    try { LocalAdminInspection.ReadMemberPages(resume => ++pages == 1 ? Page(234, 1, Inventory().Members[0]) : Page(0, 0, Inventory().Members[0])); } catch (InvalidOperationException) { rejected = true; }
    Assert(rejected, "Duplicate SIDs across changing membership pages prevent incomplete approval");
    return total;
  }
}
