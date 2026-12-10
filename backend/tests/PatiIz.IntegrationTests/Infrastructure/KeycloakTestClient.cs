using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>
/// Testlerde Keycloak: kullanıcıları Admin API ile hazırlar ve giriş formunu bir tarayıcı gibi doldurur.
/// Kimlik akışı gerçektir: API → Keycloak authorize (PKCE) → form → callback → kod takası (backchannel).
/// </summary>
public static partial class KeycloakTestClient
{
    public const string Realm = "pati-iz";

    /// <summary>Kullanıcı oluşturur; Keycloak kimliğini (= OIDC `sub`) döner.</summary>
    public static async Task<string> CreateUserAsync(ContainersFixture containers, string email, string password,
        bool emailVerified = true)
    {
        using var http = await AdminClientAsync(containers);
        var response = await http.PostAsJsonAsync($"{containers.KeycloakUrl}/admin/realms/{Realm}/users", new
        {
            username = email,
            email,
            enabled = true,
            emailVerified,
            credentials = new[] { new { type = "password", value = password, temporary = false } },
        });
        if (response.StatusCode != HttpStatusCode.Created)
            throw new InvalidOperationException($"Keycloak kullanıcısı oluşturulamadı: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return response.Headers.Location!.Segments[^1];
    }

    /// <summary>Kullanıcıya realm rolü verir (ör. moderator).</summary>
    public static async Task AssignRealmRoleAsync(ContainersFixture containers, string subject, string role)
    {
        using var http = await AdminClientAsync(containers);
        var roleJson = await http.GetFromJsonAsync<JsonElement>($"{containers.KeycloakUrl}/admin/realms/{Realm}/roles/{role}");
        var response = await http.PostAsJsonAsync(
            $"{containers.KeycloakUrl}/admin/realms/{Realm}/users/{subject}/role-mappings/realm", new[] { roleJson });
        response.EnsureSuccessStatusCode();
    }

    public static async Task<bool> UserExistsAsync(ContainersFixture containers, string subject)
    {
        using var http = await AdminClientAsync(containers);
        var response = await http.GetAsync($"{containers.KeycloakUrl}/admin/realms/{Realm}/users/{subject}");
        return response.StatusCode switch
        {
            HttpStatusCode.OK => true,
            HttpStatusCode.NotFound => false,
            _ => throw new InvalidOperationException($"Beklenmeyen yanıt: {(int)response.StatusCode}"),
        };
    }

    public static async Task<JsonElement> BruteForceStatusAsync(ContainersFixture containers, string subject)
    {
        using var http = await AdminClientAsync(containers);
        return await http.GetFromJsonAsync<JsonElement>(
            $"{containers.KeycloakUrl}/admin/realms/{Realm}/attack-detection/brute-force/users/{subject}");
    }

    public static async Task<JsonElement> GetRealmAsync(ContainersFixture containers)
    {
        using var http = await AdminClientAsync(containers);
        return await http.GetFromJsonAsync<JsonElement>($"{containers.KeycloakUrl}/admin/realms/{Realm}");
    }

    /// <summary>
    /// Tarayıcı gibi giriş: API'nin /api/auth/login yönlendirmesini izler, Keycloak formunu gönderir ve
    /// Keycloak'ın döndüğü callback adresini aynı API istemcisiyle açar.
    /// </summary>
    public static async Task<LoginOutcome> BrowserLoginAsync(ApiClient client, string email, string password,
        string loginPath = "/api/auth/login?returnUrl=%2Fpanel%2Fvakalar",
        string callbackPath = "/api/auth/signin-oidc", string cookieName = "patiiz.auth")
    {
        var start = await client.Http.GetAsync(loginPath);
        if (start.StatusCode != HttpStatusCode.Found)
            throw new InvalidOperationException($"Giriş başlatılamadı: {(int)start.StatusCode}");
        var authorizeUrl = start.Headers.Location!;

        using var browser = new HttpClient(new PlainHttpCookieHandler(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }));
        // Keycloak formu göstermeden önce kendi içinde yönlendirebilir (login-actions); onları izle.
        var page = await browser.GetAsync(authorizeUrl);
        for (var hops = 0; page.StatusCode == HttpStatusCode.Found && hops < 5; hops++)
        {
            var next = new Uri(authorizeUrl, page.Headers.Location!);
            if (next.Authority != authorizeUrl.Authority) break;
            page = await browser.GetAsync(next);
        }
        var html = await page.Content.ReadAsStringAsync();
        var formTag = LoginFormTag().Match(html);
        var form = ActionAttribute().Match(formTag.Value);
        if (!formTag.Success || !form.Success)
            throw new InvalidOperationException($"Keycloak giriş formu bulunamadı ({(int)page.StatusCode}).");

        var submit = await browser.PostAsync(WebUtility.HtmlDecode(form.Groups["action"].Value), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["username"] = email, ["password"] = password, ["credentialId"] = "" }));

        var location = submit.Headers.Location;
        if (submit.StatusCode != HttpStatusCode.Found || location is null
            || !location.AbsoluteUri.StartsWith($"{ContainersFixture.PublicBaseUrl}{callbackPath}", StringComparison.Ordinal))
        {
            return new LoginOutcome(authorizeUrl, submit, Callback: null, AuthCookie: null);
        }

        var callback = await client.Http.GetAsync(location.PathAndQuery);
        var authCookie = callback.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(c => c.StartsWith(cookieName + "=", StringComparison.Ordinal))?.Split(';')[0]
            : null;
        if (authCookie is not null) await client.RefreshCsrfAsync(); // token kimliğe bağlı
        return new LoginOutcome(authorizeUrl, submit, callback, authCookie);
    }

    /// <summary>Keycloak sayfasını tarayıcı gibi açar (aynı sunucudaki yönlendirmeleri izler) ve HTML'i döner.</summary>
    public static async Task<string> OpenPageAsync(Uri url)
    {
        using var browser = new HttpClient(new PlainHttpCookieHandler(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }));
        var page = await browser.GetAsync(url);
        for (var hops = 0; page.StatusCode == HttpStatusCode.Found && hops < 5; hops++)
        {
            var next = new Uri(url, page.Headers.Location!);
            if (next.Authority != url.Authority) break;
            page = await browser.GetAsync(next);
        }
        return await page.Content.ReadAsStringAsync();
    }

    private static async Task<HttpClient> AdminClientAsync(ContainersFixture containers)
    {
        var http = new HttpClient();
        var token = await http.PostAsync($"{containers.KeycloakUrl}/realms/master/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "admin-cli",
                ["username"] = "admin",
                ["password"] = "admin",
            }));
        token.EnsureSuccessStatusCode();
        var json = await token.Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("access_token").GetString());
        return http;
    }

    [GeneratedRegex("""<form[^>]*\bid="kc-form-login"[^>]*>""")]
    private static partial Regex LoginFormTag();

    [GeneratedRegex(@"\baction=""(?<action>[^""]+)""")]
    private static partial Regex ActionAttribute();
}

