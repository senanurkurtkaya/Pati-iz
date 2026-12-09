using System.Net;
using System.Net.Http.Json;
using PatiIz.Api.Contracts;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;
using SkiaSharp;

namespace PatiIz.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ResilienceTests(ContainersFixture containers)
{
    [Fact]
    public async Task Storage_outage_returns_503_problem_and_does_not_create_case()
    {
        await using var factory = new PatiIzApiFactory(containers, new Dictionary<string, string?>
        {
            ["Storage:ServiceUrl"] = "http://127.0.0.1:9", // dinleyen yok
        });
        var owner = await ApiClient.RegisteredOwnerAsync(factory);

        var response = await owner.CreateCaseAsync(TestImages.Encode(40, 40, SKEncodedImageFormat.Jpeg));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("storage_unavailable", await Problem.CodeAsync(response));
        Assert.NotNull(response.Headers.RetryAfter);
        Assert.Empty((await owner.Http.GetFromJsonAsync<OwnerCaseResponse[]>("/api/cases/mine", ApiClient.Json))!);

        // Fotoğrafsız vaka depoya ihtiyaç duymaz.
        Assert.Equal(HttpStatusCode.Created, (await owner.CreateCaseAsync()).StatusCode);

        var ready = await factory.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task Anonymous_sightings_are_rate_limited_per_ip()
    {
        await using var factory = new PatiIzApiFactory(containers, new Dictionary<string, string?>
        {
            ["RateLimiting:SightingPermitLimit"] = "2",
        });
        var owner = await ApiClient.RegisteredOwnerAsync(factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(factory);

        Assert.Equal(HttpStatusCode.Created, (await anonymous.SubmitSightingAsync(c.PublicId)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await anonymous.SubmitSightingAsync(c.PublicId)).StatusCode);

        // Fotoğraflı istek de aynı limite tabi (fotoğraf ihbarın parçası).
        var limited = await anonymous.SubmitSightingAsync(c.PublicId, TestImages.Encode(30, 30, SKEncodedImageFormat.Jpeg));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("rate_limited", await Problem.CodeAsync(limited));
    }

    [Fact]
    public async Task Sightings_per_case_are_capped_regardless_of_client_ip()
    {
        await using var factory = new PatiIzApiFactory(containers, new Dictionary<string, string?>
        {
            ["RateLimiting:SightingPerCasePermitLimit"] = "2",
        });
        var owner = await ApiClient.RegisteredOwnerAsync(factory);
        var first = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var second = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(factory);

        Assert.Equal(HttpStatusCode.Created, (await anonymous.SubmitSightingAsync(first.PublicId)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await anonymous.SubmitSightingAsync(first.PublicId)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await anonymous.SubmitSightingAsync(first.PublicId)).StatusCode);

        // Başka vakanın kotası ayrı.
        Assert.Equal(HttpStatusCode.Created, (await anonymous.SubmitSightingAsync(second.PublicId)).StatusCode);
    }

    [Fact]
    public async Task Session_cookie_survives_api_restart()
    {
        string authCookie;
        await using (var first = new PatiIzApiFactory(containers))
        {
            var owner = await ApiClient.RegisteredOwnerAsync(first);
            var raw = first.CreateClient(new() { HandleCookies = false });
            var csrf = await raw.GetAsync("/api/auth/csrf");
            var csrfCookie = csrf.Headers.GetValues("Set-Cookie").First().Split(';')[0];
            var token = (await csrf.Content.ReadFromJsonAsync<CsrfTokenResponse>(ApiClient.Json))!.Token;

            using var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
            {
                Content = JsonContent.Create(new RegisterRequest($"restart-{Guid.NewGuid():N}@example.com", "gizliSifre1")),
            };
            login.Headers.Add("Cookie", csrfCookie);
            login.Headers.Add("X-XSRF-TOKEN", token);
            var response = await raw.SendAsync(login);
            response.EnsureSuccessStatusCode();
            authCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("patiiz.auth=")).Split(';')[0];
            Assert.NotNull(owner);
        }

        // Yeni süreç = yeni bellek; anahtarlar veritabanından okunur.
        await using var second = new PatiIzApiFactory(containers);
        var client = second.CreateClient(new() { HandleCookies = false });
        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        me.Headers.Add("Cookie", authCookie);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(me)).StatusCode);
    }

    [Fact]
    public async Task Health_ready_reports_database_and_storage()
    {
        await using var factory = new PatiIzApiFactory(containers);
        var response = await factory.CreateClient().GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
