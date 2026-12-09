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
        var token = await Http.GetFromJsonAsync<CsrfTokenResponse>("/api/auth/csrf", Json);
        Http.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Http.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token!.Token);
    }

    public static async Task<ApiClient> RegisteredOwnerAsync(PatiIzApiFactory factory)
    {
        var client = await CreateAsync(factory);
        var response = await client.Http.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest($"sahip-{Guid.NewGuid():N}@example.com", "gizliSifre1"));
        response.EnsureSuccessStatusCode();
        await client.RefreshCsrfAsync(); // token kimliğe bağlı
        return client;
    }

    public Task<HttpResponseMessage> CreateCaseAsync(byte[]? photo = null, string photoType = "image/jpeg",
        string petName = "Pamuk", double latitude = 40.98765, double longitude = 29.02543)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(petName), "petName" },
            { new StringContent("Cat"), "species" },
            { new StringContent("Beyaz, mavi tasmalı, çok ürkek"), "description" },
            { new StringContent(DateTimeOffset.UtcNow.AddHours(-2).ToString("O")), "lastSeenAt" },
            { new StringContent(latitude.ToString(CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(CultureInfo.InvariantCulture)), "longitude" },
            { new StringContent("Kadıköy, Moda"), "areaName" },
        };
        AddPhoto(form, photo, photoType);
        return Http.PostAsync("/api/cases", form);
    }

    public Task<HttpResponseMessage> SubmitSightingAsync(string publicId, byte[]? photo = null,
        string photoType = "image/jpeg", double latitude = 40.9901, double longitude = 29.0281)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(DateTimeOffset.UtcNow.AddMinutes(-30).ToString("O")), "seenAt" },
            { new StringContent(latitude.ToString(CultureInfo.InvariantCulture)), "latitude" },
            { new StringContent(longitude.ToString(CultureInfo.InvariantCulture)), "longitude" },
            { new StringContent("Moda sahilinde, bir bankın altında gördüm"), "note" },
        };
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
