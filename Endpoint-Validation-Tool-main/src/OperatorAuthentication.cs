using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace EndpointReadinessScanner {
  internal sealed class OperatorIdentity {
    public string UserId { get; private set; }
    public string Email { get; private set; }
    public string Name { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string Role { get; private set; }
    public string VerifiedAtUtc { get; private set; }
    internal OperatorIdentity(string id, string email, string name, string role, string firstName = "", string lastName = "") {
      UserId = id; Email = email; Name = name; Role = role;
      FirstName = firstName; LastName = lastName;
      VerifiedAtUtc = DateTime.UtcNow.ToString("o");
    }
  }

  internal interface IOperatorAuthTransport : IDisposable {
    Task<string> Send(string path, string token, string body);
  }

  internal sealed class SupabaseAuthTransport : IOperatorAuthTransport {
    // Public project configuration. No privileged keys or database credentials.
    const string Origin = "https://fgfmmoagkvipodhenksb.supabase.co";
    const string PublicKey = "sb_publishable_O0UvJXSNQCSP7g1yjCp4zA_cj5Hh76N";
    internal const int MaxResponseBytes = 1024 * 1024;
    readonly HttpClient client;
    internal static void ConfigureTls() {
      // Run before System.Net initializes and caches legacy framework compatibility switches.
      AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", false);
      AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions", false);
      ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
    }
    static HttpMessageHandler CreateHandler() {
      ConfigureTls();
      return new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
    }
    internal SupabaseAuthTransport() : this(CreateHandler()) { }
    internal SupabaseAuthTransport(HttpMessageHandler handler) {
      // Keep Windows certificate validation and protocol policy. Never retry with weaker TLS.
      ConfigureTls();
      client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = MaxResponseBytes };
    }
    public async Task<string> Send(string path, string token, string body) {
      using (var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, Origin + path)) {
        request.Headers.Add("apikey", PublicKey);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using (var response = await client.SendAsync(request).ConfigureAwait(false)) {
          if (!response.IsSuccessStatusCode) throw new InvalidOperationException("No se pudo autenticar o verificar el acceso. Revise sus credenciales, conexión y estado de la cuenta.");
          return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
      }
    }
    public void Dispose() { client.Dispose(); }
  }

  internal sealed class OperatorSession : IDisposable {
    readonly IOperatorAuthTransport transport;
    string accessToken, refreshToken;
    DateTime expiresUtc;
    internal OperatorIdentity Identity { get; private set; }
    internal OperatorSession(IOperatorAuthTransport transport) { this.transport = transport; }
    sealed class TokenReply { public string access_token { get; set; } public string refresh_token { get; set; } public int expires_in { get; set; } }
    sealed class OperatorProfile { public string first_name { get; set; } public string last_name { get; set; } }
    sealed class AppMetadata { public OperatorProfile operator_profile { get; set; } }
    sealed class UserReply { public string id { get; set; } public string email { get; set; } public AppMetadata app_metadata { get; set; } }
    sealed class RoleReply { public string role { get; set; } public bool active { get; set; } }
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    void AcceptTokens(string response) {
      var reply = Json.Deserialize<TokenReply>(response);
      if (reply == null || string.IsNullOrEmpty(reply.access_token) || string.IsNullOrEmpty(reply.refresh_token) || reply.expires_in <= 0)
        throw new InvalidOperationException("Respuesta de sesión inválida.");
      accessToken = reply.access_token; refreshToken = reply.refresh_token;
      expiresUtc = DateTime.UtcNow.AddSeconds(reply.expires_in);
    }
    internal async Task SignIn(string email, string password) {
      try {
        AcceptTokens(await transport.Send("/auth/v1/token?grant_type=password", null, Json.Serialize(new { email = email.Trim(), password })).ConfigureAwait(false));
        await Verify().ConfigureAwait(false);
      } catch { Clear(); throw new InvalidOperationException("No se pudo iniciar sesión. Verifique correo, contraseña, conexión y que su cuenta esté activa en Appta Scanner."); }
    }
    internal async Task<OperatorIdentity> Verify() {
      try {
        if (string.IsNullOrEmpty(accessToken)) throw new InvalidOperationException();
        if (DateTime.UtcNow.AddSeconds(60) >= expiresUtc)
          AcceptTokens(await transport.Send("/auth/v1/token?grant_type=refresh_token", null, Json.Serialize(new { refresh_token = refreshToken })).ConfigureAwait(false));
        var user = Json.Deserialize<UserReply>(await transport.Send("/auth/v1/user", accessToken, null).ConfigureAwait(false));
        Guid id;
        if (user == null || !Guid.TryParse(user.id, out id) || string.IsNullOrWhiteSpace(user.email)) throw new InvalidOperationException();
        if (Identity != null && Identity.UserId != user.id) throw new InvalidOperationException();
        var roles = Json.Deserialize<RoleReply[]>(await transport.Send("/rest/v1/appta_user_roles?user_id=eq." + id.ToString() + "&select=role,active", accessToken, null).ConfigureAwait(false));
        if (roles == null || roles.Length != 1 || !roles[0].active || (roles[0].role != "admin" && roles[0].role != "technician")) throw new InvalidOperationException();
        var profile = user.app_metadata == null ? null : user.app_metadata.operator_profile;
        string firstName = profile == null ? "" : (profile.first_name ?? "").Trim();
        string lastName = profile == null ? "" : (profile.last_name ?? "").Trim();
        string displayName = firstName.Length > 0 && lastName.Length > 0 ? firstName + " " + lastName : "Nombre no registrado";
        Identity = new OperatorIdentity(user.id, user.email, displayName, roles[0].role, firstName, lastName);
        return Identity;
      } catch { Clear(); throw new InvalidOperationException("No se pudo verificar el acceso del operador. Conéctese a Internet y reinicie el programa para iniciar sesión nuevamente."); }
    }
    internal async Task SignOut() {
      string token = accessToken;
      Clear();
      if (token != null) { try { await transport.Send("/auth/v1/logout?scope=local", token, "{}").ConfigureAwait(false); } catch { } }
    }
    void Clear() { accessToken = null; refreshToken = null; Identity = null; expiresUtc = DateTime.MinValue; }
    public void Dispose() { Clear(); transport.Dispose(); }
  }
}
