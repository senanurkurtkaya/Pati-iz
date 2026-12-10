using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PatiIz.Api.Contracts;
using PatiIz.Application.Retention;
using PatiIz.Domain.Cases;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;
using SkiaSharp;

namespace PatiIz.IntegrationTests;

/// <summary>İhbarcı iletişim bilgisi, veri yaşam döngüsü ve KVKK hesap silme.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class PrivacyTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Reporter_contact_requires_consent_is_owner_only_and_never_logged()
    {
        const string phone = "+90 532 777 66 55";
        const string mail = "ihbarci.gizli@example.org";

        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);

        var noConsent = await anonymous.SubmitSightingAsync(c.PublicId, contact: phone);
        Assert.Equal(HttpStatusCode.BadRequest, noConsent.StatusCode);
        Assert.Equal("sighting.contactConsent", await Problem.CodeAsync(noConsent));

        var withPhone = await anonymous.SubmitSightingAsync(c.PublicId, contact: phone, contactConsent: true);
        Assert.Equal(HttpStatusCode.Created, withPhone.StatusCode);
        var withMail = await anonymous.SubmitSightingAsync(c.PublicId,
            TestImages.Encode(100, 100, SKEncodedImageFormat.Png), "image/png", contact: mail, contactConsent: true);
        Assert.Equal(HttpStatusCode.Created, withMail.StatusCode);
        await anonymous.SubmitSightingAsync(c.PublicId); // iletişimsiz ihbar

        // Sahip görür.
        var sightings = await owner.Http.GetFromJsonAsync<SightingResponse[]>($"/api/cases/{c.Id}/sightings", ApiClient.Json);
        Assert.Contains(sightings!, s => s.ReporterContact == phone);
        Assert.Contains(sightings!, s => s.ReporterContact == mail);
        Assert.Contains(sightings!, s => s.ReporterContact is null);

        // Public uçlar ve ihbar yanıtları hiç döndürmez; başka hesap göremez.
        var publicBodies = new List<string>
        {
            await anonymous.Http.GetStringAsync($"/api/public/cases/{c.PublicId}"),
            await withPhone.Content.ReadAsStringAsync(),
            await withMail.Content.ReadAsStringAsync(),
        };
        var stranger = await ApiClient.RegisteredOwnerAsync(_factory);
        publicBodies.Add(await (await stranger.Http.GetAsync($"/api/cases/{c.Id}/sightings")).Content.ReadAsStringAsync());
        publicBodies.Add(await (await anonymous.Http.GetAsync($"/api/cases/{c.Id}/sightings")).Content.ReadAsStringAsync());
        foreach (var body in publicBodies)
        {
            Assert.DoesNotContain("532 777", body);
            Assert.DoesNotContain("ihbarci.gizli", body);
            Assert.DoesNotContain("reporterContact", body, StringComparison.OrdinalIgnoreCase);
        }

        // Bildirim işlenir; outbox yükü ve e-posta da iletişim bilgisini taşımaz.
        await _factory.ProcessOutboxAsync();
        Assert.All(_factory.Emails.Sent, m => Assert.DoesNotContain("532 777", m.TextBody + m.HtmlBody));
        var outbox = await TestDb.ScalarAsync<string>(containers, "SELECT string_agg(payload::text, ' ') FROM outbox_messages");
        Assert.DoesNotContain("532 777", outbox ?? "");

        // Trace seviyesinde dahil hiçbir log satırı iletişim bilgisini içermez.
        Assert.NotEmpty(_factory.Logs.Lines);
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains("532 777") || l.Contains("ihbarci.gizli"));
    }

    [Fact]
    public async Task Retention_erases_contact_after_30_days_and_photo_and_location_after_90_days()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(TestImages.JpegWithExif(320, 240)));
        var openCase = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);
        var s = await ApiClient.ReadAsync<SubmitSightingResponse>(await anonymous.SubmitSightingAsync(c.PublicId,
            TestImages.Encode(100, 100, SKEncodedImageFormat.Png), "image/png", contact: "+90 500 111 22 33", contactConsent: true));
        var openSighting = await ApiClient.ReadAsync<SubmitSightingResponse>(
            await anonymous.SubmitSightingAsync(openCase.PublicId, contact: "+90 500 999 88 77", contactConsent: true));
        var photoKey = await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE sighting_id = @p0", s.Id);

        await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/status", new ChangeCaseStatusRequest(CaseStatus.Found), ApiClient.Json);

        // 29. gün: henüz bir şey silinmez.
        await TestDb.ExecAsync(containers, "UPDATE search_cases SET closed_at_utc = @p0 WHERE id = @p1",
            _factory.Clock.GetUtcNow().UtcDateTime.AddDays(-29), c.Id);
        await RunRetentionAsync();
        Assert.Equal("+90 500 111 22 33", (await OwnerSightingAsync(owner, c.Id, s.Id)).ReporterContact);

        // 31. gün: iletişim bilgisi silinir, konum ve fotoğraf kalır.
        await TestDb.ExecAsync(containers, "UPDATE search_cases SET closed_at_utc = @p0 WHERE id = @p1",
            _factory.Clock.GetUtcNow().UtcDateTime.AddDays(-31), c.Id);
        await RunRetentionAsync();
        var after30 = await OwnerSightingAsync(owner, c.Id, s.Id);
        Assert.Null(after30.ReporterContact);
        Assert.NotNull(after30.Location);
        Assert.NotNull(after30.PhotoUrl);
        Assert.Null(await TestDb.ScalarAsync<DateTime?>(containers, "SELECT contact_consent_at_utc FROM sightings WHERE id = @p0", s.Id));

        // 91. gün: fotoğraf satırı ve konum silinir; nesne worker tarafından silinir.
        await TestDb.ExecAsync(containers, "UPDATE search_cases SET closed_at_utc = @p0 WHERE id = @p1",
            _factory.Clock.GetUtcNow().UtcDateTime.AddDays(-91), c.Id);
        await RunRetentionAsync();
        var after90 = await OwnerSightingAsync(owner, c.Id, s.Id);
        Assert.Null(after90.Location);
        Assert.Null(after90.PhotoUrl);
        Assert.NotNull(after90.LocationErasedAtUtc);
        Assert.Equal("Moda sahilinde, bir bankın altında gördüm", after90.Note); // not ve zaman kalır
        Assert.True(await TestDb.ObjectExistsAsync(containers, photoKey!));
        await _factory.ProcessOutboxAsync();
        Assert.False(await TestDb.ObjectExistsAsync(containers, photoKey!));

        // Açık vakanın ihbarına dokunulmaz; tekrar çalıştırmak güvenli.
        Assert.Equal("+90 500 999 88 77", (await OwnerSightingAsync(owner, openCase.Id, openSighting.Id)).ReporterContact);
        await RunRetentionAsync();
    }

    [Fact]
    public async Task Deleting_account_removes_data_sessions_and_the_keycloak_user()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(TestImages.JpegWithExif(320, 240)));
        var anonymous = await ApiClient.CreateAsync(_factory);
        var s = await ApiClient.ReadAsync<SubmitSightingResponse>(await anonymous.SubmitSightingAsync(c.PublicId,
            TestImages.Encode(100, 100, SKEncodedImageFormat.Png), "image/png", contact: "+90 501 000 00 01", contactConsent: true));
        await _factory.ProcessOutboxAsync(); // bildirim durumu satırı da oluşsun
        var keys = new[]
        {
            (await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE case_id = @p0", c.Id))!,
            (await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE sighting_id = @p0", s.Id))!,
        };

        // Başka bir kullanıcının verisine dokunulmaz.
        var other = await ApiClient.RegisteredOwnerAsync(_factory);
        var otherCase = await ApiClient.ReadAsync<OwnerCaseResponse>(await other.CreateCaseAsync());

        // Aynı kullanıcının ikinci cihazı.
        var secondDevice = await ApiClient.CreateAsync(_factory);
        Assert.True((await KeycloakTestClient.BrowserLoginAsync(secondDevice, owner.Email, ApiClient.DefaultPassword)).Succeeded);

        var deleted = await owner.Http.PostAsync("/api/auth/account/delete", null);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        // Uygulama verisi ve tüm oturumlar (ikinci cihaz dahil) anında gider.
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await secondDevice.Http.GetAsync("/api/auth/me")).StatusCode);
        foreach (var table in new[] { "auth_sessions", "owner_profiles" })
            Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, $"SELECT count(*) FROM {table} WHERE subject = @p0", owner.Subject));
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM search_cases WHERE id = @p0", c.Id));
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM sightings WHERE case_id = @p0", c.Id));
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM case_notification_states WHERE case_id = @p0", c.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.Http.GetAsync($"/api/public/cases/{c.PublicId}")).StatusCode);

        // Keycloak kullanıcısı silindi; aynı bilgilerle giriş artık mümkün değil.
        Assert.False(await KeycloakTestClient.UserExistsAsync(containers, owner.Subject));
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers,
            "SELECT count(*) FROM outbox_messages WHERE type = 'account.identity-delete' AND payload::jsonb->>'subject' = @p0 AND processed_at_utc IS NULL",
            owner.Subject));
        var again = await ApiClient.CreateAsync(_factory);
        Assert.False((await KeycloakTestClient.BrowserLoginAsync(again, owner.Email, ApiClient.DefaultPassword)).Succeeded);

        await _factory.ProcessOutboxAsync();
        foreach (var key in keys) Assert.False(await TestDb.ObjectExistsAsync(containers, key));
        Assert.Equal(HttpStatusCode.OK, (await other.Http.GetAsync($"/api/cases/{otherCase.Id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_account_requires_a_recent_login()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        _factory.Clock.Advance(TimeSpan.FromMinutes(10)); // girişten bu yana 5 dakikadan fazla geçti

        var response = await owner.Http.PostAsync("/api/auth/account/delete", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("reauthentication_required", await Problem.CodeAsync(response));
        Assert.True(await KeycloakTestClient.UserExistsAsync(containers, owner.Subject));

        // Yeniden giriş Keycloak'ta şifreyi yeniden sorar: prompt=login ve max_age=0 PAR isteğinde gider.
        var start = await owner.Http.GetAsync("/api/auth/login?reauth=true&returnUrl=%2Fpanel%2Fhesap");
        Assert.Equal(HttpStatusCode.Found, start.StatusCode);
        var pushed = _factory.PushedAuthorizationRequests.ToArray()[^1];
        Assert.Contains("prompt=login", pushed);
        Assert.Contains("max_age=0", pushed);
    }

    [Fact]
    public async Task Failed_keycloak_deletion_is_retried_through_the_outbox()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        _factory.IdentityFailures = 2; // API'nin anlık denemesi ve worker'ın ilk denemesi başarısız

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PostAsync("/api/auth/account/delete", null)).StatusCode);

        // Uygulama verisi silindi, Keycloak kullanıcısı henüz duruyor; silme outbox'ta bekliyor.
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("/api/auth/me")).StatusCode);
        Assert.True(await KeycloakTestClient.UserExistsAsync(containers, owner.Subject));
        const string pending = "SELECT count(*) FROM outbox_messages WHERE type = 'account.identity-delete' AND payload::jsonb->>'subject' = @p0 AND processed_at_utc IS NULL";
        Assert.Equal(1L, await TestDb.ScalarAsync<long>(containers, pending, owner.Subject));

        await _factory.ProcessOutboxAsync(); // ikinci hata: geri çekilme ile ertelendi
        Assert.True(await KeycloakTestClient.UserExistsAsync(containers, owner.Subject));
        Assert.Equal(1, await TestDb.ScalarAsync<int>(containers,
            "SELECT attempts FROM outbox_messages WHERE type = 'account.identity-delete' AND payload::jsonb->>'subject' = @p0", owner.Subject));

        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await _factory.ProcessOutboxAsync();
        Assert.False(await KeycloakTestClient.UserExistsAsync(containers, owner.Subject));
        Assert.Equal(0L, await TestDb.ScalarAsync<long>(containers, pending, owner.Subject));
    }

    private async Task RunRetentionAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RetentionService>().RunAsync(CancellationToken.None);
    }

    private static async Task<SightingResponse> OwnerSightingAsync(ApiClient owner, Guid caseId, Guid sightingId) =>
        (await owner.Http.GetFromJsonAsync<SightingResponse[]>($"/api/cases/{caseId}/sightings", ApiClient.Json))!
        .Single(x => x.Id == sightingId);
}
