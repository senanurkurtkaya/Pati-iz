using System.Net;
using System.Net.Http.Json;
using PatiIz.Api.Contracts;
using PatiIz.Application.Moderation;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Moderation;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;

namespace PatiIz.IntegrationTests;

/// <summary>Yönetim portalı: moderatör girişi (ayrı istemci ve çerez), ilan bildirimleri, kaldırma/geri alma.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class ModerationTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Moderation_api_rejects_anonymous_and_regular_user_sessions()
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Http.GetAsync("/api/admin/dashboard")).StatusCode);

        // Kullanıcı oturumu (patiiz.auth) moderasyon uçlarında geçmez.
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("/api/admin/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Account_without_moderator_role_cannot_open_a_portal_session()
    {
        var (client, outcome) = await ApiClient.PortalUserAsync(_factory, moderator: false);
        Assert.Null(outcome.AuthCookie);
        Assert.Equal(HttpStatusCode.Found, outcome.Callback!.StatusCode);
        Assert.EndsWith("/?hata=yetki", outcome.Callback.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/admin/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Moderator_session_works_on_admin_api_only_and_uses_par()
    {
        var moderator = await ApiClient.ModeratorAsync(_factory);
        Assert.StartsWith("patiiz.admin=", moderator.AuthCookie);

        var me = await ApiClient.ReadAsync<CurrentUserResponse>(await moderator.Http.GetAsync("/api/admin/auth/me"));
        Assert.Equal(moderator.Subject, me.Id);
        Assert.Equal(HttpStatusCode.OK, (await moderator.Http.GetAsync("/api/admin/dashboard")).StatusCode);

        // Moderatör çerezi kullanıcı panelinde geçmez.
        Assert.Equal(HttpStatusCode.Unauthorized, (await moderator.Http.GetAsync("/api/cases/mine")).StatusCode);

        var par = _factory.PushedAuthorizationRequests.Last();
        Assert.Contains("client_id=pati-iz-admin-portal", par);
        Assert.Contains("code_challenge_method=S256", par);

        // Çıkış: Keycloak oturum kapatma adresi portala döner; çerez geçersizleşir.
        var logout = await ApiClient.ReadAsync<LogoutResponse>(await moderator.Http.PostAsync("/api/admin/auth/logout", null));
        Assert.Contains(Uri.EscapeDataString($"{ContainersFixture.PublicBaseUrl}/"), logout.LogoutUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, (await moderator.Http.GetAsync("/api/admin/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Reports_flow_remove_hides_case_notifies_owner_and_restore_brings_it_back()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(
            await owner.CreateCaseAsync(TestImages.JpegWithExif(320, 240), petName: "Şüpheli"));

        // Ziyaretçi bildirir (hesap gerekmez). 'Diğer' açıklamasız reddedilir.
        var visitor = await ApiClient.CreateAsync(_factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.Http.PostAsJsonAsync(
            $"/api/public/cases/{created.PublicId}/reports", new { reason = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await visitor.Http.PostAsJsonAsync(
            $"/api/public/cases/{created.PublicId}/reports", new { reason = "Fake", note = "Aynı fotoğraf başka ilanda da var" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await visitor.Http.PostAsJsonAsync(
            $"/api/public/cases/{created.PublicId}/reports", new { reason = "Inappropriate" })).StatusCode);

        var moderator = await ApiClient.ModeratorAsync(_factory);
        var queue = await ApiClient.ReadAsync<List<ModerationReportItem>>(await moderator.Http.GetAsync("/api/admin/reports"));
        var mine = queue.Where(r => r.CaseId == created.Id).ToList();
        Assert.Equal(2, mine.Count);
        Assert.Equal(ReportReason.Fake, mine[0].Reason); // eskiden yeniye

        // İlan listesi ve ayrıntı (kaldırmadan önce).
        var search = await ApiClient.ReadAsync<ModerationCasePageResponse>(
            await moderator.Http.GetAsync($"/api/admin/cases?q={created.PublicId}"));
        var row = Assert.Single(search.Items);
        Assert.Equal(2, row.PendingReports);
        Assert.NotNull(row.PhotoUrl);

        // Gerekçesiz kaldırma reddedilir.
        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.Http.PostAsJsonAsync(
            $"/api/admin/cases/{created.Id}/remove", new { reason = "" })).StatusCode);
        var removed = await ApiClient.ReadAsync<ModerationCaseDetailResponse>(await moderator.Http.PostAsJsonAsync(
            $"/api/admin/cases/{created.Id}/remove", new { reason = "Sahte ilan bildirimleri doğrulandı." }));
        Assert.Equal(CaseStatus.Removed, removed.Summary.Status);
        Assert.All(removed.Reports, r => Assert.Equal(ReportResolution.CaseRemoved, r.Resolution));

        // Herkese kapalı: sayfa, fotoğraf, ihbar, bildirim ve listede yok. Moderatör fotoğrafı görür.
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.PostAsJsonAsync(
            $"/api/public/cases/{created.PublicId}/reports", new { reason = "Fake" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await moderator.Http.GetAsync(row.PhotoUrl!)).StatusCode);

        // Sahip panelde gerekçeyi görür ve e-posta alır; düzenleyemez, yeniden açamaz.
        var ownerView = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.GetAsync($"/api/cases/{created.Id}"));
        Assert.Equal(CaseStatus.Removed, ownerView.Status);
        Assert.Equal("Sahte ilan bildirimleri doğrulandı.", ownerView.RemovalReason);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.Http.PostAsync($"/api/cases/{created.Id}/confirm", null)).StatusCode);
        await _factory.ProcessOutboxAsync();
        var mail = Assert.Single(_factory.Emails.To(owner.Email), m => m.Subject == "Şüpheli ilanınız yayından kaldırıldı");
        Assert.Contains("Sahte ilan bildirimleri doğrulandı.", mail.TextBody);

        // Geri alma: tekrar yayında.
        var restored = await ApiClient.ReadAsync<ModerationCaseDetailResponse>(
            await moderator.Http.PostAsync($"/api/admin/cases/{created.Id}/restore", null));
        Assert.Equal(CaseStatus.Open, restored.Summary.Status);
        Assert.Null(restored.RemovalReason);
        Assert.Equal(HttpStatusCode.OK, (await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}")).StatusCode);
    }

    [Fact]
    public async Task Dismissing_a_report_removes_it_from_the_queue_and_dashboard_counts()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Masum"));
        var visitor = await ApiClient.CreateAsync(_factory);
        await visitor.Http.PostAsJsonAsync($"/api/public/cases/{created.PublicId}/reports", new { reason = "Duplicate" });

        var moderator = await ApiClient.ModeratorAsync(_factory);
        var before = await ApiClient.ReadAsync<ModerationDashboard>(await moderator.Http.GetAsync("/api/admin/dashboard"));
        var report = (await ApiClient.ReadAsync<List<ModerationReportItem>>(await moderator.Http.GetAsync("/api/admin/reports")))
            .Single(r => r.CaseId == created.Id);

        Assert.Equal(HttpStatusCode.NoContent,
            (await moderator.Http.PostAsync($"/api/admin/reports/{report.Id}/dismiss", null)).StatusCode);

        var after = await ApiClient.ReadAsync<ModerationDashboard>(await moderator.Http.GetAsync("/api/admin/dashboard"));
        Assert.Equal(before.PendingReports - 1, after.PendingReports);
        Assert.DoesNotContain(
            await ApiClient.ReadAsync<List<ModerationReportItem>>(await moderator.Http.GetAsync("/api/admin/reports")),
            r => r.Id == report.Id);
        var detail = await ApiClient.ReadAsync<ModerationCaseDetailResponse>(await moderator.Http.GetAsync($"/api/admin/cases/{created.Id}"));
        Assert.Equal(CaseStatus.Open, detail.Summary.Status);
        Assert.Equal(ReportResolution.Dismissed, Assert.Single(detail.Reports).Resolution);
    }

    [Fact]
    public async Task Admin_mutations_require_the_portal_csrf_token()
    {
        var moderator = await ApiClient.ModeratorAsync(_factory);
        moderator.Http.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());

        var response = await moderator.Http.PostAsJsonAsync($"/api/admin/cases/{created.Id}/remove", new { reason = "test" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(CaseStatus.Open,
            (await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.GetAsync($"/api/cases/{created.Id}"))).Status);
    }
}
