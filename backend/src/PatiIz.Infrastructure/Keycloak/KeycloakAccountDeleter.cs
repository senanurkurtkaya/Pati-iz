using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;

namespace PatiIz.Infrastructure.Keycloak;

public sealed class KeycloakAdminOptions
{
    public const string SectionName = "KeycloakAdmin";

    /// <summary>Keycloak'ın sunucu içi (backchannel) adresi, ör. http://keycloak:8080.</summary>
    [Required, Url] public string BaseUrl { get; set; } = "";
    [Required] public string Realm { get; set; } = "pati-iz";

    /// <summary>Yalnız manage-users/view-users yetkili service account istemcisi.</summary>
    [Required] public string ClientId { get; set; } = "";
    [Required] public string ClientSecret { get; set; } = "";
}

/// <summary>
/// KVKK hesap silme için Keycloak Admin API adaptörü. Client credentials ile kısa ömürlü token alır,
/// <c>DELETE /admin/realms/{realm}/users/{sub}</c> çağırır. 404 başarı sayılır (idempotent, outbox yeniden denemesi).
/// Kullanıcı silinince Keycloak tüm SSO oturumlarını da kaldırır.
/// </summary>
public sealed partial class KeycloakAccountDeleter(
    HttpClient http,
    IOptions<KeycloakAdminOptions> options,
    KeycloakAdminTokenCache tokens,
    TimeProvider clock,
    ILogger<KeycloakAccountDeleter> logger) : IIdentityProviderAccountDeleter
{

    public async Task DeleteAccountAsync(string subject, CancellationToken cancellationToken)
    {
        var o = options.Value;
        var url = $"{o.BaseUrl.TrimEnd('/')}/admin/realms/{Uri.EscapeDataString(o.Realm)}/users/{Uri.EscapeDataString(subject)}";

        using var response = await SendAsync(HttpMethod.Delete, url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            LogAlreadyDeleted(subject);
            return;
        }
        if (!response.IsSuccessStatusCode)
            throw new KeycloakAdminException($"Keycloak kullanıcı silme başarısız: {(int)response.StatusCode}");
        LogDeleted(subject);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, CancellationToken ct)
    {
        var response = await SendWithTokenAsync(method, url, await GetTokenAsync(forceRefresh: false, ct), ct);
        if (response.StatusCode != HttpStatusCode.Unauthorized) return response;

        // Token Keycloak tarafında iptal edilmiş olabilir: bir kez yenile.
        response.Dispose();
        return await SendWithTokenAsync(method, url, await GetTokenAsync(forceRefresh: true, ct), ct);
    }

    private Task<HttpResponseMessage> SendWithTokenAsync(HttpMethod method, string url, string token, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http.SendAsync(request, ct);
    }

    private async Task<string> GetTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        await tokens.Lock.WaitAsync(ct);
        try
        {
            var now = clock.GetUtcNow();
            if (!forceRefresh && tokens.Current is { } cached && cached.ExpiresAt > now.AddSeconds(30))
                return cached.Token;

            var o = options.Value;
            using var response = await http.PostAsync(
                $"{o.BaseUrl.TrimEnd('/')}/realms/{Uri.EscapeDataString(o.Realm)}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = o.ClientId,
                    ["client_secret"] = o.ClientSecret,
                }), ct);
            if (!response.IsSuccessStatusCode)
                throw new KeycloakAdminException($"Keycloak admin token alınamadı: {(int)response.StatusCode}");

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct)
                        ?? throw new KeycloakAdminException("Keycloak token yanıtı boş.");
            tokens.Current = (token.AccessToken, now.AddSeconds(token.ExpiresIn));
            return token.AccessToken;
        }
        finally
        {
            tokens.Lock.Release();
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    [LoggerMessage(EventId = 4310, Level = LogLevel.Information, Message = "Keycloak user {Subject} deleted")]
    private partial void LogDeleted(string subject);

    [LoggerMessage(EventId = 4311, Level = LogLevel.Information, Message = "Keycloak user {Subject} was already deleted")]
    private partial void LogAlreadyDeleted(string subject);
}

public sealed class KeycloakAdminException(string message) : Exception(message);

/// <summary>Admin token'ı süresi dolana kadar paylaşılır (singleton; her DI konteynerine ayrı).</summary>
public sealed class KeycloakAdminTokenCache
{
    internal SemaphoreSlim Lock { get; } = new(1, 1);
    internal (string Token, DateTimeOffset ExpiresAt)? Current { get; set; }
}