/// <param name="AuthorizeUrl">API'nin yönlendirdiği Keycloak authorize adresi.</param>
/// <param name="KeycloakResponse">Form gönderiminin Keycloak yanıtı.</param>
/// <param name="Callback">API callback yanıtı; Keycloak uygulamaya dönmediyse null.</param>
/// <param name="AuthCookie">"patiiz.auth=…" (Cookie başlığına konabilir).</param>
public sealed record LoginOutcome(Uri AuthorizeUrl, HttpResponseMessage KeycloakResponse, HttpResponseMessage? Callback, string? AuthCookie)
{
    public bool Succeeded => Callback is { StatusCode: HttpStatusCode.Found } && AuthCookie is not null;
}

/// <summary>
/// Testteki "tarayıcının" çerez kabı. Keycloak oturum çerezlerini Secure işaretler; test konteyneri düz http
/// olduğundan .NET CookieContainer bunları geri göndermez. Burada Secure yok sayılır (yalnızca test).
/// </summary>
internal sealed class PlainHttpCookieHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (_cookies.Count > 0)
            request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));

        var response = await base.SendAsync(request, ct);
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var pair in setCookies.Select(c => c.Split(';')[0]))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                var (name, value) = (pair[..eq].Trim(), pair[(eq + 1)..]);
                if (value.Length == 0) _cookies.Remove(name); else _cookies[name] = value;
            }
        }
        return response;
    }
}
