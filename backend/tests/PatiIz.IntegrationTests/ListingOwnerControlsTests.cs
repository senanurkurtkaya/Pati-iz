using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PatiIz.Api.Contracts;
using PatiIz.Application.Cases;
using PatiIz.Application.Retention;
using PatiIz.Domain.Cases;
using PatiIz.IntegrationTests.Infrastructure;

namespace PatiIz.IntegrationTests;

/// <summary>
/// Faz 3: ilanı listede gizleme, semt araması, görüntülenme sayısı, sahibin iletişim bilgisi (KVKK açık rıza)
/// ve uzun süre onaylanmayan ilanların hatırlatma/arşivi.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class ListingOwnerControlsTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<PublicCaseListResponse> ListAsync(ApiClient client, string query = "")
    {
        var response = await client.Http.GetAsync("/api/public/cases?pageSize=48" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadAsync<PublicCaseListResponse>(response);
    }

    [Fact]
    public async Task Owner_can_hide_a_case_from_the_list_but_the_link_keeps_working()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var area = $"Gizlitepe {Guid.NewGuid():N}"[..20];
        var hidden = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(
            petName: "Gizli", areaName: area, extra: new Dictionary<string, string> { ["listedPublicly"] = "false" }));
        var shown = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Açık", areaName: area));
        Assert.False(hidden.ListedPublicly);
        Assert.True(shown.ListedPublicly);

        var anonymous = await ApiClient.CreateAsync(_factory);
        var listed = (await ListAsync(anonymous, "&area=" + Uri.EscapeDataString(area))).Items.Select(i => i.PublicId).ToList();
        Assert.Equal([shown.PublicId], listed);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.Http.GetAsync($"/api/public/cases/{hidden.PublicId}")).StatusCode);

        // Sahip sonradan listeye ekleyebilir.
        var updated = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.PatchAsJsonAsync(
            $"/api/cases/{hidden.Id}/listing", new { listedPublicly = true }));
        Assert.True(updated.ListedPublicly);
        Assert.Equal(2, (await ListAsync(anonymous, "&area=" + Uri.EscapeDataString(area))).Items.Count);
    }

    [Theory]
    [InlineData("kadikoy")]
    [InlineData("KADIKÖY")]
    [InlineData("Kadıköy")]
    [InlineData("moda")]
    public async Task Area_search_ignores_case_and_turkish_characters(string query)
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(areaName: "Kadıköy, Moda"));
        await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(areaName: "Beşiktaş, Abbasağa"));

        var results = await ListAsync(owner, "&area=" + Uri.EscapeDataString(query));
        Assert.Contains(results.Items, i => i.PublicId == created.PublicId);
        Assert.All(results.Items, i => Assert.Contains("moda", AreaSearch.Normalize(i.AreaName)));
    }

    [Fact]
    public async Task Area_search_treats_wildcards_literally_and_validates_length()
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        Assert.Empty((await ListAsync(anonymous, "&area=" + Uri.EscapeDataString("%_%"))).Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.Http.GetAsync("/api/public/cases?area=a")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.Http.GetAsync("/api/public/cases?area=" + new string('x', 61))).StatusCode);
    }

    [Fact]
    public async Task Views_are_counted_and_shown_publicly()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        Assert.Equal(0, created.ViewCount);

        var visitor = await ApiClient.CreateAsync(_factory);
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await visitor.Http.PostAsync($"/api/public/cases/{created.PublicId}/views", null)).StatusCode);

        var page = await ApiClient.ReadAsync<PublicCaseResponse>(await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}"));
        Assert.Equal(3, page.ViewCount);
        var card = (await ListAsync(visitor)).Items.Single(i => i.PublicId == created.PublicId);
        Assert.Equal(3, card.ViewCount);
        Assert.Equal(3, (await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.GetAsync($"/api/cases/{created.Id}"))).ViewCount);

        // Sayaç vakanın sürümüne dokunmaz: sahibin düzenlemesi ziyaretler yüzünden 409 almaz.
        Assert.Equal(created.Version,
            (await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.GetAsync($"/api/cases/{created.Id}"))).Version);

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.PostAsync("/api/public/cases/yokboyleilan01/views", null)).StatusCode);
    }

    [Fact]
    public async Task Contact_requires_explicit_consent_and_is_served_only_on_request()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var refused = await owner.CreateCaseAsync(extra: new Dictionary<string, string> { ["contactPhone"] = "0532 123 45 67" });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(extra: new Dictionary<string, string>
        {
            ["contactPhone"] = "0532 123 45 67",
            ["contactEmail"] = " sahip@example.com ",
            ["contactConsent"] = "true",
        }));
        Assert.Equal("+905321234567", created.ContactPhone);
        Assert.Equal("sahip@example.com", created.ContactEmail);

        var visitor = await ApiClient.CreateAsync(_factory);
        var pageResponse = await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}");
        var pageJson = await pageResponse.Content.ReadAsStringAsync();
        Assert.Contains("\"hasContact\":true", pageJson);
        Assert.DoesNotContain("5321234567", pageJson); // numara sayfa yanıtına gömülmez

        var contactResponse = await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}/contact");
        Assert.True(contactResponse.Headers.CacheControl is { NoStore: true, Private: true });
        var contact = await ApiClient.ReadAsync<PublicContactResponse>(contactResponse);
        Assert.Equal("+905321234567", contact.Phone);

        // Geçersiz numara reddedilir; boş gönderim bilgiyi ve rızayı siler.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.Http.PutAsJsonAsync($"/api/cases/{created.Id}/contact",
            new { phone = "12", email = (string?)null, consent = true })).StatusCode);
        var cleared = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.PutAsJsonAsync(
            $"/api/cases/{created.Id}/contact", new { phone = "", email = "", consent = false }));
        Assert.Null(cleared.ContactPhone);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}/contact")).StatusCode);
        Assert.Null(await TestDb.ScalarAsync<DateTime?>(containers,
            "SELECT contact_consent_at_utc FROM search_cases WHERE id = @p0", created.Id));
    }

    [Fact]
    public async Task Contact_is_hidden_when_closed_and_erased_after_retention()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(extra: new Dictionary<string, string>
        {
            ["contactEmail"] = "sahip@example.com",
            ["contactConsent"] = "true",
        }));
        await owner.Http.PatchAsJsonAsync($"/api/cases/{created.Id}/status", new { status = "Found" });

        var visitor = await ApiClient.CreateAsync(_factory);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}/contact")).StatusCode);

        await TestDb.ExecAsync(containers,
            "UPDATE search_cases SET closed_at_utc = closed_at_utc - interval '31 days' WHERE id = @p0", created.Id);
        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<RetentionService>().RunAsync(CancellationToken.None);

        Assert.Null(await TestDb.ScalarAsync<string>(containers, "SELECT contact_email FROM search_cases WHERE id = @p0", created.Id));
    }

    [Fact]
    public async Task Stale_case_gets_a_reminder_then_is_archived_and_owner_can_reopen()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var created = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Bekleyen"));
        Assert.NotNull(created.ArchiveDueAtUtc);
        await _factory.ProcessOutboxAsync();

        // 61 gün önce onaylanmış: hatırlatma (bir kez).
        await TestDb.ExecAsync(containers,
            "UPDATE search_cases SET active_since_utc = now() - interval '61 days' WHERE id = @p0", created.Id);
        await RunStaleAsync();
        await RunStaleAsync();
        await _factory.ProcessOutboxAsync();
        var reminder = Assert.Single(_factory.Emails.To(owner.Email), m => m.Subject == "Bekleyen ilanınız hâlâ güncel mi?");
        Assert.Contains($"/panel/vakalar/{created.Id}", reminder.TextBody);

        // 91 gün: arşiv. Listeden ve aramadan düşer, bağlantı açılır ama ihbar almaz.
        await TestDb.ExecAsync(containers,
            "UPDATE search_cases SET active_since_utc = now() - interval '91 days' WHERE id = @p0", created.Id);
        await RunStaleAsync();
        await _factory.ProcessOutboxAsync();
        Assert.Single(_factory.Emails.To(owner.Email), m => m.Subject == "Bekleyen ilanınız arşive alındı");

        var visitor = await ApiClient.CreateAsync(_factory);
        Assert.DoesNotContain((await ListAsync(visitor)).Items, i => i.PublicId == created.PublicId);
        var publicPage = await ApiClient.ReadAsync<PublicCaseResponse>(await visitor.Http.GetAsync($"/api/public/cases/{created.PublicId}"));
        Assert.Equal(CaseStatus.Archived, publicPage.Status);
        Assert.False(publicPage.AcceptsSightings);
        Assert.Equal(HttpStatusCode.Conflict, (await visitor.SubmitSightingAsync(created.PublicId)).StatusCode);

        // "Hâlâ arıyorum": yeniden açık, yeni onay dönemi.
        var reopened = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.Http.PostAsync($"/api/cases/{created.Id}/confirm", null));
        Assert.Equal(CaseStatus.Open, reopened.Status);
        Assert.Null(reopened.ClosedAtUtc);
        Assert.True(reopened.ArchiveDueAtUtc > DateTime.UtcNow.AddDays(89));
        Assert.Contains((await ListAsync(visitor)).Items, i => i.PublicId == created.PublicId);
    }

    private async Task RunStaleAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<StaleCaseService>().RunAsync(CancellationToken.None);
    }
}
