using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PatiIz.Api.Contracts;
using PatiIz.IntegrationTests.Infrastructure;

namespace PatiIz.IntegrationTests;

/// <summary>
/// Keycloak + BFF: gerçek authorization code + PKCE akışı, sunucu tarafı oturum, çıkış ve Keycloak'ın
/// sağladığı korumalar (e-posta doğrulama, kaba kuvvet).
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AuthTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Login_uses_code_flow_with_pkce_and_keeps_tokens_on_the_server()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var outcome = await owner.LoginAsync(); // ikinci giriş: akışın ayrıntıları için
        var authorize = outcome.AuthorizeUrl.ToString();

        // PAR: tarayıcı adresinde yalnızca client_id ve tek kullanımlık request_uri var.
        Assert.StartsWith($"{containers.Issuer}/protocol/openid-connect/auth?", authorize);
        Assert.Contains("client_id=pati-iz-bff", authorize);
        Assert.Contains("request_uri=urn", authorize);
        Assert.DoesNotContain("code_challenge", authorize);
        Assert.DoesNotContain("redirect_uri", authorize);

        // Asıl parametreler backchannel'daki PAR isteğinde.
        var pushed = _factory.PushedAuthorizationRequests.ToArray()[^1];
        Assert.Contains("response_type=code", pushed);
        Assert.Contains("code_challenge_method=S256", pushed);
        Assert.Contains("redirect_uri=http://pati-iz.test/api/auth/signin-oidc", pushed);
        Assert.Equal("/panel/vakalar", outcome.Callback!.Headers.Location!.OriginalString);

        var me = await ApiClient.ReadAsync<CurrentUserResponse>(await owner.Http.GetAsync("/api/auth/me"));
        Assert.Equal(owner.Subject, me.Id);
        Assert.Equal(owner.Email, me.Email);

        // Tarayıcıya giden tek kimlik çerezi oturum anahtarını taşır; token'lar veritabanında şifreli.
        Assert.True(outcome.AuthCookie!.Length < 1000, $"çerez beklenenden büyük: {outcome.AuthCookie.Length}");
        Assert.DoesNotContain("eyJ", outcome.AuthCookie); // JWT başlığı
        // Aynı tarayıcıda yeniden giriş eski oturum kaydının yerine geçer; artık kayıt birikmez.
        Assert.Equal(1L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM auth_sessions WHERE subject = @p0", owner.Subject));
        Assert.Equal(owner.Email, await TestDb.ScalarAsync<string>(containers, "SELECT email FROM owner_profiles WHERE subject = @p0", owner.Subject));
    }

    [Theory]
    [InlineData("https%3A%2F%2Fkotu.example%2F")]
    [InlineData("%2F%2Fkotu.example")]
    [InlineData("%2F%5Ckotu.example")]
    public async Task Return_url_cannot_leave_the_site(string returnUrl)
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var outcome = await owner.LoginAsync(loginPath: $"/api/auth/login?returnUrl={returnUrl}");
        Assert.Equal("/panel/vakalar", outcome.Callback!.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Api_answers_401_and_never_redirects_to_the_identity_provider()
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        var response = await anonymous.Http.GetAsync("/api/cases/mine");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Account_with_unverified_email_gets_no_session()
    {
        var email = $"dogrulanmamis-{Guid.NewGuid():N}@example.com";
        await KeycloakTestClient.CreateUserAsync(containers, email, ApiClient.DefaultPassword, emailVerified: false);
        var client = await ApiClient.CreateAsync(_factory);

        var outcome = await KeycloakTestClient.BrowserLoginAsync(client, email, ApiClient.DefaultPassword);

        Assert.False(outcome.Succeeded); // Keycloak e-posta doğrulamasını ister, uygulamaya dönmez
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Register_opens_keycloak_registration_with_the_same_protections()
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        var response = await anonymous.Http.GetAsync("/api/auth/register");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith($"{containers.Issuer}/protocol/openid-connect/registrations?", location);
        Assert.Contains("request_uri=urn", location);
        Assert.Contains("code_challenge_method=S256", _factory.PushedAuthorizationRequests.ToArray()[^1]);
        Assert.Contains("kc-register-form", await KeycloakTestClient.OpenPageAsync(response.Headers.Location!));

        // Realm: doğrulama, şifre sıfırlama ve kaba kuvvet koruması açık.
        var realm = await KeycloakTestClient.GetRealmAsync(containers);
        Assert.True(realm.GetProperty("verifyEmail").GetBoolean());
        Assert.True(realm.GetProperty("resetPasswordAllowed").GetBoolean());
        Assert.True(realm.GetProperty("registrationEmailAsUsername").GetBoolean());
        Assert.True(realm.GetProperty("bruteForceProtected").GetBoolean());
    }

    [Fact]
    public async Task Logout_removes_the_server_session_and_returns_keycloak_end_session_url()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var cookie = owner.AuthCookie!;

        var logout = await ApiClient.ReadAsync<LogoutResponse>(await owner.Http.PostAsync("/api/auth/logout", null));

        Assert.StartsWith($"{containers.Issuer}/protocol/openid-connect/logout?", logout.LogoutUrl);
        Assert.Contains("id_token_hint=", logout.LogoutUrl);
        Assert.Contains("post_logout_redirect_uri=http%3A%2F%2Fpati-iz.test%2F", logout.LogoutUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM auth_sessions WHERE subject = @p0", owner.Subject));

        // Çalınmış/eski çerez de artık işe yaramaz: oturum satırı yok.
        var raw = _factory.CreateClient(new() { HandleCookies = false });
        using var replay = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        replay.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await raw.SendAsync(replay)).StatusCode);
    }

    [Fact]
    public async Task Keycloak_brute_force_protection_locks_the_account_after_repeated_failures()
    {
        var email = $"kaba-kuvvet-{Guid.NewGuid():N}@example.com";
        var subject = await KeycloakTestClient.CreateUserAsync(containers, email, ApiClient.DefaultPassword);
        var client = await ApiClient.CreateAsync(_factory);

        for (var i = 0; i < 5; i++)
            Assert.False((await KeycloakTestClient.BrowserLoginAsync(client, email, "yanlisSifre9")).Succeeded);

        // Doğru şifre de kilit süresince kabul edilmez.
        Assert.False((await KeycloakTestClient.BrowserLoginAsync(client, email, ApiClient.DefaultPassword)).Succeeded);
        var status = await KeycloakTestClient.BruteForceStatusAsync(containers, subject);
        Assert.True(status.GetProperty("disabled").GetBoolean());
    }
}
