using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using PatiIz.Api.Contracts;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>Tarayıcı gibi davranan istemci: çerezleri tutar, CSRF token'ını başlığa ekler.</summary>
public sealed class ApiClient
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private ApiClient(HttpClient http) => Http = http;

    public HttpClient Http { get; }

    public static async Task<ApiClient> CreateAsync(PatiIzApiFactory factory)
    {
        var client = new ApiClient(factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        }));
        await client.RefreshCsrfAsync();
        return client;
    }

    public async Task RefreshCsrfAsync()
    {
        var token = await Http.GetFromJsonAsync<CsrfTokenResponse>(CsrfPath, Json);
        Http.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Http.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token!.Token);
    }

    /// <summary>Antiforgery token'ının alındığı uç; moderatör istemcisinde yönetim portalının ucudur.</summary>
    public string CsrfPath { get; private set; } = "/api/auth/csrf";

    public const string DefaultPassword = "gizliSifre1";

    public const string AdminLoginPath = "/api/admin/auth/login?returnUrl=%2F";

    /// <summary>
    /// Keycloak'ta moderatör rolü verilmiş (isteğe bağlı) bir kullanıcıyla yönetim portalı akışından giriş yapar.
    /// Giriş başarısızsa (ör. rol yoksa) <see cref="LoginOutcome"/> döner, istisna fırlatmaz.
    /// </summary>
    public static async Task<(ApiClient Client, LoginOutcome Outcome)> PortalUserAsync(PatiIzApiFactory factory, bool moderator)
    {
        var email = $"moderator-{Guid.NewGuid():N}@example.com";
        var subject = await KeycloakTestClient.CreateUserAsync(factory.Containers, email, DefaultPassword);
        if (moderator) await KeycloakTestClient.AssignRealmRoleAsync(factory.Containers, subject, "moderator");
        var client = await CreateAsync(factory);
        client.Email = email;
        client.Subject = subject;
        client.CsrfPath = "/api/admin/auth/csrf";
        var outcome = await KeycloakTestClient.BrowserLoginAsync(client, email, DefaultPassword, AdminLoginPath,
            callbackPath: "/api/admin/auth/signin-oidc", cookieName: "patiiz.admin");
        client.AuthCookie = outcome.AuthCookie;
        return (client, outcome);
    }

    public static async Task<ApiClient> ModeratorAsync(PatiIzApiFactory factory)
    {
        var (client, outcome) = await PortalUserAsync(factory, moderator: true);
        if (outcome.AuthCookie is null)
            throw new InvalidOperationException($"Moderatör girişi başarısız: {(int)outcome.KeycloakResponse.StatusCode}");
        return client;
    }

    /// <summary>
    /// Keycloak'ta e-postası doğrulanmış bir kullanıcı oluşturur (Admin API) ve gerçek OIDC akışıyla giriş yapar.
    /// Kayıt ve e-posta doğrulama ekranları Keycloak'ındır; burada atlanır.
    /// </summary>
    public static async Task<ApiClient> RegisteredOwnerAsync(PatiIzApiFactory factory, string? email = null)
    {
        email ??= $"sahip-{Guid.NewGuid():N}@example.com";
        var subject = await KeycloakTestClient.CreateUserAsync(factory.Containers, email, DefaultPassword);
        var client = await CreateAsync(factory);
        client.Email = email;
        client.Subject = subject;
        await client.LoginAsync();
        return client;
    }

    public string Email { get; private set; } = "";

    /// <summary>Keycloak kullanıcı kimliği (OIDC `sub`).</summary>
    public string Subject { get; private set; } = "";

    /// <summary>Son girişte verilen "patiiz.auth=…" çerezi.</summary>
    public string? AuthCookie { get; private set; }

    public async Task<LoginOutcome> LoginAsync(string password = DefaultPassword,
        string loginPath = "/api/auth/login?returnUrl=%2Fpanel%2Fvakalar")
    {
        var outcome = await KeycloakTestClient.BrowserLoginAsync(this, Email, password, loginPath);
        if (!outcome.Succeeded)
            throw new InvalidOperationException($"Giriş başarısız: Keycloak {(int)outcome.KeycloakResponse.StatusCode}");
        AuthCookie = outcome.AuthCookie;
        return outcome;
    }

    public Task<HttpResponseMessage> CreateCaseAsync(byte[]? photo = null, string photoType = "image/jpeg",
        string petName = "Pamuk", double latitude = 40.98765, double longitude = 29.02543,
        string species = "Cat", DateTimeOffset? lastSeenAt = null, string areaName = "Kadıköy, Moda",
        IDictionary<string, string>? extra = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(petName), "petName" },
            { new StringContent(species), "species" },
            { new StringContent("Beyaz, mavi tasmalı, çok ürkek"), "description" },
            { new StringContent((lastSeenAt ?? DateTimeOffset.UtcNow.AddHours(-2)).ToString("O")), "lastSeenAt" },
            { new StringContent(latitude.ToString(CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(CultureInfo.InvariantCulture)), "longitude" },
            { new StringContent(areaName), "areaName" },
        };
        foreach (var (key, value) in extra ?? new Dictionary<string, string>()) form.Add(new StringContent(value), key);
        AddPhoto(form, photo, photoType);
        return Http.PostAsync("/api/cases", form);
    }

    public Task<HttpResponseMessage> SubmitSightingAsync(string publicId, byte[]? photo = null,
        string photoType = "image/jpeg", double latitude = 40.9901, double longitude = 29.0281,
        string? contact = null, bool? contactConsent = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(DateTimeOffset.UtcNow.AddMinutes(-30).ToString("O")), "seenAt" },
            { new StringContent(latitude.ToString(CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(CultureInfo.InvariantCulture)), "longitude" },
            { new StringContent("Moda sahilinde, bir bankın altında gördüm"), "note" },
        };
        if (contact is not null) form.Add(new StringContent(contact), "contact");
        if (contactConsent is not null) form.Add(new StringContent(contactConsent.Value ? "true" : "false"), "contactConsent");
        AddPhoto(form, photo, photoType);
        return Http.PostAsync($"/api/public/cases/{publicId}/sightings", form);
    }

    private static void AddPhoto(MultipartFormDataContent form, byte[]? photo, string type)
    {
        if (photo is null) return;
        var content = new ByteArrayContent(photo);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(content, "photo", "IMG_0001.jpg");
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}

public static class Problem
{
    public static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
